using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dayline.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TodoCalendarFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                table: "Task",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "DueTime",
                table: "Task",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAllDay",
                table: "Task",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "StartTime",
                table: "Task",
                type: "time",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "Task");

            migrationBuilder.DropColumn(
                name: "DueTime",
                table: "Task");

            migrationBuilder.DropColumn(
                name: "IsAllDay",
                table: "Task");

            migrationBuilder.DropColumn(
                name: "StartTime",
                table: "Task");
        }
    }
}
