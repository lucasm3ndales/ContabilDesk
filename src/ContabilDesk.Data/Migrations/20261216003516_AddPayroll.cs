using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ContabilDesk.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPayroll : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PayrollRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PeriodId = table.Column<int>(type: "INTEGER", nullable: false),
                    DocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    EmployeeName = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Salary = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Overtime50Hours = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Overtime100Hours = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Absences = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    OtherEarnings = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    OtherDiscounts = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    TransportCost = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Dependents = table.Column<int>(type: "INTEGER", nullable: false),
                    Overtime50Pay = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Overtime100Pay = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    AbsenceAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    GrossPay = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Inss = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    IrrfDeduction = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    UsesSimplifiedDiscount = table.Column<bool>(type: "INTEGER", nullable: false),
                    IrrfBase = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    IrrfBeforeReduction = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    IrrfReduction = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Irrf = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    TransportVoucher = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Fgts = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    NetPay = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    TableValidity = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    IsOutsideValidity = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PayrollRecords_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PayrollRecords_Periods_PeriodId",
                        column: x => x.PeriodId,
                        principalTable: "Periods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PayrollRecords_DocumentId",
                table: "PayrollRecords",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollRecords_PeriodId",
                table: "PayrollRecords",
                column: "PeriodId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PayrollRecords");
        }
    }
}
