using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PRN_Project.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EquipmentCategories",
                columns: table => new
                {
                    CategoryID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CategoryName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentCategories", x => x.CategoryID);
                });

            migrationBuilder.CreateTable(
                name: "Rooms",
                columns: table => new
                {
                    RoomID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoomCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RoomName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Location = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Capacity = table.Column<int>(type: "int", nullable: true),
                    RoomType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rooms", x => x.RoomID);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    UserID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    PhoneNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    AvatarUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    LastLoginAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    FailedLoginCount = table.Column<int>(type: "int", nullable: false),
                    LockoutUntil = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.UserID);
                });

            migrationBuilder.CreateTable(
                name: "Equipments",
                columns: table => new
                {
                    EquipmentID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AssetCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EquipmentName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CategoryID = table.Column<int>(type: "int", nullable: false),
                    CurrentRoomID = table.Column<int>(type: "int", nullable: true),
                    SerialNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Manufacturer = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Supplier = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    PurchaseDate = table.Column<DateOnly>(type: "date", nullable: true),
                    WarrantyExpiry = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "InUse"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedBy = table.Column<int>(type: "int", nullable: false),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Equipments", x => x.EquipmentID);
                    table.ForeignKey(
                        name: "FK_Equipments_Category",
                        column: x => x.CategoryID,
                        principalTable: "EquipmentCategories",
                        principalColumn: "CategoryID");
                    table.ForeignKey(
                        name: "FK_Equipments_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_Equipments_Room",
                        column: x => x.CurrentRoomID,
                        principalTable: "Rooms",
                        principalColumn: "RoomID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Equipments_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                });

            migrationBuilder.CreateTable(
                name: "LecturerRooms",
                columns: table => new
                {
                    UserID = table.Column<int>(type: "int", nullable: false),
                    RoomID = table.Column<int>(type: "int", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LecturerRooms", x => new { x.UserID, x.RoomID });
                    table.ForeignKey(
                        name: "FK_LecturerRooms_Room",
                        column: x => x.RoomID,
                        principalTable: "Rooms",
                        principalColumn: "RoomID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LecturerRooms_User",
                        column: x => x.UserID,
                        principalTable: "Users",
                        principalColumn: "UserID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    NotificationID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RecipientID = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())"),
                    RelatedEntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RelatedEntityID = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.NotificationID);
                    table.ForeignKey(
                        name: "FK_Notif_Recipient",
                        column: x => x.RecipientID,
                        principalTable: "Users",
                        principalColumn: "UserID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PasswordResetTokens",
                columns: table => new
                {
                    TokenID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserID = table.Column<int>(type: "int", nullable: false),
                    Token = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false),
                    IsUsed = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PasswordResetTokens", x => x.TokenID);
                    table.ForeignKey(
                        name: "FK_ResetToken_User",
                        column: x => x.UserID,
                        principalTable: "Users",
                        principalColumn: "UserID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RoomStatusLogs",
                columns: table => new
                {
                    LogID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoomID = table.Column<int>(type: "int", nullable: false),
                    ChangedBy = table.Column<int>(type: "int", nullable: false),
                    OldStatus = table.Column<bool>(type: "bit", nullable: true),
                    NewStatus = table.Column<bool>(type: "bit", nullable: false),
                    ChangeReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ChangedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomStatusLogs", x => x.LogID);
                    table.ForeignKey(
                        name: "FK_RoomStatusLog_ChangedBy",
                        column: x => x.ChangedBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_RoomStatusLog_Room",
                        column: x => x.RoomID,
                        principalTable: "Rooms",
                        principalColumn: "RoomID");
                });

            migrationBuilder.CreateTable(
                name: "DisposalRequests",
                columns: table => new
                {
                    DisposalID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EquipmentID = table.Column<int>(type: "int", nullable: false),
                    ProposedBy = table.Column<int>(type: "int", nullable: false),
                    ApprovedBy = table.Column<int>(type: "int", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Pending"),
                    ProposedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())"),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    AdminNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DisposalRequests", x => x.DisposalID);
                    table.ForeignKey(
                        name: "FK_Disposal_ApprovedBy",
                        column: x => x.ApprovedBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_Disposal_Equipment",
                        column: x => x.EquipmentID,
                        principalTable: "Equipments",
                        principalColumn: "EquipmentID");
                    table.ForeignKey(
                        name: "FK_Disposal_ProposedBy",
                        column: x => x.ProposedBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                });

            migrationBuilder.CreateTable(
                name: "EquipmentStatusLogs",
                columns: table => new
                {
                    LogID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EquipmentID = table.Column<int>(type: "int", nullable: false),
                    ChangedBy = table.Column<int>(type: "int", nullable: false),
                    OldStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    NewStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FieldChanged = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    OldValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    NewValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ChangeReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ChangedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentStatusLogs", x => x.LogID);
                    table.ForeignKey(
                        name: "FK_StatusLog_ChangedBy",
                        column: x => x.ChangedBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_StatusLog_Equipment",
                        column: x => x.EquipmentID,
                        principalTable: "Equipments",
                        principalColumn: "EquipmentID");
                });

            migrationBuilder.CreateTable(
                name: "IncidentReports",
                columns: table => new
                {
                    IncidentID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EquipmentID = table.Column<int>(type: "int", nullable: false),
                    RoomID = table.Column<int>(type: "int", nullable: false),
                    ReportedBy = table.Column<int>(type: "int", nullable: false),
                    AssignedTo = table.Column<int>(type: "int", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Pending"),
                    ReportedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())"),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    ResolutionNote = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DueDate = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    IsOverdue = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IncidentReports", x => x.IncidentID);
                    table.ForeignKey(
                        name: "FK_Incident_AssignedTo",
                        column: x => x.AssignedTo,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_Incident_Equipment",
                        column: x => x.EquipmentID,
                        principalTable: "Equipments",
                        principalColumn: "EquipmentID");
                    table.ForeignKey(
                        name: "FK_Incident_ReportedBy",
                        column: x => x.ReportedBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_Incident_Room",
                        column: x => x.RoomID,
                        principalTable: "Rooms",
                        principalColumn: "RoomID");
                });

            migrationBuilder.CreateTable(
                name: "TransferHistories",
                columns: table => new
                {
                    TransferID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EquipmentID = table.Column<int>(type: "int", nullable: false),
                    FromRoomID = table.Column<int>(type: "int", nullable: true),
                    ToRoomID = table.Column<int>(type: "int", nullable: true),
                    TransferredBy = table.Column<int>(type: "int", nullable: false),
                    TransferDate = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())"),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransferHistories", x => x.TransferID);
                    table.ForeignKey(
                        name: "FK_Transfer_Equipment",
                        column: x => x.EquipmentID,
                        principalTable: "Equipments",
                        principalColumn: "EquipmentID");
                    table.ForeignKey(
                        name: "FK_Transfer_FromRoom",
                        column: x => x.FromRoomID,
                        principalTable: "Rooms",
                        principalColumn: "RoomID");
                    table.ForeignKey(
                        name: "FK_Transfer_ToRoom",
                        column: x => x.ToRoomID,
                        principalTable: "Rooms",
                        principalColumn: "RoomID");
                    table.ForeignKey(
                        name: "FK_Transfer_TransferredBy",
                        column: x => x.TransferredBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                });

            migrationBuilder.CreateTable(
                name: "TransferRequests",
                columns: table => new
                {
                    RequestID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EquipmentID = table.Column<int>(type: "int", nullable: false),
                    FromRoomID = table.Column<int>(type: "int", nullable: true),
                    ToRoomID = table.Column<int>(type: "int", nullable: true),
                    ProposedBy = table.Column<int>(type: "int", nullable: false),
                    ApprovedBy = table.Column<int>(type: "int", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Pending"),
                    ProposedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())"),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    AdminNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransferRequests", x => x.RequestID);
                    table.ForeignKey(
                        name: "FK_TransferReq_ApprovedBy",
                        column: x => x.ApprovedBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_TransferReq_Equipment",
                        column: x => x.EquipmentID,
                        principalTable: "Equipments",
                        principalColumn: "EquipmentID");
                    table.ForeignKey(
                        name: "FK_TransferReq_FromRoom",
                        column: x => x.FromRoomID,
                        principalTable: "Rooms",
                        principalColumn: "RoomID");
                    table.ForeignKey(
                        name: "FK_TransferReq_ProposedBy",
                        column: x => x.ProposedBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_TransferReq_ToRoom",
                        column: x => x.ToRoomID,
                        principalTable: "Rooms",
                        principalColumn: "RoomID");
                });

            migrationBuilder.CreateTable(
                name: "MaintenanceTickets",
                columns: table => new
                {
                    TicketID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IncidentID = table.Column<int>(type: "int", nullable: false),
                    EquipmentID = table.Column<int>(type: "int", nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: false),
                    ServiceProvider = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    EstimatedCost = table.Column<decimal>(type: "decimal(15,2)", nullable: true),
                    ActualCost = table.Column<decimal>(type: "decimal(15,2)", nullable: true),
                    SentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExpectedReturnDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ActualReturnDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Sent"),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceTickets", x => x.TicketID);
                    table.ForeignKey(
                        name: "FK_Ticket_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_Ticket_Equipment",
                        column: x => x.EquipmentID,
                        principalTable: "Equipments",
                        principalColumn: "EquipmentID");
                    table.ForeignKey(
                        name: "FK_Ticket_Incident",
                        column: x => x.IncidentID,
                        principalTable: "IncidentReports",
                        principalColumn: "IncidentID");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Disposal_Equipment",
                table: "DisposalRequests",
                columns: new[] { "EquipmentID", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Disposal_Status",
                table: "DisposalRequests",
                columns: new[] { "Status", "ProposedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_DisposalRequests_ApprovedBy",
                table: "DisposalRequests",
                column: "ApprovedBy");

            migrationBuilder.CreateIndex(
                name: "IX_DisposalRequests_ProposedBy",
                table: "DisposalRequests",
                column: "ProposedBy");

            migrationBuilder.CreateIndex(
                name: "UQ_EquipmentCategories_Name",
                table: "EquipmentCategories",
                column: "CategoryName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Equipments_Category",
                table: "Equipments",
                column: "CategoryID",
                filter: "([IsActive]=(1))");

            migrationBuilder.CreateIndex(
                name: "IX_Equipments_CreatedBy",
                table: "Equipments",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Equipments_Room",
                table: "Equipments",
                column: "CurrentRoomID",
                filter: "([CurrentRoomID] IS NOT NULL AND [IsActive]=(1))");

            migrationBuilder.CreateIndex(
                name: "IX_Equipments_Status",
                table: "Equipments",
                column: "Status",
                filter: "([IsActive]=(1))");

            migrationBuilder.CreateIndex(
                name: "IX_Equipments_UpdatedBy",
                table: "Equipments",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Equipments_Warranty",
                table: "Equipments",
                column: "WarrantyExpiry",
                filter: "([WarrantyExpiry] IS NOT NULL AND [Status]<>'Disposed' AND [IsActive]=(1))");

            migrationBuilder.CreateIndex(
                name: "UIX_Equipments_AssetCode",
                table: "Equipments",
                column: "AssetCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Equipments_AssetCode",
                table: "Equipments",
                column: "AssetCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StatusLog_ChangedBy",
                table: "EquipmentStatusLogs",
                columns: new[] { "ChangedBy", "ChangedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_StatusLog_Equipment",
                table: "EquipmentStatusLogs",
                columns: new[] { "EquipmentID", "ChangedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Incident_Equipment",
                table: "IncidentReports",
                columns: new[] { "EquipmentID", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Incident_Overdue",
                table: "IncidentReports",
                column: "DueDate",
                filter: "([Status] IN ('Pending', 'InProgress'))");

            migrationBuilder.CreateIndex(
                name: "IX_Incident_ReportedBy",
                table: "IncidentReports",
                columns: new[] { "ReportedBy", "ReportedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Incident_Status",
                table: "IncidentReports",
                columns: new[] { "Status", "ReportedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_IncidentReports_AssignedTo",
                table: "IncidentReports",
                column: "AssignedTo");

            migrationBuilder.CreateIndex(
                name: "IX_IncidentReports_RoomID",
                table: "IncidentReports",
                column: "RoomID");

            migrationBuilder.CreateIndex(
                name: "IX_LecturerRooms_RoomID",
                table: "LecturerRooms",
                column: "RoomID");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceTickets_CreatedBy",
                table: "MaintenanceTickets",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Ticket_Equipment",
                table: "MaintenanceTickets",
                columns: new[] { "EquipmentID", "CreatedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Ticket_Status",
                table: "MaintenanceTickets",
                columns: new[] { "Status", "SentDate" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "UQ_Ticket_Incident",
                table: "MaintenanceTickets",
                column: "IncidentID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notif_Unread",
                table: "Notifications",
                columns: new[] { "RecipientID", "IsRead", "SentAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Notif_User",
                table: "Notifications",
                columns: new[] { "RecipientID", "SentAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_ResetToken_Expiry",
                table: "PasswordResetTokens",
                column: "ExpiresAt",
                filter: "([IsUsed]=(0))");

            migrationBuilder.CreateIndex(
                name: "IX_ResetToken_Token",
                table: "PasswordResetTokens",
                column: "Token",
                filter: "([IsUsed]=(0))");

            migrationBuilder.CreateIndex(
                name: "IX_ResetToken_UserCreated",
                table: "PasswordResetTokens",
                columns: new[] { "UserID", "CreatedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "UQ_ResetToken",
                table: "PasswordResetTokens",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_IsActive",
                table: "Rooms",
                columns: new[] { "IsActive", "RoomCode" });

            migrationBuilder.CreateIndex(
                name: "UQ_Rooms_RoomCode",
                table: "Rooms",
                column: "RoomCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoomStatusLogs_ChangedBy",
                table: "RoomStatusLogs",
                column: "ChangedBy");

            migrationBuilder.CreateIndex(
                name: "IX_RoomStatusLogs_RoomID",
                table: "RoomStatusLogs",
                column: "RoomID");

            migrationBuilder.CreateIndex(
                name: "IX_Transfer_Equipment",
                table: "TransferHistories",
                columns: new[] { "EquipmentID", "TransferDate" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Transfer_ToRoom",
                table: "TransferHistories",
                columns: new[] { "ToRoomID", "TransferDate" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_TransferHistories_FromRoomID",
                table: "TransferHistories",
                column: "FromRoomID");

            migrationBuilder.CreateIndex(
                name: "IX_TransferHistories_TransferredBy",
                table: "TransferHistories",
                column: "TransferredBy");

            migrationBuilder.CreateIndex(
                name: "IX_TransferRequests_ApprovedBy",
                table: "TransferRequests",
                column: "ApprovedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TransferRequests_EquipmentID",
                table: "TransferRequests",
                column: "EquipmentID");

            migrationBuilder.CreateIndex(
                name: "IX_TransferRequests_FromRoomID",
                table: "TransferRequests",
                column: "FromRoomID");

            migrationBuilder.CreateIndex(
                name: "IX_TransferRequests_ProposedBy",
                table: "TransferRequests",
                column: "ProposedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TransferRequests_ToRoomID",
                table: "TransferRequests",
                column: "ToRoomID");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                filter: "([IsActive]=(1))");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Lockout",
                table: "Users",
                column: "LockoutUntil",
                filter: "([LockoutUntil] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Role",
                table: "Users",
                column: "Role",
                filter: "([IsActive]=(1))");

            migrationBuilder.CreateIndex(
                name: "UQ_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Users_UserCode",
                table: "Users",
                column: "UserCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DisposalRequests");

            migrationBuilder.DropTable(
                name: "EquipmentStatusLogs");

            migrationBuilder.DropTable(
                name: "LecturerRooms");

            migrationBuilder.DropTable(
                name: "MaintenanceTickets");

            migrationBuilder.DropTable(
                name: "Notifications");

            migrationBuilder.DropTable(
                name: "PasswordResetTokens");

            migrationBuilder.DropTable(
                name: "RoomStatusLogs");

            migrationBuilder.DropTable(
                name: "TransferHistories");

            migrationBuilder.DropTable(
                name: "TransferRequests");

            migrationBuilder.DropTable(
                name: "IncidentReports");

            migrationBuilder.DropTable(
                name: "Equipments");

            migrationBuilder.DropTable(
                name: "EquipmentCategories");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "Rooms");
        }
    }
}
