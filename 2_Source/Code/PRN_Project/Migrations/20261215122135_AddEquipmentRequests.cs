using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PRN_Project.Migrations
{
    /// <inheritdoc />
    public partial class AddEquipmentRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EquipmentRequests",
                columns: table => new
                {
                    RequestID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoomID = table.Column<int>(type: "int", nullable: false),
                    CategoryID = table.Column<int>(type: "int", nullable: false),
                    RequestedBy = table.Column<int>(type: "int", nullable: false),
                    ApprovedBy = table.Column<int>(type: "int", nullable: true),
                    AssignedTo = table.Column<int>(type: "int", nullable: true),
                    Quantity = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Pending"),
                    RequestedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(getdate())"),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    AdminNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    HandoverNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentRequests", x => x.RequestID);
                    table.ForeignKey(
                        name: "FK_EquipReq_ApprovedBy",
                        column: x => x.ApprovedBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_EquipReq_AssignedTo",
                        column: x => x.AssignedTo,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_EquipReq_Category",
                        column: x => x.CategoryID,
                        principalTable: "EquipmentCategories",
                        principalColumn: "CategoryID");
                    table.ForeignKey(
                        name: "FK_EquipReq_RequestedBy",
                        column: x => x.RequestedBy,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_EquipReq_Room",
                        column: x => x.RoomID,
                        principalTable: "Rooms",
                        principalColumn: "RoomID");
                });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentRequests_ApprovedBy",
                table: "EquipmentRequests",
                column: "ApprovedBy");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentRequests_CategoryID",
                table: "EquipmentRequests",
                column: "CategoryID");

            migrationBuilder.CreateIndex(
                name: "IX_EquipReq_AssignedTo",
                table: "EquipmentRequests",
                columns: new[] { "AssignedTo", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipReq_RequestedBy",
                table: "EquipmentRequests",
                columns: new[] { "RequestedBy", "RequestedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_EquipReq_Room",
                table: "EquipmentRequests",
                columns: new[] { "RoomID", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipReq_Status",
                table: "EquipmentRequests",
                columns: new[] { "Status", "RequestedAt" },
                descending: new[] { false, true });

            migrationBuilder.Sql(@"
                DECLARE @NotifConstraintName nvarchar(200);
                SELECT @NotifConstraintName = Name
                FROM sys.check_constraints
                WHERE parent_object_id = OBJECT_ID('Notifications')
                  AND definition LIKE '%IncidentReported%';

                IF @NotifConstraintName IS NOT NULL
                BEGIN
                    EXEC('ALTER TABLE Notifications DROP CONSTRAINT [' + @NotifConstraintName + ']');
                END

                ALTER TABLE Notifications
                ADD CONSTRAINT CK_Notifications_Type CHECK (Type IN (
                    'IncidentReported', 'IncidentResolved',
                    'PasswordReset', 'WarrantyExpiry',
                    'DisposalProposed', 'DisposalDecided', 'IncidentAssigned', 'IncidentAccepted',
                    'TransferProposed', 'TransferApproved', 'TransferRejected',
                    'EquipmentRequested', 'EquipmentRequestAssigned', 'EquipmentRequestCompleted', 'EquipmentRequestRejected'
                ));
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EquipmentRequests");
        }
    }
}
