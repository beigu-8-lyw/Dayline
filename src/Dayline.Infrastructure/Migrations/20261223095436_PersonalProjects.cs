using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dayline.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PersonalProjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "ProjectHeading",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "ProjectHeading",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<DateTime>(
                name: "ClosedAt",
                table: "PersonalProject",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Goal",
                table: "PersonalProject",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Area",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Area", x => x.Id);
                    table.UniqueConstraint("AK_Area_OwnerId_Id", x => new { x.OwnerId, x.Id });
                });

            migrationBuilder.CreateIndex(
                name: "IX_PersonalProject_OwnerId_AreaId",
                table: "PersonalProject",
                columns: new[] { "OwnerId", "AreaId" });

            // Earlier versions stored optional area IDs without an Area table.
            migrationBuilder.Sql("""
                INSERT INTO [Area] ([Id], [OwnerId], [Name], [SortOrder], [Version])
                SELECT DISTINCT [AreaId], [OwnerId], N'原领域 ' + CONVERT(nvarchar(36), [AreaId]), 0, 1
                FROM [PersonalProject] WHERE [AreaId] IS NOT NULL
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_PersonalProject_Area_OwnerId_AreaId",
                table: "PersonalProject",
                columns: new[] { "OwnerId", "AreaId" },
                principalTable: "Area",
                principalColumns: new[] { "OwnerId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PersonalProject_Area_OwnerId_AreaId",
                table: "PersonalProject");

            migrationBuilder.DropTable(
                name: "Area");

            migrationBuilder.DropIndex(
                name: "IX_PersonalProject_OwnerId_AreaId",
                table: "PersonalProject");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "ProjectHeading");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "ProjectHeading");

            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "PersonalProject");

            migrationBuilder.DropColumn(
                name: "Goal",
                table: "PersonalProject");
        }
    }
}
