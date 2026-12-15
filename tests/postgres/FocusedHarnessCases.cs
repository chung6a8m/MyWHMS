using System.Text.Json;
using MyWHMS.AppServices;

namespace PostgresFixture;

// Common evidence checks for focused diagnostics and one independent Full execution. Program owns the two
// database/process cleanup assertions; this helper never repeats those rows.
internal static class FocusedHarnessCases
{
    public static void Complete(Receipt receipt)
    {
        var expectedCount = receipt.CheckSet switch
        {
            PostgresCheckSet.Schema => 170,
            PostgresCheckSet.Scope => 47,
            PostgresCheckSet.Names => 134,
            PostgresCheckSet.Uom => 53,
            PostgresCheckSet.Catalog => 71,
            PostgresCheckSet.Http => 128,
            PostgresCheckSet.Browser => 26,
            _ => throw new NotSupportedException("This focused check set has no implemented finalizer.")
        };
        CompleteCore(receipt, expectedCount);
    }

    public static void CompleteFull(Receipt receipt)
    {
        if (receipt.Stage != PostgresStage.PG02 || receipt.Focused)
            throw new InvalidOperationException("Expected a PG02 Full execution.");
        CompleteCore(receipt, 591);
    }

    private static void CompleteCore(Receipt receipt, int expectedCount)
    {
        var baselineRequired = CatalogContract.NeedsBaseline(receipt.Stage, receipt.CheckSet);
        var planPath = receipt.ArtifactPlanPath ?? throw new InvalidOperationException("Missing artifact plan.");
        var plan = JsonSerializer.Deserialize<ArtifactPlan>(File.ReadAllText(planPath), Receipt.Json)
            ?? throw new InvalidOperationException("Missing artifact plan content.");
        var report = Path.GetDirectoryName(planPath)!;
        plan.Verify(receipt.Stage, receipt.CheckSet, report, receipt.ArtifactSourceSha);
        using var currentManifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(plan.Current.Directory)!, "publish-provenance.json")));
        using var baselineManifest = baselineRequired
            ? JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(plan.Baseline!.Directory)!, "publish-provenance.json"))) : null;
        var currentInputs = currentManifest.RootElement.GetProperty("buildContext").GetProperty("inputs");
        var baselineInputs = baselineManifest?.RootElement.GetProperty("buildContext").GetProperty("inputs");
        receipt.Check("PG02-14", "artifact-source-profile", receipt.CurrentArtifact == plan.Current &&
            Receipt.Hash(typeof(DataMigrations).Assembly.Location) == plan.Current.AssemblySha256 &&
            currentInputs.GetProperty("sourceSha").GetString() == receipt.ArtifactSourceSha &&
            currentInputs.GetProperty("buildProfile").GetProperty("name").GetString() == "Default" &&
            currentInputs.GetProperty("buildProperties").GetProperty("configuration").GetString() == "Release",
            "Loaded current application matches its verified source/DLL/manifest and Default/Release publication", plan.Current);
        if (baselineRequired)
            receipt.Check("PG02-14", "baseline-source-artifact", receipt.BaselineArtifact == plan.Baseline &&
                plan.Baseline!.SourceSha == "65cc659bf12c3a7572edf8b119c77ca340890e1e" && plan.Current.SourceSha != plan.Baseline.SourceSha &&
                baselineInputs!.Value.GetProperty("sourceSha").GetString() == plan.Baseline.SourceSha &&
                baselineManifest!.RootElement.GetProperty("buildContext").GetProperty("activeToolchainSourceSha").GetString() == plan.BaselineToolchainSourceRef,
                "Exact original PG01 source, separately rebuilt/verified provenance and bound baseline process input", plan.Baseline);

        static string[] Locks(JsonElement inputs) => inputs.GetProperty("dependencyInputs").EnumerateArray()
            .Where(x => x.GetProperty("path").GetString()!.EndsWith("lock.json", StringComparison.Ordinal))
            .Select(x => x.GetProperty("path").GetString() + "|" + x.GetProperty("blob").GetString()).ToArray();
        var locks = Locks(currentInputs);
        var priorLocks = baselineInputs is { } prior ? Locks(prior) : null;
        using var dependencies = JsonDocument.Parse(File.ReadAllText(plan.Current.File("MyWHMS.Web.deps.json")));
        var libraries = dependencies.RootElement.GetProperty("libraries");
        using var browser = JsonDocument.Parse(File.ReadAllText(Path.Combine(plan.SourceRepository, "tests/masterdata/Browser/package.json")));
        static bool ExactPins(JsonElement inputs) => inputs.GetProperty("pins").GetProperty("sdk").GetString() == "10.0.405" &&
            inputs.GetProperty("pins").GetProperty("runtime").GetString() == "10.0.16" &&
            inputs.GetProperty("pins").GetProperty("tfm").GetString() == "net10.0" &&
            inputs.GetProperty("toolVersions").GetProperty("node").GetString() == "24.23.0" &&
            inputs.GetProperty("toolVersions").GetProperty("npm").GetString() == "11.21.3" &&
            inputs.GetProperty("buildProperties").GetProperty("lockedRestore").GetBoolean();
        receipt.Check("PG02-14", "exact-toolchain-locks", ExactPins(currentInputs) &&
            Environment.Version.ToString() == "10.0.16" && locks.Length >= 3 &&
            (!baselineRequired || (ExactPins(baselineInputs!.Value) && locks.SequenceEqual(priorLocks!))) &&
            libraries.TryGetProperty("Npgsql/10.0.3", out _) && libraries.TryGetProperty("FluentMigrator.Runner.Postgres/8.0.1", out _) &&
            libraries.TryGetProperty("Serenity.Net.Web/10.12.1", out _) &&
            browser.RootElement.GetProperty("dependencies").GetProperty("playwright").GetString() == "1.65.1",
            "Exact declared/effective toolchain, actual dependency graph and locked restore; Schema and Full also compare original baseline lock blobs",
            new { currentPins = currentInputs.GetProperty("pins").Clone(), baselinePins = baselineInputs?.GetProperty("pins").Clone(), locks, priorLocks });

        using var adapter = JsonDocument.Parse(File.ReadAllText(Path.Combine(report, "postgres-smoke.json")));
        var sourceDirectory = Path.Combine(plan.SourceRepository, "tests/postgres");
        var sourceFiles = Directory.GetFiles(sourceDirectory).Where(x => Path.GetExtension(x) is ".cs" or ".csproj").Order(StringComparer.Ordinal).ToArray();
        var declared = adapter.RootElement.GetProperty("fixtureInputs").EnumerateArray().ToDictionary(x => x.GetProperty("path").GetString()!, x => x.GetProperty("sha256").GetString()!, StringComparer.Ordinal);
        var actualInputs = sourceFiles.Select(path => new
        {
            path = "tests/postgres/" + Path.GetFileName(path), source = Receipt.Hash(path),
            copied = Receipt.Hash(Path.Combine(plan.ScratchPath, "compile", Path.GetFileName(path)))
        }).ToArray();
        var browserInputs = receipt.Facts.GetValueOrDefault("browserSourceInputs") as Dictionary<string, string>;
        var browserBound = receipt.CheckSet is not (PostgresCheckSet.Full or PostgresCheckSet.Browser) ||
            (browserInputs is { Count: 6 } && browserInputs.All(x => Receipt.Hash(Path.Combine(plan.SourceRepository, x.Key)) == x.Value));
        receipt.Check("PG02-14", "fixture-input-hashes", browserBound && actualInputs.Length == declared.Count &&
            actualInputs.All(x => declared.TryGetValue(x.path, out var hash) && x.source == hash && x.copied == hash) &&
            plan.FixtureAssemblySha256 == Receipt.Hash(typeof(Program).Assembly.Location) &&
            adapter.RootElement.GetProperty("fixtureSourceSha").GetString() == receipt.FixtureSourceSha,
            "Every copied fixture source and loaded fixture assembly matches the adapter's retained input identities", new { actualInputs, browserInputs, plan.FixtureAssemblySha256 });
        var expected = Receipt.Vector(CatalogContract.Required(receipt.CheckSet));
        var full = Receipt.Vector(CatalogContract.Required(PostgresCheckSet.Full));
        receipt.Check("PG02-14", "closed-required-ledger", receipt.RequiredVector.SequenceEqual(expected) && expected.Length == expectedCount &&
            expected.Distinct(StringComparer.Ordinal).Count() == expected.Length && expected.All(x => full.Contains(x, StringComparer.Ordinal)) &&
            !receipt.Required.ContainsKey("PG02-12") && !receipt.Required.ContainsKey("PG02-13") &&
            (receipt.CheckSet is not (PostgresCheckSet.Http or PostgresCheckSet.Full) || CatalogHttpCaseBook.CompletenessGuards()) &&
            (receipt.Focused || (CatalogFullPlan.Closed() && Receipt.Vector(CatalogContract.Required(PostgresCheckSet.Browser)).Length == 26)),
            $"Exact independently declared {expectedCount}-row {receipt.CheckSet} vector; external obligations remain separate", expected);
        if (receipt.Focused)
            receipt.Check("PG02-14", "focused-ineligible", !receipt.QualificationEligible &&
                !receipt.CompositeQualificationEligible && receipt.OutstandingFull.Length > 0,
                $"A focused {receipt.CheckSet} diagnostic cannot qualify Full/hosted/composite acceptance",
                new { receipt.Scope, receipt.QualificationEligible, receipt.CompositeQualificationEligible, receipt.OutstandingFull });
        else
        {
            Dictionary<string, bool> probes = new(StringComparer.Ordinal);
            FixtureRegressionCases.VerifyFocused(probes.Add);
            receipt.Check("PG02-14", "focused-ineligible", probes.Count > 0 && probes.Values.All(result => result),
                "Every standalone diagnostic remains ineligible even with its complete required vector", probes);
        }
        var marker = Path.Combine(plan.ScratchPath, ".qualification-scratch");
        receipt.Check("PG02-14", "scratch-ownership", File.ReadAllText(marker) == plan.ScratchToken &&
            ArtifactPreflight.Same(Path.GetDirectoryName(plan.ScratchPath)!, plan.ScratchRoot) &&
            Path.GetFileName(plan.ScratchPath) == "q" + plan.ScratchToken[..12] &&
            Directory.Exists(plan.Current.Directory) && (!baselineRequired || Directory.Exists(plan.Baseline!.Directory)),
            "Every selected verified copy remains under the adapter's original token/direct-child ownership until guarded final cleanup",
            new { plan.ScratchRoot, plan.ScratchPath, baselineRequired, originalTokenMatched = File.ReadAllText(marker) == plan.ScratchToken });
        var withThisCheck = receipt.Assertions.Append(new Receipt.Assertion("PG02-14", "checked-vector", true)).ToArray();
        var errors = Receipt.Validate(withThisCheck, receipt.Required);
        var phasesComplete = receipt.Focused || CatalogFullPlan.Complete(receipt);
        receipt.RecordVector(errors.Count == 0 && withThisCheck.Length == expectedCount && phasesComplete &&
            receipt.PrimaryFailure == null && receipt.CleanupFailures.Count == 0,
            new { checkedCount = withThisCheck.Length, errors, phasesComplete });
    }
}
