using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class UpdateErrorTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "StackTrace",
                table: "Errors");

            migrationBuilder.RenameColumn(
                name: "OcurredAtUtc",
                table: "Errors",
                newName: "OccurredAtUtc");

            migrationBuilder.DropColumn(
                name: "ErrorMessage",
                table: "Errors");

            migrationBuilder.AddColumn<string>(
                name: "ExceptionType",
                table: "Errors",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RequestPath",
                table: "Errors",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TraceId",
                table: "Errors",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RequestPath",
                table: "Errors");

            migrationBuilder.DropColumn(
                name: "TraceId",
                table: "Errors");

            migrationBuilder.RenameColumn(
                name: "OccurredAtUtc",
                table: "Errors",
                newName: "OcurredAtUtc");

            migrationBuilder.DropColumn(
                name: "ExceptionType",
                table: "Errors");

            migrationBuilder.AddColumn<string>(
                name: "ErrorMessage",
                table: "Errors",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "StackTrace",
                table: "Errors",
                type: "nvarchar(max)",
                nullable: true);
        }
    }
}
