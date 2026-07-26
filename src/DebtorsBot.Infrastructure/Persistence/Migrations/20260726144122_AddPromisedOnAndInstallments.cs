using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DebtorsBot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPromisedOnAndInstallments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "PromisedOn",
                table: "debts",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "debt_installments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DebtId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DueOn = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_installments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_debt_installments_debts_DebtId",
                        column: x => x.DebtId,
                        principalTable: "debts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_debt_installments_DebtId_DueOn",
                table: "debt_installments",
                columns: new[] { "DebtId", "DueOn" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_installments_DebtId_Sequence",
                table: "debt_installments",
                columns: new[] { "DebtId", "Sequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "debt_installments");

            migrationBuilder.DropColumn(
                name: "PromisedOn",
                table: "debts");
        }
    }
}
