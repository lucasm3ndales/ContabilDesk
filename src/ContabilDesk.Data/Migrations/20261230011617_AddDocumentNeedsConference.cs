using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ContabilDesk.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentNeedsConference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "NeedsConference",
                table: "Documents",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(
                "UPDATE Documents SET NeedsConference = 1 WHERE Kind IN ('Pdf', 'PaySlip') " +
                "OR (Kind = 'PdfStatement' AND Id IN (SELECT DocumentId FROM StatementEntries WHERE IsUncertain = 1))");

            migrationBuilder.Sql(
                "UPDATE Documents SET Message = 'PDF lido, sem movimentos incertos.' || substr(Message, length('PDF, conferir.') + 1) " +
                "WHERE Kind = 'PdfStatement' AND NeedsConference = 0 AND Message LIKE 'PDF, conferir.%'");

            migrationBuilder.Sql(
                "UPDATE Documents SET Message = 'PDF não lido pelo sistema: o conteúdo será transcrito pelo agente de IA.' " +
                "WHERE Message LIKE 'PDF, conferir: o tipo%'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NeedsConference",
                table: "Documents");
        }
    }
}
