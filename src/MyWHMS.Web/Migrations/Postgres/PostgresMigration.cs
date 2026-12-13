using FluentMigrator;

namespace MyWHMS.Migrations.Postgres;

/// <summary>
/// Marker base for forward PostgreSQL migrations. Concrete migrations require their own
/// MigrationKey and database tag. The foundation reuses five verified identity migrations;
/// this abstract marker does not stamp an additional version.
/// </summary>
public abstract class PostgresMigration : Migration
{
}
