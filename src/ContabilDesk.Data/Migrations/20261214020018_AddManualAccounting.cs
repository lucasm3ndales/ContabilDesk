using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ContabilDesk.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddManualAccounting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "StatementEntryId",
                table: "Issues",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankAccountCode",
                table: "Companies",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Issues_StatementEntryId",
                table: "Issues",
                column: "StatementEntryId");

            migrationBuilder.AddForeignKey(
                name: "FK_Issues_StatementEntries_StatementEntryId",
                table: "Issues",
                column: "StatementEntryId",
                principalTable: "StatementEntries",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Issues_StatementEntries_StatementEntryId",
                table: "Issues");

            migrationBuilder.DropIndex(
                name: "IX_Issues_StatementEntryId",
                table: "Issues");

            migrationBuilder.DropColumn(
                name: "StatementEntryId",
                table: "Issues");

            migrationBuilder.DropColumn(
                name: "BankAccountCode",
                table: "Companies");
        }
    }
}
