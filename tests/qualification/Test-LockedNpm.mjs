import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { test } from "node:test";
import { fileURLToPath } from "node:url";

const restoreScript = fileURLToPath(new URL("../../scripts/build/RestoreLockedNpm.mjs", import.meta.url));

test("locked npm reuse checks every input and repairs missing or modified installed files", () => {
    const root = mkdtempSync(join(tmpdir(), "whms-npm-"));
    const module = join(root, "node_modules", "sample-module");
    const stamp = join(root, "node_modules", ".whms-locked-npm.json");
    const userConfig = join(root, "user.npmrc");
    const env = Object.fromEntries(Object.entries(process.env).filter(([name]) => !/^npm_config_/i.test(name)));
    Object.assign(env, { NPM_CONFIG_USERCONFIG: userConfig, NPM_CONFIG_GLOBALCONFIG: join(root, "global.npmrc"), NPM_CONFIG_AUDIT: "false" });

    function npm(args, cwd = root) {
        const options = { cwd, env, encoding: "utf8" };
        const result = process.platform === "win32"
            ? spawnSync(["npm", ...args].join(" "), { ...options, shell: true })
            : spawnSync("npm", args, options);
        assert.equal(result.status, 0, result.stderr);
        return result.stdout.trim();
    }

    function restore(expected) {
        const result = spawnSync(process.execPath, [restoreScript], { cwd: root, env, encoding: "utf8" });
        assert.equal(result.status, expected === "failure" ? 1 : 0, result.stdout + result.stderr);
        if (expected !== "failure") {
            assert.match(result.stdout, new RegExp(`Locked npm: ${expected}`));
            return readFileSync(stamp, "utf8");
        }
        assert.equal(existsSync(stamp), false, "failed install must leave no success stamp");
        return result.stderr;
    }

    try {
        const sourcePackage = join(root, "sample-src");
        mkdirSync(sourcePackage);
        writeFileSync(join(sourcePackage, "package.json"), JSON.stringify({ name: "sample-module", version: "1.0.0" }));
        writeFileSync(join(sourcePackage, "index.js"), "export const answer = 42;\n");
        npm(["pack", "./sample-src", "--ignore-scripts", "--no-audit"]);
        const pkg = {
            name: "locked-npm-fixture",
            engines: { node: process.versions.node, npm: npm(["--version"]) },
            devDependencies: { "sample-module": "file:./sample-module-1.0.0.tgz" }
        };
        writeFileSync(join(root, "package.json"), JSON.stringify(pkg));
        npm(["install", "--package-lock-only", "--ignore-scripts", "--no-audit"]);
        const lockfile = join(root, "package-lock.json");
        env.DOTNET_CLI_TELEMETRY_SESSIONID = "fixture-first-msbuild-session";
        const first = restore("installed");
        env.DOTNET_CLI_TELEMETRY_SESSIONID = "fixture-second-msbuild-session";
        assert.equal(restore("reused"), first);

        writeFileSync(join(root, "package.json"), JSON.stringify(pkg, null, 2));
        const packageChanged = restore("installed");
        assert.notEqual(packageChanged, first);
        writeFileSync(lockfile, readFileSync(lockfile, "utf8") + "\n");
        const lockChanged = restore("installed");
        assert.notEqual(lockChanged, packageChanged);

        writeFileSync(join(root, ".npmrc"), "audit=false\n");
        const projectConfigChanged = restore("installed");
        assert.notEqual(projectConfigChanged, lockChanged);
        writeFileSync(userConfig, "fund=false\n");
        const userConfigChanged = restore("installed");
        assert.notEqual(userConfigChanged, projectConfigChanged);
        env.NPM_CONFIG_PREFER_OFFLINE = "true";
        const envChanged = restore("installed");
        assert.notEqual(envChanged, userConfigChanged);

        const previousNodeEnv = env.NODE_ENV;
        env.NODE_ENV = "production";
        assert.notEqual(restore("installed"), envChanged);
        assert.ok(existsSync(join(module, "package.json")), "production shell must still install frontend build tools");
        if (previousNodeEnv === undefined)
            delete env.NODE_ENV;
        else
            env.NODE_ENV = previousNodeEnv;
        assert.equal(restore("installed"), envChanged);

        writeFileSync(join(module, "index.js"), "export const answer = 43;\n");
        assert.equal(restore("installed"), envChanged);
        assert.equal(readFileSync(join(module, "index.js"), "utf8"), "export const answer = 42;\n");
        rmSync(module, { recursive: true });
        assert.equal(restore("installed"), envChanged);
        assert.ok(existsSync(join(module, "package.json")));

        const savedStamp = JSON.parse(envChanged);
        savedStamp.input = "incompatible-tool-or-platform";
        writeFileSync(stamp, JSON.stringify(savedStamp));
        assert.equal(restore("installed"), envChanged);

        const pinnedVersion = pkg.engines.npm;
        pkg.engines.npm = "0.0.0";
        writeFileSync(join(root, "package.json"), JSON.stringify(pkg));
        assert.match(restore("failure"), /Use Node.*and npm 0\.0\.0/);
        pkg.engines.npm = pinnedVersion;

        pkg.scripts = { postinstall: 'node -e "process.exit(27)"' };
        writeFileSync(join(root, "package.json"), JSON.stringify(pkg));
        assert.match(restore("failure"), /npm ci failed/);
        delete pkg.scripts;
        writeFileSync(join(root, "package.json"), JSON.stringify(pkg, null, 2));
        assert.equal(restore("installed"), envChanged);
        assert.equal(restore("reused"), envChanged);
        console.log("C01 passed cold/unchanged install, package/lock/config/tool identity, build tool inclusion, tamper, deletion and failed-install retry checks");
    } finally {
        rmSync(root, { recursive: true, force: true });
    }
});
