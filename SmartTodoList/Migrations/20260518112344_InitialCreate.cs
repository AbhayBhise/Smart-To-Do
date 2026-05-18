using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartTodoList.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Username = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Email = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PasswordHash = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ProfilePictureUrl = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ThemePreference = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ResetToken = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ResetTokenExpiry = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ChatActionLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ActionType = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DetailsJson = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SnapshotJson = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TraceJson = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsReverted = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    TimestampUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ExecutionTimeMs = table.Column<double>(type: "double", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatActionLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChatActionLogs_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ChatConversationStates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ConversationId = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PendingIntent = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SlotsJson = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AmbiguousMatchesJson = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    LastInteractionUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    RowVersion = table.Column<DateTime>(type: "timestamp(6)", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatConversationStates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChatConversationStates_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ChatShortcuts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Keyword = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TemplateJson = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatShortcuts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChatShortcuts_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Description = table.Column<string>(type: "TEXT", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Date = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Category = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ColorHex = table.Column<string>(type: "varchar(7)", maxLength: 7, nullable: false, defaultValue: "#FFD700")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    EmailNotificationType = table.Column<int>(type: "int", nullable: false),
                    EmailNotificationOffsetMinutes = table.Column<int>(type: "int", nullable: false),
                    EmailSpecificDateTimeUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    EmailNotificationTriggerTimeUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    InAppAlertNotificationType = table.Column<int>(type: "int", nullable: false),
                    InAppAlertNotificationOffsetMinutes = table.Column<int>(type: "int", nullable: false),
                    InAppAlertSpecificDateTimeUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    InAppAlertNotificationTriggerTimeUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    InAppAlertSentAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    EmailNotificationLockedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    EmailNotificationSentAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    LastEmailAttemptAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    EmailNotificationAttempts = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Events", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Events_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "TodoTasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Title = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Description = table.Column<string>(type: "TEXT", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DueDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    IsCompleted = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    EmailNotificationLockedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    EmailNotificationSentAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    LastEmailAttemptAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    EmailNotificationAttempts = table.Column<int>(type: "int", nullable: false),
                    EmailNotificationType = table.Column<int>(type: "int", nullable: false),
                    EmailNotificationOffsetMinutes = table.Column<int>(type: "int", nullable: false),
                    EmailSpecificDateTimeUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    EmailNotificationTriggerTimeUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    InAppAlertNotificationType = table.Column<int>(type: "int", nullable: false),
                    InAppAlertNotificationOffsetMinutes = table.Column<int>(type: "int", nullable: false),
                    InAppAlertSpecificDateTimeUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    InAppAlertNotificationTriggerTimeUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    InAppAlertSentAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    Category = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TodoTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TodoTasks_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ChatActionLogs_UserId",
                table: "ChatActionLogs",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatConversationStates_UserId_ConversationId",
                table: "ChatConversationStates",
                columns: new[] { "UserId", "ConversationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChatShortcuts_UserId_Keyword",
                table: "ChatShortcuts",
                columns: new[] { "UserId", "Keyword" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Events_EmailNotificationTriggerTimeUtc",
                table: "Events",
                column: "EmailNotificationTriggerTimeUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Events_InAppAlertNotificationTriggerTimeUtc",
                table: "Events",
                column: "InAppAlertNotificationTriggerTimeUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Events_UserId",
                table: "Events",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TodoTasks_EmailNotificationTriggerTimeUtc",
                table: "TodoTasks",
                column: "EmailNotificationTriggerTimeUtc");

            migrationBuilder.CreateIndex(
                name: "IX_TodoTasks_InAppAlertNotificationTriggerTimeUtc",
                table: "TodoTasks",
                column: "InAppAlertNotificationTriggerTimeUtc");

            migrationBuilder.CreateIndex(
                name: "IX_TodoTasks_UserId",
                table: "TodoTasks",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Username",
                table: "Users",
                column: "Username",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChatActionLogs");

            migrationBuilder.DropTable(
                name: "ChatConversationStates");

            migrationBuilder.DropTable(
                name: "ChatShortcuts");

            migrationBuilder.DropTable(
                name: "Events");

            migrationBuilder.DropTable(
                name: "TodoTasks");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
