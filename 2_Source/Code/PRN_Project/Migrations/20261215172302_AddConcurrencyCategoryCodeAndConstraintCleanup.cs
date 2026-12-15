using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PRN_Project.Migrations
{
    /// <inheritdoc />
    public partial class AddConcurrencyCategoryCodeAndConstraintCleanup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Chuyển dữ liệu cũ có Status = 'UnderMaintenance' sang 'PendingRepair'
            migrationBuilder.Sql(@"
                UPDATE Equipments
                SET Status = 'PendingRepair'
                WHERE Status = 'UnderMaintenance';
            ");

            // 2. Chuyển dữ liệu phòng cũ có RoomType = N'Nhà vệ sinh (WC)' sang N'Phòng học (P)'
            migrationBuilder.Sql(@"
                UPDATE Rooms
                SET RoomType = N'Phòng học (P)'
                WHERE RoomType = N'Nhà vệ sinh (WC)';
            ");

            // 3. Dọn dữ liệu trùng lặp trước khi tạo Filtered Unique Index
            migrationBuilder.Sql(@"
                ;WITH RankedIncidents AS (
                    SELECT IncidentID,
                           ROW_NUMBER() OVER (PARTITION BY EquipmentID ORDER BY ReportedAt DESC, IncidentID DESC) AS rn
                    FROM IncidentReports
                    WHERE Status IN ('Pending', 'InProgress')
                )
                UPDATE ir
                SET Status = 'Cancelled',
                    ResolutionNote = N'Đóng tự động do trùng lặp khi nâng cấp hệ thống.',
                    ResolvedAt = CASE WHEN ir.ReportedAt > GETDATE() THEN ir.ReportedAt ELSE GETDATE() END
                FROM IncidentReports ir
                INNER JOIN RankedIncidents r ON ir.IncidentID = r.IncidentID
                WHERE r.rn > 1;

                ;WITH RankedTransfers AS (
                    SELECT RequestID,
                           ROW_NUMBER() OVER (PARTITION BY EquipmentID ORDER BY ProposedAt DESC, RequestID DESC) AS rn
                    FROM TransferRequests
                    WHERE Status = 'Pending'
                )
                UPDATE tr
                SET Status = 'Rejected',
                    AdminNote = N'Từ chối tự động do trùng lặp khi nâng cấp hệ thống.',
                    DecidedAt = CASE WHEN tr.ProposedAt > GETDATE() THEN tr.ProposedAt ELSE GETDATE() END
                FROM TransferRequests tr
                INNER JOIN RankedTransfers r ON tr.RequestID = r.RequestID
                WHERE r.rn > 1;
            ");

            // 4. Thêm CategoryCode nullable tạm thời, backfill không trùng rồi chuyển NOT NULL + Unique Index
            migrationBuilder.AddColumn<string>(
                name: "CategoryCode",
                table: "EquipmentCategories",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.Sql(@"
                ;WITH BaseCodes AS (
                    SELECT
                        CategoryID,
                        CASE
                            WHEN LOWER(LTRIM(RTRIM(CategoryName))) = N'máy chiếu' THEN N'MC'
                            WHEN LOWER(LTRIM(RTRIM(CategoryName))) = N'âm thanh' THEN N'AT'
                            WHEN LOWER(LTRIM(RTRIM(CategoryName))) = N'máy tính' THEN N'MT'
                            WHEN LOWER(LTRIM(RTRIM(CategoryName))) = N'điều hòa' THEN N'DH'
                            ELSE N'CAT' + CAST(CategoryID AS NVARCHAR(17))
                        END AS CandidateCode
                    FROM EquipmentCategories
                    WHERE CategoryCode IS NULL OR LTRIM(RTRIM(CategoryCode)) = ''
                ),
                DedupCodes AS (
                    SELECT
                        CategoryID,
                        CandidateCode,
                        ROW_NUMBER() OVER (PARTITION BY CandidateCode ORDER BY CategoryID) AS rn
                    FROM BaseCodes
                )
                UPDATE ec
                SET CategoryCode = CASE
                    WHEN d.rn = 1 AND NOT EXISTS (
                        SELECT 1 FROM EquipmentCategories existing
                        WHERE existing.CategoryCode = d.CandidateCode AND existing.CategoryID <> d.CategoryID
                    )
                        THEN d.CandidateCode
                    ELSE LEFT(d.CandidateCode, 20 - LEN(CAST(d.CategoryID AS NVARCHAR(17)))) + CAST(d.CategoryID AS NVARCHAR(17))
                END
                FROM EquipmentCategories ec
                INNER JOIN DedupCodes d ON ec.CategoryID = d.CategoryID;
            ");

            migrationBuilder.AlterColumn<string>(
                name: "CategoryCode",
                table: "EquipmentCategories",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "UQ_EquipmentCategories_Code",
                table: "EquipmentCategories",
                column: "CategoryCode",
                unique: true);

            // 5. Cập nhật Check Constraints cho Equipments.Status, Rooms.RoomType và View vw_DashboardStats
            migrationBuilder.Sql(@"
                DECLARE @EquipStatusConstraint NVARCHAR(200);
                SELECT @EquipStatusConstraint = name
                FROM sys.check_constraints
                WHERE parent_object_id = OBJECT_ID('Equipments')
                  AND definition LIKE '%UnderMaintenance%';

                IF @EquipStatusConstraint IS NULL
                BEGIN
                    SELECT @EquipStatusConstraint = name
                    FROM sys.check_constraints
                    WHERE parent_object_id = OBJECT_ID('Equipments')
                      AND definition LIKE '%InUse%'
                      AND definition LIKE '%Disposed%';
                END

                IF @EquipStatusConstraint IS NOT NULL
                BEGIN
                    EXEC('ALTER TABLE Equipments DROP CONSTRAINT [' + @EquipStatusConstraint + ']');
                END

                ALTER TABLE Equipments
                ADD CONSTRAINT CHK_Equipments_Status CHECK (Status IN (
                    'InUse', 'PendingRepair', 'ProposedDisposal', 'Disposed'
                ));

                DECLARE @RoomTypeConstraint NVARCHAR(200);
                SELECT @RoomTypeConstraint = name
                FROM sys.check_constraints
                WHERE parent_object_id = OBJECT_ID('Rooms')
                  AND definition LIKE '%RoomType%';

                IF @RoomTypeConstraint IS NOT NULL
                BEGIN
                    EXEC('ALTER TABLE Rooms DROP CONSTRAINT [' + @RoomTypeConstraint + ']');
                END

                ALTER TABLE Rooms
                ADD CONSTRAINT CHK_Rooms_RoomType CHECK (RoomType IN (
                    N'Phòng học (P)', N'Phòng LAB', N'Phòng hội trường',
                    N'Lý thuyết', N'Thực hành', N'Hội trường', N'Khác'
                ));
            ");

            migrationBuilder.Sql(@"
                CREATE OR ALTER VIEW vw_DashboardStats AS
                SELECT
                    (SELECT COUNT(*) FROM Equipments WHERE Status = 'InUse' AND IsActive = 1)               AS TotalInUse,
                    (SELECT COUNT(*) FROM Equipments WHERE Status = 'PendingRepair' AND IsActive = 1)       AS TotalPendingRepair,
                    0                                                                                       AS TotalUnderMaintenance,
                    (SELECT COUNT(*) FROM Equipments WHERE Status = 'ProposedDisposal' AND IsActive = 1)    AS TotalProposedDisposal,
                    (SELECT COUNT(*) FROM Equipments WHERE Status = 'Disposed' AND IsActive = 1)            AS TotalDisposed,
                    (SELECT COUNT(*) FROM IncidentReports WHERE Status = 'Pending')                         AS OpenIncidents,
                    (SELECT COUNT(*) FROM IncidentReports WHERE IsOverdue = 1)                              AS OverdueIncidents,
                    (SELECT COUNT(*) FROM DisposalRequests WHERE Status = 'Pending')                        AS PendingDisposals;
            ");

            // 6. Thêm RowVersion cho 4 bảng và tạo 2 Filtered Unique Indexes
            migrationBuilder.Sql(@"
                IF EXISTS (
                    SELECT 1 FROM sys.indexes
                    WHERE name = 'IX_TransferRequests_EquipmentID'
                      AND object_id = OBJECT_ID('TransferRequests')
                )
                BEGIN
                    DROP INDEX [IX_TransferRequests_EquipmentID] ON [TransferRequests];
                END
            ");

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "TransferRequests",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "IncidentReports",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Equipments",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "EquipmentRequests",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateIndex(
                name: "IX_UQ_TransferReq_PendingEquipment",
                table: "TransferRequests",
                column: "EquipmentID",
                unique: true,
                filter: "([Status] = 'Pending')");

            migrationBuilder.CreateIndex(
                name: "IX_UQ_Incident_ActiveEquipment",
                table: "IncidentReports",
                column: "EquipmentID",
                unique: true,
                filter: "([Status] IN ('Pending', 'InProgress'))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UQ_TransferReq_PendingEquipment",
                table: "TransferRequests");

            migrationBuilder.DropIndex(
                name: "IX_UQ_Incident_ActiveEquipment",
                table: "IncidentReports");

            migrationBuilder.DropIndex(
                name: "UQ_EquipmentCategories_Code",
                table: "EquipmentCategories");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "TransferRequests");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "IncidentReports");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Equipments");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "EquipmentRequests");

            migrationBuilder.DropColumn(
                name: "CategoryCode",
                table: "EquipmentCategories");

            migrationBuilder.CreateIndex(
                name: "IX_TransferRequests_EquipmentID",
                table: "TransferRequests",
                column: "EquipmentID");
        }
    }
}
