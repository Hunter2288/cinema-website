using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PokazTiney.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddCorporateRequestEquipmentKit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EquipmentKitNumber",
                table: "CorporateRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_CR_EquipmentKitNumber",
                table: "CorporateRequests",
                sql: "[EquipmentKitNumber] IS NULL OR [EquipmentKitNumber] BETWEEN 1 AND 3");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_CR_EquipmentKitNumber",
                table: "CorporateRequests");

            migrationBuilder.DropColumn(
                name: "EquipmentKitNumber",
                table: "CorporateRequests");
        }
    }
}
