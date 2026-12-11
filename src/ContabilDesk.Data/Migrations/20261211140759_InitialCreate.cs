using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ContabilDesk.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Companies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Cnpj = table.Column<string>(type: "TEXT", maxLength: 14, nullable: false),
                    LegalName = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    TaxRegime = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Annex = table.Column<string>(type: "TEXT", maxLength: 3, nullable: true),
                    PresumedProfitRate = table.Column<decimal>(type: "TEXT", precision: 5, scale: 2, nullable: true),
                    Rbt12 = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Companies", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Companies_Cnpj",
                table: "Companies",
                column: "Cnpj",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Companies");
        }
    }
}
