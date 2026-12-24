using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dayline.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SharedProjectsInvitations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ScheduleId",
                table: "RequestReceipt",
                newName: "ResourceId");

            migrationBuilder.CreateTable(
                name: "Invitation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InviterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InviteeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invitation", x => x.Id);
                    table.CheckConstraint("CK_Invitation_Expiry", "[ExpiresAt] > [CreatedAt]");
                    table.ForeignKey(
                        name: "FK_Invitation_AppUser_InviteeId",
                        column: x => x.InviteeId,
                        principalTable: "AppUser",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Invitation_Membership_ProjectId_InviterId",
                        columns: x => new { x.ProjectId, x.InviterId },
                        principalTable: "Membership",
                        principalColumns: new[] { "ProjectId", "UserId" });
                    table.ForeignKey(
                        name: "FK_Invitation_SharedProject_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "SharedProject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UQ_Membership_Initiator",
                table: "Membership",
                column: "ProjectId",
                unique: true,
                filter: "[Role] = 'INITIATOR'");

            migrationBuilder.CreateIndex(
                name: "IX_Invitation_InviteeId_Status",
                table: "Invitation",
                columns: new[] { "InviteeId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Invitation_ProjectId_InviterId",
                table: "Invitation",
                columns: new[] { "ProjectId", "InviterId" });

            migrationBuilder.CreateIndex(
                name: "UQ_Invitation_Pending",
                table: "Invitation",
                columns: new[] { "ProjectId", "InviteeId" },
                unique: true,
                filter: "[Status] = 'PENDING'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Invitation");

            migrationBuilder.DropIndex(
                name: "UQ_Membership_Initiator",
                table: "Membership");

            migrationBuilder.RenameColumn(
                name: "ResourceId",
                table: "RequestReceipt",
                newName: "ScheduleId");
        }
    }
}
