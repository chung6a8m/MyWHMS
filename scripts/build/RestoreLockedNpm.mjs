import { spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import { lstatSync, readFileSync, readdirSync, realpathSync, renameSync, rmSync, statSync, writeFileSync } from "node:fs";
import { release } from "node:os";
import { isAbsolute, join, relative, resolve, sep } from "node:path";
import { fileURLToPath } from "node:url";

const project = realpathSync(process.cwd());
const modules = join(project, "node_modules");
const stampName = ".whms-locked-npm.json";
const stampPath = join(modules, stampName);
const nugetVerifier = fileURLToPath(new URL("./Test-LockedNuGetLinks.ps1", import.meta.url));
const [assetsFile, targetGraph, sdkDirectory, lockFile, configuration, selfContainedSetting] = process.argv.slice(2);
const windows = process.platform === "win32";
const environment = Object.fromEntries(Object.entries(process.env)
    .filter(([name]) => !/^(RestoreLockedMode|WHMS_LOCKED_NPM_PROJECTION)$/i.test(name)));
environment.RestoreLockedMode = "true";
const projection = fileURLToPath(new URL("./RestoreNodeTypes.mjs", import.meta.url));
const installFlags = [
    "--prefix=.", "--engine-strict", "--registry=https://registry.npmjs.org/",
    "--include=dev", "--include=optional", "--include=peer", "--bin-links=true",
    "--global=false", "--dry-run=false", "--package-lock-only=false", "--ignore-scripts=false"
];

function sha256(bytes) {
    return createHash("sha256").update(bytes).digest("hex");
}

function fileIdentity(path, optional = false) {
    try {
        return sha256(readFileSync(path));
    } catch (error) {
        if (optional && error.code === "ENOENT")
            return null;
        throw error;
    }
}

function npm(args, action, capture = false, env = environment) {
    const options = { cwd: project, env, stdio: capture ? ["ignore", "pipe", "inherit"] : "inherit", encoding: "utf8" };
    // npm ships a .cmd shim on Windows. Pass only fixed arguments to the shell.
    const result = windows
        ? spawnSync(["npm", ...args].join(" "), { ...options, shell: true })
        : spawnSync("npm", args, options);
    if (result.error)
        throw result.error;
    if (result.status !== 0)
        throw new Error(`${action} failed (${result.signal ?? result.status})`);
    return result.stdout?.trim();
}

function inside(root, path) {
    const name = relative(root, path);
    return name !== ".." && !name.startsWith(`..${sep}`) && !isAbsolute(name);
}

function verifyNuGetLinks() {
    const result = spawnSync("pwsh", ["-NoProfile", "-File", nugetVerifier,
        "-AssetsFile", assetsFile, "-TargetFramework", targetGraph, "-SdkDirectory", sdkDirectory, "-LockFile", lockFile],
        { cwd: project, stdio: "inherit" });
    if (result.error) throw result.error;
    if (result.status !== 0) throw new Error(`Locked NuGet link verification failed (${result.signal ?? result.status})`);
}

function nugetInputIdentity(links) {
    const assets = JSON.parse(readFileSync(assetsFile, "utf8"));
    const names = new Set(links.map(link => link.resolved.split("/").at(-1)));
    const folders = Object.keys(assets.packageFolders);
    const target = assets.targets?.[targetGraph];
    if (!target) throw new Error(`Restore state does not contain selected target ${targetGraph}`);
    const packages = Object.entries(target)
        .filter(([key]) => names.has(key.split("/")[0].toLowerCase()))
        .sort(([left], [right]) => left.localeCompare(right, "en"))
        .map(([key, target]) => {
            const library = assets.libraries[key];
            const packageDirectory = folders.map(folder => resolve(folder, library.path))
                .find(directory => statSync(join(directory, ".nupkg.metadata"), { throwIfNoEntry: false })?.isFile());
            return [key, target, library.path, library.sha512, packageDirectory];
        });
    return [targetGraph, sdkDirectory, fileIdentity(nugetVerifier), fileIdentity(projection), fileIdentity(lockFile),
        packages];
}

function installedIdentity() {
    const hash = createHash("sha256");
    let files = 0;
    let bytes = 0;
    function visit(directory, prefix) {
        for (const name of readdirSync(directory).sort()) {
            if (!prefix && name === stampName)
                continue;
            const path = join(directory, name);
            const entry = `${prefix}${name}`;
            const stat = lstatSync(path);
            if (stat.isSymbolicLink()) {
                const target = realpathSync(path);
                if (!inside(modules, target))
                    throw new Error(`Installed package link leaves node_modules: ${entry}`);
                hash.update(JSON.stringify([entry, "link", relative(modules, target).split(sep).join("/")]));
            } else if (stat.isDirectory()) {
                hash.update(JSON.stringify([entry, "directory"]));
                visit(path, `${entry}/`);
            } else if (stat.isFile()) {
                const content = readFileSync(path);
                hash.update(JSON.stringify([entry, "file", content.length, windows ? 0 : stat.mode & 0o777]));
                hash.update(content);
                ++files;
                bytes += content.length;
            } else {
                throw new Error(`Unsupported installed package file: ${entry}`);
            }
        }
    }
    visit(modules, "");
    return { hash: hash.digest("hex"), files, bytes };
}

function validateRequiredPackages(lock, config, libc) {
    const supported = (values, actual) => !values ||
        (!values.includes(`!${actual}`) && (values.includes(actual) || values.includes("any") || values.every(value => value.startsWith("!"))));
    for (const [name, entry] of Object.entries(lock.packages)) {
        if (!name || entry.optional && !(supported(entry.cpu, config.cpu || process.arch) &&
            supported(entry.os, config.os || process.platform) && supported(entry.libc, config.libc || libc)))
            continue;
        const path = resolve(project, name);
        if (!inside(modules, path))
            throw new Error(`Unsupported package path in package-lock.json: ${name}`);
        const installed = JSON.parse(readFileSync(join(path, "package.json"), "utf8"));
        if (entry.version && entry.version !== installed.version)
            throw new Error(`Installed package version differs from package-lock.json: ${name}`);
        if (entry.link && realpathSync(path) !== realpathSync(resolve(project, entry.resolved)))
            throw new Error(`Installed package link differs from package-lock.json: ${name}`);
    }
}

function restore(previous) {
    const started = performance.now();
    const pkg = JSON.parse(readFileSync("package.json", "utf8"));
    const lock = JSON.parse(readFileSync("package-lock.json", "utf8"));
    if (lock.lockfileVersion !== 3 || !lock.packages?.[""] || lstatSync("npm-shrinkwrap.json", { throwIfNoEntry: false }))
        throw new Error("Locked npm requires a version 3 package-lock.json without npm-shrinkwrap.json");
    const nugetLinks = Object.values(lock.packages).filter(entry => entry.link && entry.resolved?.startsWith("node_modules/.dotnet/"));
    if (nugetLinks.length && (!assetsFile || !targetGraph || !sdkDirectory || !lockFile || !configuration || !selfContainedSetting))
        throw new Error("Locked Serenity links require the MSBuild NpmInstall target and its resolved NuGet inputs");
    if (nugetLinks.length) verifyNuGetLinks();

    const version = npm(["--version"], "Resolve npm version", true);
    if (process.versions.node !== pkg.engines?.node || version !== pkg.engines?.npm)
        throw new Error(`Use Node ${pkg.engines?.node} and npm ${pkg.engines?.npm}`);
    const configOutput = npm(["config", "list", "--json", ...installFlags], "Resolve npm configuration", true);
    let config;
    try {
        config = JSON.parse(configOutput);
    } catch {
        throw new Error("npm configuration was not valid JSON");
    }
    const relevantEnvironment = Object.entries(environment)
        // The dotnet CLI assigns a new telemetry correlation ID to each build invocation.
        .filter(([name]) => !/^DOTNET_CLI_TELEMETRY_SESSIONID$/i.test(name))
        .filter(([name]) => /^(?:npm_|node_|dotnet_|msbuild|nuget_|esbuild_|(?:configuration|platform|targetframework|runtimeidentifier|https?_proxy|all_proxy|no_proxy|path|pathext|comspec)$)/i.test(name))
        .sort(([a], [b]) => a.localeCompare(b, "en"));
    const libc = process.platform === "linux"
        ? (process.report.getReport().header.glibcVersionRuntime ? "glibc" : "musl")
        : null;
    const localArchives = Object.values(lock.packages).flatMap(entry =>
        entry.resolved?.startsWith("file:") ? [entry.resolved.slice(5)] : []);
    function inputIdentity() {
        return sha256(JSON.stringify({
            helper: fileIdentity(new URL(import.meta.url)),
            package: fileIdentity("package.json"), lock: fileIdentity("package-lock.json"),
            npmrc: fileIdentity(".npmrc", true),
            userConfig: fileIdentity(config.userconfig, true), globalConfig: fileIdentity(config.globalconfig, true),
            externalFiles: [config.cafile, ...localArchives].filter(Boolean).map(path => [path, fileIdentity(path)]),
            nuget: nugetLinks.length ? nugetInputIdentity(nugetLinks) : null,
            node: process.versions, nodeExecutable: process.execPath, npm: version,
            platform: [process.platform, process.arch, release(), libc],
            config, environment: relevantEnvironment, installFlags
        }));
    }
    const input = inputIdentity();
    let installed;
    if (previous?.input === input) {
        try {
            installed = installedIdentity();
        } catch (error) {
            console.log(`Locked npm: installed tree requires repair (${error.code ?? error.message})`);
        }
        if (installed?.hash === previous.installed?.hash) {
            console.log(`Locked npm: reused ${input} ${installed.hash} (${installed.files} files, ${installed.bytes} bytes, ${Math.round(performance.now() - started)} ms)`);
            return;
        }
    }

    rmSync(stampPath, { force: true });
    const assetsHash = nugetLinks.length ? fileIdentity(assetsFile) : null;
    const installEnvironment = nugetLinks.length ? {
        ...environment,
        WHMS_LOCKED_NPM_PROJECTION: JSON.stringify({ assetsFile, targetGraph, lockFile, configuration, selfContainedSetting })
    } : environment;
    npm(["ci", ...installFlags], "npm ci", false, installEnvironment);
    if ((nugetLinks.length && fileIdentity(assetsFile) !== assetsHash) || inputIdentity() !== input)
        throw new Error("Locked npm inputs changed during install");
    if (!lstatSync(modules, { throwIfNoEntry: false })?.isDirectory())
        throw new Error("npm ci did not create an owned node_modules directory");
    validateRequiredPackages(lock, config, libc);
    if (nugetLinks.length) verifyNuGetLinks();
    installed = installedIdentity();
    const temporaryPath = `${stampPath}.${process.pid}.tmp`;
    try {
        writeFileSync(temporaryPath, JSON.stringify({ input, installed }) + "\n", { flag: "wx" });
        renameSync(temporaryPath, stampPath);
    } finally {
        rmSync(temporaryPath, { force: true });
    }
    console.log(`Locked npm: installed ${input} ${installed.hash} (${installed.files} files, ${installed.bytes} bytes, ${Math.round(performance.now() - started)} ms)`);
}

function readStamp() {
    try {
        return JSON.parse(readFileSync(stampPath, "utf8"));
    } catch (error) {
        if (error.code !== "ENOENT" && !(error instanceof SyntaxError))
            throw error;
    }
}

try {
    const directory = lstatSync(modules, { throwIfNoEntry: false });
    if (directory && !directory.isDirectory())
        throw new Error("node_modules must be an owned directory");
    try {
        restore(readStamp());
    } catch (error) {
        if (lstatSync(modules, { throwIfNoEntry: false })?.isDirectory())
            rmSync(stampPath, { force: true });
        throw error;
    }
} catch (error) {
    console.error(`Locked npm: ${error.message}`);
    process.exitCode = 1;
}
