using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PokazTiney.Api.Data;

#nullable disable

namespace PokazTiney.Api.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261213154500_FixSqliteEquipmentKitCheckTriggers")]
public sealed class FixSqliteEquipmentKitCheckTriggers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        if (!ActiveProvider.Contains("Sqlite", StringComparison.Ordinal)) return;

        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS "CK_CR_EquipmentKitNumber_Insert";
            DROP TRIGGER IF EXISTS "CK_CR_EquipmentKitNumber_Update";
            CREATE TRIGGER "CK_CR_EquipmentKitNumber_Insert" BEFORE INSERT ON "CorporateRequests"
            WHEN NOT (NEW."EquipmentKitNumber" IS NULL OR NEW."EquipmentKitNumber" BETWEEN 1 AND 3)
            BEGIN SELECT RAISE(ABORT, 'CK_CR_EquipmentKitNumber'); END;
            CREATE TRIGGER "CK_CR_EquipmentKitNumber_Update" BEFORE UPDATE ON "CorporateRequests"
            WHEN NOT (NEW."EquipmentKitNumber" IS NULL OR NEW."EquipmentKitNumber" BETWEEN 1 AND 3)
            BEGIN SELECT RAISE(ABORT, 'CK_CR_EquipmentKitNumber'); END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (!ActiveProvider.Contains("Sqlite", StringComparison.Ordinal)) return;

        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS "CK_CR_EquipmentKitNumber_Insert";
            DROP TRIGGER IF EXISTS "CK_CR_EquipmentKitNumber_Update";
            """);
    }
}
