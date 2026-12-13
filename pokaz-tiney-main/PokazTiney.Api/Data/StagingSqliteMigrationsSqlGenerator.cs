using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using System.Text.RegularExpressions;

namespace PokazTiney.Api.Data;

/// <summary>
/// Adapts the existing SQL Server-authored migration column types for SQLite staging.
/// The migration operations and their identifiers remain unchanged.
/// </summary>
public sealed class StagingSqliteMigrationsSqlGenerator : SqliteMigrationsSqlGenerator
{
    public StagingSqliteMigrationsSqlGenerator(
        MigrationsSqlGeneratorDependencies dependencies,
        IRelationalAnnotationProvider annotations)
        : base(dependencies, annotations)
    {
    }

    public override IReadOnlyList<MigrationCommand> Generate(
        IReadOnlyList<MigrationOperation> operations,
        IModel? model = null,
        MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default)
    {
        // SQLite does not enforce decimal precision, so SQL Server's precision-only
        // ALTER COLUMN migration has no schema effect and would rebuild the table.
        // SQLite cannot add a table CHECK with ALTER TABLE, so preserve this check
        // constraint's behavior with equivalent insert/update triggers.
        var sqliteOperations = new List<MigrationOperation>();
        foreach (var operation in operations)
        {
            switch (operation)
            {
                case AlterColumnOperation:
                    continue;
                case AddCheckConstraintOperation check:
                    var safeTable = check.Table.Replace("\"", "\"\"", StringComparison.Ordinal);
                    var safeConstraint = check.Name.Replace("\"", "\"\"", StringComparison.Ordinal);
                    var rowCheck = Regex.Replace(check.Sql, @"\[(?<column>[^\]]+)\]", "NEW.[${column}]");
                    sqliteOperations.Add(new SqlOperation
                    {
                        Sql = $"CREATE TRIGGER \"{safeConstraint}_Insert\" BEFORE INSERT ON \"{safeTable}\" WHEN NOT ({rowCheck}) BEGIN SELECT RAISE(ABORT, '{check.Name}'); END;"
                    });
                    sqliteOperations.Add(new SqlOperation
                    {
                        Sql = $"CREATE TRIGGER \"{safeConstraint}_Update\" BEFORE UPDATE ON \"{safeTable}\" WHEN NOT ({rowCheck}) BEGIN SELECT RAISE(ABORT, '{check.Name}'); END;"
                    });
                    continue;
                case DropCheckConstraintOperation check:
                    var safeDropConstraint = check.Name.Replace("\"", "\"\"", StringComparison.Ordinal);
                    sqliteOperations.Add(new SqlOperation { Sql = $"DROP TRIGGER IF EXISTS \"{safeDropConstraint}_Insert\";" });
                    sqliteOperations.Add(new SqlOperation { Sql = $"DROP TRIGGER IF EXISTS \"{safeDropConstraint}_Update\";" });
                    continue;
            }

            sqliteOperations.Add(operation);
        }

        foreach (var operation in sqliteOperations)
        {
            switch (operation)
            {
                case CreateTableOperation createTable:
                    foreach (var column in createTable.Columns)
                        NormalizeType(column);
                    break;
                case AddColumnOperation addColumn:
                    NormalizeType(addColumn);
                    break;
                case AlterColumnOperation alterColumn:
                    NormalizeType(alterColumn);
                    if (alterColumn.OldColumn is not null)
                        NormalizeType(alterColumn.OldColumn);
                    break;
            }
        }

        return base.Generate(sqliteOperations, model, options);
    }

    private static void NormalizeType(ColumnOperation column)
    {
        var type = column.ColumnType?.ToLowerInvariant();
        if (type is null) return;

        column.ColumnType = type switch
        {
            "int" => "INTEGER",
            "bigint" => "INTEGER",
            "smallint" => "INTEGER",
            "tinyint" => "INTEGER",
            "bit" => "INTEGER",
            "float" => "REAL",
            "real" => "REAL",
            "nvarchar(max)" or "varchar(max)" or "ntext" or "text" => "TEXT",
            "datetime" or "datetime2" or "date" or "time" => "TEXT",
            _ when type.StartsWith("nvarchar(", StringComparison.Ordinal)
                || type.StartsWith("varchar(", StringComparison.Ordinal)
                || type.StartsWith("char(", StringComparison.Ordinal)
                || type.StartsWith("nchar(", StringComparison.Ordinal) => "TEXT",
            _ when type.StartsWith("decimal(", StringComparison.Ordinal)
                || type.StartsWith("numeric(", StringComparison.Ordinal) => "NUMERIC",
            _ => column.ColumnType
        };
    }
}
