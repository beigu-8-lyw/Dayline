using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dayline.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialDayline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PersonalProject",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AreaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonalProject", x => x.Id);
                    table.UniqueConstraint("AK_PersonalProject_OwnerId_Id", x => new { x.OwnerId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "PersonalSchedule",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    StartAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonalSchedule", x => x.Id);
                    table.CheckConstraint("CK_PersonalSchedule_Time", "[EndAt] > [StartAt]");
                });

            migrationBuilder.CreateTable(
                name: "RequestReceipt",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Operation = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RequestKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PayloadHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestReceipt", x => new { x.UserId, x.Operation, x.RequestKey });
                });

            migrationBuilder.CreateTable(
                name: "ScheduleCategory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Color = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false, defaultValue: "#2563EB"),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleCategory", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SharedProject",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SharedProject", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tag",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tag", x => x.Id);
                    table.UniqueConstraint("AK_Tag_OwnerId_Id", x => new { x.OwnerId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "ProjectHeading",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Archived = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectHeading", x => x.Id);
                    table.UniqueConstraint("AK_ProjectHeading_ProjectId_Id", x => new { x.ProjectId, x.Id });
                    table.ForeignKey(
                        name: "FK_ProjectHeading_PersonalProject_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "PersonalProject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ScheduleReminder",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RemindAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReminderType = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false, defaultValue: "IN_APP"),
                    Status = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleReminder", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduleReminder_PersonalSchedule_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "PersonalSchedule",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Membership",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    JoinedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Membership", x => new { x.ProjectId, x.UserId });
                    table.ForeignKey(
                        name: "FK_Membership_SharedProject_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "SharedProject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SharedSchedule",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PublisherId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    StartAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SharedSchedule", x => x.Id);
                    table.CheckConstraint("CK_SharedSchedule_Time", "[EndAt] > [StartAt]");
                    table.ForeignKey(
                        name: "FK_SharedSchedule_SharedProject_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "SharedProject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProjectTag",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TagId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTag", x => new { x.ProjectId, x.TagId });
                    table.ForeignKey(
                        name: "FK_ProjectTag_PersonalProject_OwnerId_ProjectId",
                        columns: x => new { x.OwnerId, x.ProjectId },
                        principalTable: "PersonalProject",
                        principalColumns: new[] { "OwnerId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProjectTag_Tag_OwnerId_TagId",
                        columns: x => new { x.OwnerId, x.TagId },
                        principalTable: "Tag",
                        principalColumns: new[] { "OwnerId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ScheduleRecipient",
                columns: table => new
                {
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleRecipient", x => new { x.ScheduleId, x.UserId });
                    table.ForeignKey(
                        name: "FK_ScheduleRecipient_SharedSchedule_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "SharedSchedule",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ChecklistItem",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsChecked = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChecklistItem", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RecurrenceRule",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceTaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TimeZone = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Frequency = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IntervalCount = table.Column<int>(type: "int", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NextCycleDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Active = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurrenceRule", x => x.Id);
                    table.UniqueConstraint("AK_RecurrenceRule_OwnerId_Id", x => new { x.OwnerId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "Task",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HeadingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PlannedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    IsSomeday = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CycleDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Task", x => x.Id);
                    table.UniqueConstraint("AK_Task_OwnerId_Id", x => new { x.OwnerId, x.Id });
                    table.CheckConstraint("CK_Task_Date", "[PlannedDate] <= [DueDate]");
                    table.CheckConstraint("CK_Task_Heading", "[HeadingId] IS NULL OR [ProjectId] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_Task_PersonalProject_OwnerId_ProjectId",
                        columns: x => new { x.OwnerId, x.ProjectId },
                        principalTable: "PersonalProject",
                        principalColumns: new[] { "OwnerId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Task_ProjectHeading_ProjectId_HeadingId",
                        columns: x => new { x.ProjectId, x.HeadingId },
                        principalTable: "ProjectHeading",
                        principalColumns: new[] { "ProjectId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Task_RecurrenceRule_OwnerId_RuleId",
                        columns: x => new { x.OwnerId, x.RuleId },
                        principalTable: "RecurrenceRule",
                        principalColumns: new[] { "OwnerId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TaskTag",
                columns: table => new
                {
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TagId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskTag", x => new { x.TaskId, x.TagId });
                    table.ForeignKey(
                        name: "FK_TaskTag_Tag_OwnerId_TagId",
                        columns: x => new { x.OwnerId, x.TagId },
                        principalTable: "Tag",
                        principalColumns: new[] { "OwnerId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TaskTag_Task_OwnerId_TaskId",
                        columns: x => new { x.OwnerId, x.TaskId },
                        principalTable: "Task",
                        principalColumns: new[] { "OwnerId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChecklistItem_TaskId",
                table: "ChecklistItem",
                column: "TaskId");

            migrationBuilder.CreateIndex(
                name: "IX_Membership_UserId_Active_ProjectId",
                table: "Membership",
                columns: new[] { "UserId", "Active", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_PersonalSchedule_CategoryId",
                table: "PersonalSchedule",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonalSchedule_OwnerId_StartAt",
                table: "PersonalSchedule",
                columns: new[] { "OwnerId", "StartAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectTag_OwnerId_ProjectId",
                table: "ProjectTag",
                columns: new[] { "OwnerId", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectTag_OwnerId_TagId",
                table: "ProjectTag",
                columns: new[] { "OwnerId", "TagId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurrenceRule_Active_NextCycleDate",
                table: "RecurrenceRule",
                columns: new[] { "Active", "NextCycleDate" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurrenceRule_OwnerId_SourceTaskId",
                table: "RecurrenceRule",
                columns: new[] { "OwnerId", "SourceTaskId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurrenceRule_SourceTaskId",
                table: "RecurrenceRule",
                column: "SourceTaskId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleCategory_OwnerId_Id",
                table: "ScheduleCategory",
                columns: new[] { "OwnerId", "Id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleCategory_OwnerId_Name",
                table: "ScheduleCategory",
                columns: new[] { "OwnerId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleRecipient_ProjectId_UserId",
                table: "ScheduleRecipient",
                columns: new[] { "ProjectId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleReminder_ScheduleId_RemindAt_ReminderType",
                table: "ScheduleReminder",
                columns: new[] { "ScheduleId", "RemindAt", "ReminderType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleReminder_Status_RemindAt",
                table: "ScheduleReminder",
                columns: new[] { "Status", "RemindAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SharedSchedule_ProjectId_Id",
                table: "SharedSchedule",
                columns: new[] { "ProjectId", "Id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tag_OwnerId_Name",
                table: "Tag",
                columns: new[] { "OwnerId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Task_OwnerId_ProjectId_CompletedAt",
                table: "Task",
                columns: new[] { "OwnerId", "ProjectId", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Task_OwnerId_RuleId",
                table: "Task",
                columns: new[] { "OwnerId", "RuleId" });

            migrationBuilder.CreateIndex(
                name: "IX_Task_ProjectId_HeadingId",
                table: "Task",
                columns: new[] { "ProjectId", "HeadingId" });

            migrationBuilder.CreateIndex(
                name: "IX_Task_RuleId_CycleDate",
                table: "Task",
                columns: new[] { "RuleId", "CycleDate" },
                unique: true,
                filter: "[RuleId] IS NOT NULL AND [CycleDate] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TaskTag_OwnerId_TagId",
                table: "TaskTag",
                columns: new[] { "OwnerId", "TagId" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskTag_OwnerId_TaskId",
                table: "TaskTag",
                columns: new[] { "OwnerId", "TaskId" });

            migrationBuilder.AddForeignKey(
                name: "FK_ChecklistItem_Task_TaskId",
                table: "ChecklistItem",
                column: "TaskId",
                principalTable: "Task",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RecurrenceRule_Task_OwnerId_SourceTaskId",
                table: "RecurrenceRule",
                columns: new[] { "OwnerId", "SourceTaskId" },
                principalTable: "Task",
                principalColumns: new[] { "OwnerId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RecurrenceRule_Task_OwnerId_SourceTaskId",
                table: "RecurrenceRule");

            migrationBuilder.DropTable(
                name: "ChecklistItem");

            migrationBuilder.DropTable(
                name: "Membership");

            migrationBuilder.DropTable(
                name: "ProjectTag");

            migrationBuilder.DropTable(
                name: "RequestReceipt");

            migrationBuilder.DropTable(
                name: "ScheduleCategory");

            migrationBuilder.DropTable(
                name: "ScheduleRecipient");

            migrationBuilder.DropTable(
                name: "ScheduleReminder");

            migrationBuilder.DropTable(
                name: "TaskTag");

            migrationBuilder.DropTable(
                name: "SharedSchedule");

            migrationBuilder.DropTable(
                name: "PersonalSchedule");

            migrationBuilder.DropTable(
                name: "Tag");

            migrationBuilder.DropTable(
                name: "SharedProject");

            migrationBuilder.DropTable(
                name: "Task");

            migrationBuilder.DropTable(
                name: "ProjectHeading");

            migrationBuilder.DropTable(
                name: "RecurrenceRule");

            migrationBuilder.DropTable(
                name: "PersonalProject");
        }
    }
}
