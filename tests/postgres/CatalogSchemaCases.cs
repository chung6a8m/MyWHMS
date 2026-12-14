using System.Globalization;

namespace PostgresFixture;

// Schema expectations live in CatalogContract and predate the production PG02 stream.
// The first assertion deliberately reaches the real migrate command before inspecting
// the applied version vector, so a PG01 candidate fails for its absent PG02 migrations.
internal static class CatalogSchemaCases
{
    public static async Task Run(IServiceProvider services, PostgresDatabase database, Receipt receipt,
        ApplicationArtifact current, ApplicationArtifact baseline, string report, CancellationToken token)
    {
        receipt.Facts["schemaCases"] = new[] { "versions-and-types", "schema-and-seeds", "name-key-direct", "constraint-negatives",
            "pg01-upgrade", "populated-repeat", "migration-stage-rejections" };
        await using (var migrate = ApplicationProcess.Migration(receipt, report, "migrate-fresh", current, database.ConnectionString))
        {
            var exit = await migrate.Wait(token);
            receipt.Check("PG01-04", "migrate-fresh", exit == 0,
                "The verified current publication migrates its owned fresh database successfully",
                new { exit, selected = migrate.SelectedVersions(), artifact = current });
        }
        var versions = await database.Versions(token);
        var applied = versions.Select(x => long.Parse(x.Split('|')[0], CultureInfo.InvariantCulture)).ToArray();
        receipt.Check("PG02-01", "applied-versions", applied.SequenceEqual(CatalogContract.Versions), CatalogContract.Versions, applied);
        // Additional closed Schema cases are implemented before the production changes.
        // An incomplete receipt remains FAIL; no assertion is supplied by a declaration.
    }
}
