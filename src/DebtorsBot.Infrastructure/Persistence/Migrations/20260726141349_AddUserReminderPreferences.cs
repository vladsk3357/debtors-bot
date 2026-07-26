using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DebtorsBot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserReminderPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ReminderHourLocal",
                table: "users",
                type: "integer",
                nullable: false,
                defaultValue: 9);

            migrationBuilder.AddColumn<bool>(
                name: "RemindersMuted",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReminderHourLocal",
                table: "users");

            migrationBuilder.DropColumn(
                name: "RemindersMuted",
                table: "users");
        }
    }
}
