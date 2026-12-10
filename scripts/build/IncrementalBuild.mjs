import { createHash, randomUUID } from 'node:crypto';
import { spawnSync } from 'node:child_process';
import { chmodSync, lstatSync, mkdirSync, readFileSync, readdirSync, realpathSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, isAbsolute, join, relative, resolve } from 'node:path';

const [, , command, phase, stateDirectory, ...inputLists] = process.argv;
const outputRoots = {
    mvct: ['Imports'],
    servertypings: ['Modules/ServerTypes'],
    bundle: ['wwwroot/esm', 'wwwroot/npm']
};

function digest(bytes) {
    return createHash('sha256').update(bytes).digest('hex');
}

function stat(path) {
    try {
        return lstatSync(path);
    } catch (error) {
        if (error.code !== 'ENOENT') throw error;
        return null;
    }
}

function outputInventory(root) {
    const files = [];
    function scan(path) {
        const entry = stat(path);
        if (!entry) return;
        if (entry.isDirectory()) {
            for (const child of readdirSync(path).sort()) scan(join(path, child));
        } else {
            if (!entry.isFile()) throw new Error(`Unsupported generated output: ${path}`);
            files.push([relative(process.cwd(), path).replaceAll('\\', '/'), digest(readFileSync(path))]);
        }
    }
    scan(root);
    return files;
}

function typeScriptConfigs(project) {
    const visited = new Set();
    const active = new Set();
    function visit(path) {
        if (active.has(path) || !stat(path)?.isFile()) return false;
        if (visited.has(path)) return true;
        active.add(path);
        const config = JSON.parse(readFileSync(path, 'utf8').replace(/^\uFEFF/, ''));
        if (!config || typeof config !== 'object' || Array.isArray(config) || 'references' in config) return false;
        const inherited = config.extends === undefined ? [] : [config.extends].flat();
        // Let the compiler handle package names, implicit extensions and JSONC.
        if (!inherited.every(name => typeof name === 'string' && /^\.{1,2}[\\/].+\.json$/i.test(name) &&
            visit(resolve(dirname(path), name.replaceAll('\\', '/'))))) return false;
        active.delete(path);
        visited.add(path);
        return true;
    }
    try {
        return visit(project) ? visited : null;
    } catch (error) {
        if (error instanceof SyntaxError) return null;
        throw error;
    }
}

function resolvedTypeScriptFiles(compiler, project) {
    const mode = lstatSync(compiler).mode;
    if (process.platform !== 'win32' && !(mode & 0o100)) chmodSync(compiler, mode | 0o100);
    const result = spawnSync(compiler, ['--project', project, '--noEmit', '--listFilesOnly'], { encoding: 'utf8', windowsHide: true });
    if (result.status !== 0) return null;
    const paths = result.stdout.split(/\r?\n/).filter(Boolean);
    return paths.length && paths.every(path => isAbsolute(path) && stat(path)) ? paths : null;
}

function addTypeScriptSources(inputs, sources) {
    const searched = new Set();
    for (const file of sources) {
        const path = resolve(file);
        inputs.add(path);
        // Node16/NodeNext also reads the nearest package manifest to classify a source.
        // Include missing scopes so adding or removing a nearer manifest invalidates reuse.
        for (const start of [dirname(path), dirname(realpathSync(path))]) {
            let directory = start;
            while (!searched.has(directory)) {
                searched.add(directory);
                const manifest = join(directory, 'package.json');
                inputs.add(manifest);
                const parent = dirname(directory);
                if (stat(manifest) || parent === directory) break;
                directory = parent;
            }
        }
    }
}

function inputIdentity() {
    const [settings, ...lists] = inputLists;
    const paths = new Set(lists.flatMap(list => readFileSync(list, 'utf8').split(/\r?\n/).filter(Boolean).map(path => resolve(path))));
    const settingsText = readFileSync(settings, 'utf8');
    let reusable = true;
    if (phase === 'bundle') {
        const assetsPath = settingsText.match(/^ProjectAssetsFile=(.*)$/m)?.[1];
        const assets = JSON.parse(readFileSync(assetsPath, 'utf8'));
        const compiler = Object.entries(assets.libraries).find(([name]) => name.toLowerCase().startsWith('microsoft.typescript.msbuild/'))?.[1];
        if (!compiler) throw new Error('Restore the locked TypeScript compiler before bundling.');
        const executable = process.platform === 'win32' ? 'tsc.exe' : 'tsc';
        let compilerPath;
        for (const directory of Object.keys(assets.packageFolders)) {
            const candidate = resolve(directory, compiler.path, 'tools/runtimes', `${process.platform}-${process.arch}`, executable);
            paths.add(candidate);
            if (stat(candidate)) {
                compilerPath = candidate;
                break;
            }
        }
        const project = resolve('tsconfig.json');
        const configs = typeScriptConfigs(project);
        const sources = configs && compilerPath && resolvedTypeScriptFiles(compilerPath, project);
        for (const path of configs ?? []) paths.add(path);
        if (sources) addTypeScriptSources(paths, sources);
        reusable = Boolean(configs && sources);
    }
    const files = [...paths].sort().map(path => [path, stat(path) ? digest(readFileSync(path)) : null]);
    const inputs = digest(JSON.stringify({
        phase, node: process.version, platform: process.platform, arch: process.arch,
        settings: settingsText, files
    }));
    return { inputs, reusable };
}

function writeReceipt(path, receipt) {
    mkdirSync(dirname(path), { recursive: true });
    const staging = `${path}.${randomUUID()}.tmp`;
    try {
        writeFileSync(staging, JSON.stringify(receipt, null, 2), { flag: 'wx' });
        renameSync(staging, path);
    } finally {
        rmSync(staging, { force: true });
    }
}

function readReceipt(path) {
    try {
        return JSON.parse(readFileSync(path, 'utf8'));
    } catch (error) {
        if (error.code !== 'ENOENT' && !(error instanceof SyntaxError)) throw error;
        return null;
    }
}

function hasKnownGeneratedLocations() {
    if (phase === 'bundle') {
        // This entry point uses the default Serenity esbuild output and npm copy locations.
        return /^import\s*\{\s*build\s*\}\s*from\s*["']@serenity-is\/tsbuild["'];\s*await\s+build\(\s*\{\s*\}\s*\);\s*$/.test(readFileSync('tsbuild.js', 'utf8'));
    }
    try {
        const config = JSON.parse(readFileSync('sergen.json', 'utf8'));
        return config?.Extends === 'defaults@10.8.0' &&
            Object.keys(config).every(key => ['Extends', 'RootNamespace', 'UpgradeInfo'].includes(key));
    } catch (error) {
        // Sergen owns JSON with comments and its other configuration forms.
        if (error.code === 'ENOENT' || error instanceof SyntaxError) return false;
        throw error;
    }
}

if (command === 'complete') {
    const inputs = Object.keys(outputRoots).map(name => digest(readFileSync(join(stateDirectory, `${name}.json`))));
    writeReceipt(join(stateDirectory, 'complete.json'), { schemaVersion: 1, inputs });
} else {
    const outputs = outputRoots[phase];
    if (!outputs) throw new Error(`Unknown build phase: ${phase}`);
    const path = join(stateDirectory, `${phase}.json`);
    const { inputs, reusable } = inputIdentity();
    const files = outputs.flatMap(outputInventory);
    const knownLocations = hasKnownGeneratedLocations();
    const previous = readReceipt(path);
    const pendingPath = join(stateDirectory, `${phase}.pending.json`);
    const receipt = { schemaVersion: 1, inputs, reusable: knownLocations && reusable, outputs: files };
    if (command === 'check' || command === 'force') {
        if (command === 'check' && receipt.reusable && files.length && JSON.stringify(previous) === JSON.stringify(receipt)) {
            console.log('reuse');
        } else {
            rmSync(path, { force: true });
            writeReceipt(pendingPath, { inputs });
            console.log('execute');
        }
    } else if (command === 'save') {
        if ((knownLocations && !files.length) || readReceipt(pendingPath)?.inputs !== inputs) {
            throw new Error(`${phase} inputs changed during execution or generated outputs are missing.`);
        }
        writeReceipt(path, receipt);
        rmSync(pendingPath, { force: true });
    } else {
        throw new Error(`Unknown build receipt command: ${command}`);
    }
}
