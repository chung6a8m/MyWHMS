import { spawnSync } from "node:child_process";
import { dirname, resolve } from "node:path";

// The locked NpmInstall target already restored and checked this exact graph.
// npm ci replaces node_modules, so project the same Serenity packages again.
const invocation = process.env.WHMS_LOCKED_NPM_PROJECTION;
let args = ["build", "-target:RestoreNodeTypes"];
if (invocation) {
    const { assetsFile, targetGraph, lockFile, configuration, selfContainedSetting } = JSON.parse(invocation);
    const [framework, rid] = targetGraph.split("/");
    args = ["msbuild", "MyWHMS.Web.csproj", "-nologo", "-target:RestoreNodeTypes",
        `-p:Configuration=${configuration}`, `-p:TargetFramework=${framework}`,
        `-p:RuntimeIdentifier=${rid ?? ""}`, `-p:${selfContainedSetting}`,
        `-p:MSBuildProjectExtensionsPath=${dirname(resolve(assetsFile))}/`,
        `-p:ProjectAssetsFile=${resolve(assetsFile)}`, `-p:NuGetLockFilePath=${resolve(lockFile)}`];
    console.log("RestoreNodeTypes locked projection:", JSON.stringify(["dotnet", ...args]));
}

const environment = { ...process.env };
delete environment.WHMS_LOCKED_NPM_PROJECTION;
const result = spawnSync("dotnet", args, { env: environment, stdio: "inherit" });
if (result.error) throw result.error;
process.exitCode = result.status ?? 1;
