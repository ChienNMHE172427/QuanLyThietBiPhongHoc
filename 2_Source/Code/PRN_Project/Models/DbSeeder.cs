using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using PRN_Project.Helpers;

namespace PRN_Project.Models
{
    public static class DbSeeder
    {
        public static void Seed(AppDbContext context)
        {
            if (!context.Database.IsRelational())
            {
                context.Database.EnsureCreated();
            }

            SeedUsers(context);
            SeedRoomsAndCategories(context);
            SeedLecturerRooms(context);
            SeedEquipments(context);
            SeedWorkflowData(context);
        }

        private static void SeedUsers(AppDbContext context)
        {
            var now = DateTime.Now;

            EnsureUser(context, "ADMIN001", "System Administrator", "admin@cems.com", "Admin@123", "Admin", "0901000001", true, now);
            EnsureUser(context, "ADM002", "Trần Quản Trị", "admin2@cems.com", "Admin@123", "Admin", "0901000002", true, now);

            EnsureUser(context, "TECH001", "Tech Support", "tech@cems.com", "Tech@123", "Technician", "0902000001", true, now);
            EnsureUser(context, "TECH002", "Lê Kỹ Thuật", "tech2@cems.com", "Tech@123", "Technician", "0902000002", true, now);

            EnsureUser(context, "LEC001", "Lecturer Nguyen", "lecturer@cems.com", "Lecturer@123", "Lecturer", "0903000001", true, now);
            EnsureUser(context, "LEC002", "Phạm Giảng Viên", "lecturer2@cems.com", "Lecturer@123", "Lecturer", "0903000002", true, now);
            EnsureUser(context, "LEC003", "Tài Khoản Bị Khóa", "locked.lecturer@cems.com", "Lecturer@123", "Lecturer", "0903000003", false, now);

            context.SaveChanges();
        }

        private static void SeedRoomsAndCategories(AppDbContext context)
        {
            var now = DateTime.Now;

            EnsureCategory(context, "Máy chiếu", "Thiết bị trình chiếu trong phòng học", now);
            EnsureCategory(context, "Âm thanh", "Thiết bị âm thanh phục vụ giảng dạy", now);
            EnsureCategory(context, "Máy tính", "Máy tính phục vụ phòng học và thực hành", now);
            EnsureCategory(context, "Điều hòa", "Thiết bị điều hòa không khí phòng học", now);
            context.SaveChanges();

            EnsureRoom(context, "AL-101", "AL-101", "Alpha", 35, "Phòng học (P)", true, now);
            EnsureRoom(context, "AL-202", "AL-202", "Alpha", 35, "Phòng học (P)", true, now);
            EnsureRoom(context, "BE-301", "BE-301", "Beta", 35, "Phòng LAB", true, now);
            EnsureRoom(context, "GA-101", "GA-101", "Gamma", 80, "Phòng hội trường", true, now);
            EnsureRoom(context, "DE-404", "DE-404", "Delta", 20, "Phòng học (P)", false, now);
            context.SaveChanges();
        }

        private static void SeedLecturerRooms(AppDbContext context)
        {
            var lec1 = context.Users.FirstOrDefault(u => u.UserCode == "LEC001");
            var lec2 = context.Users.FirstOrDefault(u => u.UserCode == "LEC002");

            var roomAl101 = context.Rooms.FirstOrDefault(r => r.RoomCode == "AL-101");
            var roomAl202 = context.Rooms.FirstOrDefault(r => r.RoomCode == "AL-202");
            var roomBe301 = context.Rooms.FirstOrDefault(r => r.RoomCode == "BE-301");
            var roomGa101 = context.Rooms.FirstOrDefault(r => r.RoomCode == "GA-101");

            var now = DateTime.Now;

            if (lec1 != null)
            {
                if (roomAl101 != null) EnsureLecturerRoom(context, lec1.UserId, roomAl101.RoomId, now);
                if (roomAl202 != null) EnsureLecturerRoom(context, lec1.UserId, roomAl202.RoomId, now);
                if (roomGa101 != null) EnsureLecturerRoom(context, lec1.UserId, roomGa101.RoomId, now);
            }

            if (lec2 != null)
            {
                if (roomBe301 != null) EnsureLecturerRoom(context, lec2.UserId, roomBe301.RoomId, now);
                if (roomAl101 != null) EnsureLecturerRoom(context, lec2.UserId, roomAl101.RoomId, now);
            }

            context.SaveChanges();
        }

        private static void SeedEquipments(AppDbContext context)
        {
            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(DateTime.Today);

            var adminUser = context.Users.FirstOrDefault(u => u.UserCode == "ADMIN001")
                ?? context.Users.OrderBy(u => u.UserId).FirstOrDefault();

            if (adminUser == null)
            {
                return;
            }

            var projectorCategory = context.EquipmentCategories.First(c => c.CategoryName == "Máy chiếu");
            var audioCategory = context.EquipmentCategories.First(c => c.CategoryName == "Âm thanh");
            var computerCategory = context.EquipmentCategories.First(c => c.CategoryName == "Máy tính");
            var acCategory = context.EquipmentCategories.First(c => c.CategoryName == "Điều hòa");

            var roomAl101 = context.Rooms.First(r => r.RoomCode == "AL-101");
            var roomAl202 = context.Rooms.First(r => r.RoomCode == "AL-202");
            var roomBe301 = context.Rooms.First(r => r.RoomCode == "BE-301");
            var roomGa101 = context.Rooms.First(r => r.RoomCode == "GA-101");

            EnsureEquipment(context, "EQ-P101-PRJ-001", "Máy chiếu Epson EB-X49", projectorCategory.CategoryId, roomAl101.RoomId,
                "EPX49-P101-001", "Epson", "FPT Trading", today.AddYears(-1), today.AddYears(1), "InUse", adminUser.UserId, now);
            EnsureEquipment(context, "EQ-P101-SPK-001", "Loa treo tường TOA BS-1030", audioCategory.CategoryId, roomAl101.RoomId,
                "TOA-P101-001", "TOA", "Audio Pro VN", today.AddMonths(-8), today.AddMonths(4), "InUse", adminUser.UserId, now);
            EnsureEquipment(context, "EQ-P101-MIC-001", "Micro không dây Shure BLX24", audioCategory.CategoryId, roomAl101.RoomId,
                "SHURE-P101-001", "Shure", "Audio Pro VN", today.AddMonths(-6), today.AddMonths(6), "InUse", adminUser.UserId, now);

            EnsureEquipment(context, "EQ-P202-PRJ-001", "Máy chiếu Sony VPL-EX575", projectorCategory.CategoryId, roomAl202.RoomId,
                "SONY-P202-001", "Sony", "Sony Center VN", today.AddMonths(-14), today.AddMonths(10), "InUse", adminUser.UserId, now);
            EnsureEquipment(context, "EQ-P202-PC-001", "Máy tính giảng viên Dell OptiPlex", computerCategory.CategoryId, roomAl202.RoomId,
                "DELL-P202-001", "Dell", "Phong Vũ", today.AddYears(-2), today.AddMonths(3), "InUse", adminUser.UserId, now);
            EnsureEquipment(context, "EQ-P202-AC-001", "Điều hòa Panasonic Inverter 18000BTU", acCategory.CategoryId, roomAl202.RoomId,
                "PANA-P202-001", "Panasonic", "Điện Máy Xanh", today.AddYears(-4), today.AddYears(-1), "InUse", adminUser.UserId, now);

            EnsureEquipment(context, "EQ-LAB301-PC-001", "Máy tính thực hành 01", computerCategory.CategoryId, roomBe301.RoomId,
                "LAB301-PC-001", "HP", "FPT Synnex", today.AddMonths(-10), today.AddMonths(14), "InUse", adminUser.UserId, now);
            EnsureEquipment(context, "EQ-LAB301-PC-002", "Máy tính thực hành 02", computerCategory.CategoryId, roomBe301.RoomId,
                "LAB301-PC-002", "HP", "FPT Synnex", today.AddMonths(-10), today.AddMonths(14), "InUse", adminUser.UserId, now);
            EnsureEquipment(context, "EQ-LAB301-PRJ-001", "Máy chiếu BenQ MW560", projectorCategory.CategoryId, roomBe301.RoomId,
                "BENQ-LAB301-001", "BenQ", "BenQ Official", today.AddMonths(-9), today.AddMonths(3), "InUse", adminUser.UserId, now);
            EnsureEquipment(context, "EQ-LAB301-PRJ-002", "Máy chiếu Optoma X400LVe", projectorCategory.CategoryId, roomBe301.RoomId,
                "OPT-LAB301-002", "Optoma", "Bảo An Tech", today.AddYears(-2), today.AddMonths(2), "InUse", adminUser.UserId, now);

            EnsureEquipment(context, "EQ-GA101-AC-001", "Điều hòa Daikin 24000BTU", acCategory.CategoryId, roomGa101.RoomId,
                "DAIKIN-GA101-001", "Daikin", "Điện Máy Xanh", today.AddMonths(-23).AddDays(-15), today.AddDays(15), "InUse", adminUser.UserId, now);
            EnsureEquipment(context, "EQ-STO-PRJ-001", "Máy chiếu dự phòng Epson EB-E01", projectorCategory.CategoryId, null,
                "EPSON-STO-001", "Epson", "FPT Trading", today.AddMonths(-3), today.AddMonths(21), "InUse", adminUser.UserId, now);
            EnsureEquipment(context, "EQ-OLD-PC-001", "Máy tính cũ Dell Vostro 3670", computerCategory.CategoryId, null,
                "DELL-OLD-001", "Dell", "Phong Vũ", today.AddYears(-5), today.AddYears(-2), "InUse", adminUser.UserId, now);

            context.SaveChanges();
        }

        private static void SeedWorkflowData(AppDbContext context)
        {
            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(DateTime.Today);

            // Dọn dữ liệu EquipmentRequests legacy có Status = "InProgress" về "Pending"
            var legacyInProgressRequests = context.EquipmentRequests
                .Where(r => r.Status == "InProgress")
                .ToList();
            if (legacyInProgressRequests.Any())
            {
                foreach (var req in legacyInProgressRequests)
                {
                    req.Status = "Pending";
                    req.AssignedTo = null;
                    req.ApprovedBy = null;
                    req.DecidedAt = null;
                }
                context.SaveChanges();
            }

            var admin = context.Users.FirstOrDefault(u => u.UserCode == "ADMIN001");
            var tech1 = context.Users.FirstOrDefault(u => u.UserCode == "TECH001");
            var tech2 = context.Users.FirstOrDefault(u => u.UserCode == "TECH002");
            var lec1 = context.Users.FirstOrDefault(u => u.UserCode == "LEC001");
            var lec2 = context.Users.FirstOrDefault(u => u.UserCode == "LEC002");

            if (admin == null || tech1 == null || tech2 == null || lec1 == null || lec2 == null)
            {
                return;
            }

            var roomAl101 = context.Rooms.First(r => r.RoomCode == "AL-101");
            var roomAl202 = context.Rooms.First(r => r.RoomCode == "AL-202");
            var roomBe301 = context.Rooms.First(r => r.RoomCode == "BE-301");
            var roomGa101 = context.Rooms.First(r => r.RoomCode == "GA-101");
            var roomDe404 = context.Rooms.First(r => r.RoomCode == "DE-404");

            // 1. RoomStatusLogs
            if (!context.RoomStatusLogs.Any())
            {
                context.RoomStatusLogs.AddRange(
                    new RoomStatusLog { RoomId = roomAl101.RoomId, ChangedBy = admin.UserId, OldStatus = null, NewStatus = true, ChangeReason = "Thêm phòng mới", ChangedAt = now.AddDays(-30) },
                    new RoomStatusLog { RoomId = roomAl202.RoomId, ChangedBy = admin.UserId, OldStatus = null, NewStatus = true, ChangeReason = "Thêm phòng mới", ChangedAt = now.AddDays(-30) },
                    new RoomStatusLog { RoomId = roomBe301.RoomId, ChangedBy = admin.UserId, OldStatus = null, NewStatus = true, ChangeReason = "Thêm phòng mới", ChangedAt = now.AddDays(-30) },
                    new RoomStatusLog { RoomId = roomGa101.RoomId, ChangedBy = admin.UserId, OldStatus = null, NewStatus = true, ChangeReason = "Thêm phòng mới", ChangedAt = now.AddDays(-25) },
                    new RoomStatusLog { RoomId = roomDe404.RoomId, ChangedBy = admin.UserId, OldStatus = true, NewStatus = false, ChangeReason = "Tạm ngưng phòng học để bảo trì hạ tầng", ChangedAt = now.AddDays(-10) }
                );
                context.SaveChanges();
            }

            var eqP101Prj = context.Equipments.First(e => e.AssetCode == "EQ-P101-PRJ-001");
            var eqP101Spk = context.Equipments.First(e => e.AssetCode == "EQ-P101-SPK-001");
            var eqP101Mic = context.Equipments.First(e => e.AssetCode == "EQ-P101-MIC-001");
            var eqP202Prj = context.Equipments.First(e => e.AssetCode == "EQ-P202-PRJ-001");
            var eqP202Pc = context.Equipments.First(e => e.AssetCode == "EQ-P202-PC-001");
            var eqP202Ac = context.Equipments.First(e => e.AssetCode == "EQ-P202-AC-001");
            var eqLabPc1 = context.Equipments.First(e => e.AssetCode == "EQ-LAB301-PC-001");
            var eqLabPc2 = context.Equipments.First(e => e.AssetCode == "EQ-LAB301-PC-002");
            var eqLabPrj2 = context.Equipments.First(e => e.AssetCode == "EQ-LAB301-PRJ-002");
            var eqGaAc1 = context.Equipments.First(e => e.AssetCode == "EQ-GA101-AC-001");
            var eqOldPc = context.Equipments.First(e => e.AssetCode == "EQ-OLD-PC-001");

            // 2. Initial TransferHistories & EquipmentStatusLogs
            if (!context.TransferHistories.Any() && !context.EquipmentStatusLogs.Any())
            {
                context.TransferHistories.AddRange(
                    new TransferHistory { EquipmentId = eqP101Prj.EquipmentId, FromRoomId = null, ToRoomId = roomAl101.RoomId, TransferredBy = admin.UserId, TransferDate = now.AddDays(-20), Reason = "Khởi tạo thiết bị mới và bàn giao phòng học." },
                    new TransferHistory { EquipmentId = eqP202Prj.EquipmentId, FromRoomId = roomGa101.RoomId, ToRoomId = roomAl202.RoomId, TransferredBy = admin.UserId, TransferDate = now.AddDays(-12), Reason = "Điều chuyển máy chiếu phục vụ lịch giảng dạy phòng AL202." },
                    new TransferHistory { EquipmentId = eqLabPc1.EquipmentId, FromRoomId = null, ToRoomId = roomBe301.RoomId, TransferredBy = admin.UserId, TransferDate = now.AddDays(-18), Reason = "Cấp phát máy tính cho phòng LAB BE301." }
                );

                context.EquipmentStatusLogs.AddRange(
                    new EquipmentStatusLog { EquipmentId = eqP101Prj.EquipmentId, ChangedBy = admin.UserId, OldStatus = null, NewStatus = "InUse", FieldChanged = "Status", OldValue = null, NewValue = "InUse", ChangeReason = "Thêm mới thiết bị vào hệ thống.", ChangedAt = now.AddDays(-20) },
                    new EquipmentStatusLog { EquipmentId = eqP202Pc.EquipmentId, ChangedBy = admin.UserId, OldStatus = null, NewStatus = "InUse", FieldChanged = "Status", OldValue = null, NewValue = "InUse", ChangeReason = "Thêm mới thiết bị vào hệ thống.", ChangedAt = now.AddDays(-20) }
                );
                context.SaveChanges();
            }

            // 3. IncidentReports + MaintenanceTickets
            if (!context.IncidentReports.Any())
            {
                // 3a. 2 sự cố Pending chưa phân công cùng phòng AL101 (test Assign đơn lẻ & GroupedIncidents)
                var incGroup1 = new IncidentReport
                {
                    EquipmentId = eqP101Spk.EquipmentId,
                    RoomId = roomAl101.RoomId,
                    ReportedBy = lec1.UserId,
                    AssignedTo = null,
                    Description = "Loa phòng AL101 bị rè lớn và mất tiếng kênh trái khi mở âm lượng trên 50%.",
                    Status = "Pending",
                    ReportedAt = now.AddMinutes(-20),
                    IsOverdue = false
                };
                var incGroup2 = new IncidentReport
                {
                    EquipmentId = eqP101Mic.EquipmentId,
                    RoomId = roomAl101.RoomId,
                    ReportedBy = lec2.UserId,
                    AssignedTo = null,
                    Description = "Micro không dây không bắt tín hiệu với đầu thu dù đã thay pin mới.",
                    Status = "Pending",
                    ReportedAt = now.AddMinutes(-18),
                    IsOverdue = false
                };

                // 3b. Sự cố Pending đã phân công cho TECH001 (TECH001 test Accept)
                var incAssignedPending = new IncidentReport
                {
                    EquipmentId = eqP202Prj.EquipmentId,
                    RoomId = roomAl202.RoomId,
                    ReportedBy = lec1.UserId,
                    AssignedTo = tech1.UserId,
                    Description = "Máy chiếu bật nguồn 2 phút tự tắt và báo đèn Lamp đỏ.",
                    Status = "Pending",
                    ReportedAt = now.AddHours(-3),
                    IsOverdue = false
                };

                // 3c. Sự cố InProgress của TECH001 (TECH001 test Resolve)
                var incInProgress = new IncidentReport
                {
                    EquipmentId = eqLabPc2.EquipmentId,
                    RoomId = roomBe301.RoomId,
                    ReportedBy = lec2.UserId,
                    AssignedTo = tech1.UserId,
                    Description = "Máy tính số 02 không nhận mạng LAN và mất cổng HDMI xuất màn hình.",
                    Status = "InProgress",
                    ReportedAt = now.AddHours(-5),
                    IsOverdue = false
                };

                // 3d. Sự cố InProgress của TECH002 có MaintenanceTicket gửi sửa ngoài
                var incExternalRepair = new IncidentReport
                {
                    EquipmentId = eqLabPrj2.EquipmentId,
                    RoomId = roomBe301.RoomId,
                    ReportedBy = lec2.UserId,
                    AssignedTo = tech2.UserId,
                    Description = "Bóng đèn máy chiếu cháy hoàn toàn, cần gửi hãng thay linh kiện.",
                    Status = "InProgress",
                    ReportedAt = now.AddDays(-2),
                    IsOverdue = false
                };

                // 3e. Sự cố đã Resolved
                var incResolved = new IncidentReport
                {
                    EquipmentId = eqP202Pc.EquipmentId,
                    RoomId = roomAl202.RoomId,
                    ReportedBy = lec1.UserId,
                    AssignedTo = tech2.UserId,
                    Description = "Máy tính giảng viên khởi động chậm và báo lỗi driver âm thanh.",
                    Status = "Resolved",
                    ReportedAt = now.AddDays(-5),
                    ResolvedAt = now.AddDays(-4),
                    ResolutionNote = "Đã cài lại driver Realtek Audio và dọn dẹp ổ cứng hệ thống.",
                    IsOverdue = false
                };

                // 3f. Sự cố đã Cancelled
                var incCancelled = new IncidentReport
                {
                    EquipmentId = eqP101Prj.EquipmentId,
                    RoomId = roomAl101.RoomId,
                    ReportedBy = lec1.UserId,
                    AssignedTo = null,
                    Description = "Máy chiếu không lên hình (do chưa bật aptomat tổng của phòng).",
                    Status = "Cancelled",
                    ReportedAt = now.AddDays(-6),
                    ResolvedAt = now.AddDays(-6).AddMinutes(3),
                    ResolutionNote = "Giảng viên đã hoàn tác báo cáo.",
                    IsOverdue = false
                };

                context.IncidentReports.AddRange(incGroup1, incGroup2, incAssignedPending, incInProgress, incExternalRepair, incResolved, incCancelled);

                eqP101Spk.Status = "PendingRepair";
                eqP101Spk.UpdatedBy = lec1.UserId;
                eqP101Spk.UpdatedAt = now.AddMinutes(-20);

                eqP101Mic.Status = "PendingRepair";
                eqP101Mic.UpdatedBy = lec2.UserId;
                eqP101Mic.UpdatedAt = now.AddMinutes(-18);

                eqP202Prj.Status = "PendingRepair";
                eqP202Prj.UpdatedBy = lec1.UserId;
                eqP202Prj.UpdatedAt = now.AddHours(-3);

                eqLabPc2.Status = "PendingRepair";
                eqLabPc2.UpdatedBy = lec2.UserId;
                eqLabPc2.UpdatedAt = now.AddHours(-5);

                eqLabPrj2.Status = "PendingRepair";
                eqLabPrj2.UpdatedBy = lec2.UserId;
                eqLabPrj2.UpdatedAt = now.AddDays(-2);

                context.SaveChanges();

                context.MaintenanceTickets.Add(new MaintenanceTicket
                {
                    IncidentId = incExternalRepair.IncidentId,
                    EquipmentId = eqLabPrj2.EquipmentId,
                    CreatedBy = tech2.UserId,
                    ServiceProvider = "Trung tâm bảo hành Optoma Việt Nam",
                    EstimatedCost = 1850000m,
                    SentDate = today.AddDays(-1),
                    ExpectedReturnDate = today.AddDays(5),
                    Status = "Sent",
                    Notes = "Thay cụm bóng đèn chiếu chính hãng.",
                    CreatedAt = now.AddDays(-1)
                });

                context.EquipmentStatusLogs.AddRange(
                    new EquipmentStatusLog { EquipmentId = eqP101Spk.EquipmentId, ChangedBy = lec1.UserId, OldStatus = "InUse", NewStatus = "PendingRepair", FieldChanged = "Status", OldValue = "InUse", NewValue = "PendingRepair", ChangeReason = "Lecturer submitted an incident report.", ChangedAt = now.AddMinutes(-20) },
                    new EquipmentStatusLog { EquipmentId = eqP101Mic.EquipmentId, ChangedBy = lec2.UserId, OldStatus = "InUse", NewStatus = "PendingRepair", FieldChanged = "Status", OldValue = "InUse", NewValue = "PendingRepair", ChangeReason = "Lecturer submitted an incident report.", ChangedAt = now.AddMinutes(-18) },
                    new EquipmentStatusLog { EquipmentId = eqP202Prj.EquipmentId, ChangedBy = lec1.UserId, OldStatus = "InUse", NewStatus = "PendingRepair", FieldChanged = "Status", OldValue = "InUse", NewValue = "PendingRepair", ChangeReason = "Lecturer submitted an incident report.", ChangedAt = now.AddHours(-3) },
                    new EquipmentStatusLog { EquipmentId = eqLabPc2.EquipmentId, ChangedBy = lec2.UserId, OldStatus = "InUse", NewStatus = "PendingRepair", FieldChanged = "Status", OldValue = "InUse", NewValue = "PendingRepair", ChangeReason = "Lecturer submitted an incident report.", ChangedAt = now.AddHours(-5) },
                    new EquipmentStatusLog { EquipmentId = eqLabPrj2.EquipmentId, ChangedBy = lec2.UserId, OldStatus = "InUse", NewStatus = "PendingRepair", FieldChanged = "Status", OldValue = "InUse", NewValue = "PendingRepair", ChangeReason = "Lecturer submitted an incident report.", ChangedAt = now.AddDays(-2) },
                    new EquipmentStatusLog { EquipmentId = eqP202Pc.EquipmentId, ChangedBy = tech2.UserId, OldStatus = "PendingRepair", NewStatus = "InUse", FieldChanged = "Status", OldValue = "PendingRepair", NewValue = "InUse", ChangeReason = $"Kỹ thuật viên giải quyết sự cố #{incResolved.IncidentId}: Đã cài lại driver Realtek Audio.", ChangedAt = now.AddDays(-4) }
                );

                context.SaveChanges();
            }

            // 4. TransferRequests (Pending, Approved, Rejected)
            if (!context.TransferRequests.Any())
            {
                context.TransferRequests.AddRange(
                    new TransferRequest
                    {
                        EquipmentId = eqLabPc1.EquipmentId,
                        FromRoomId = roomBe301.RoomId,
                        ToRoomId = roomAl202.RoomId,
                        ProposedBy = tech1.UserId,
                        Reason = "Bổ sung máy tính thực hành cho lớp chuyên đề tại phòng AL202.",
                        Status = "Pending",
                        ProposedAt = now.AddHours(-2)
                    },
                    new TransferRequest
                    {
                        EquipmentId = eqP202Prj.EquipmentId,
                        FromRoomId = roomGa101.RoomId,
                        ToRoomId = roomAl202.RoomId,
                        ProposedBy = tech2.UserId,
                        ApprovedBy = admin.UserId,
                        Reason = "Chuyển máy chiếu Sony sang phòng AL202 sử dụng thường xuyên.",
                        Status = "Approved",
                        ProposedAt = now.AddDays(-13),
                        DecidedAt = now.AddDays(-12),
                        AdminNote = "Đồng ý điều chuyển theo nhu cầu giảng dạy."
                    },
                    new TransferRequest
                    {
                        EquipmentId = eqGaAc1.EquipmentId,
                        FromRoomId = roomGa101.RoomId,
                        ToRoomId = roomAl101.RoomId,
                        ProposedBy = tech1.UserId,
                        ApprovedBy = admin.UserId,
                        Reason = "Đề xuất tháo chuyển điều hòa sang phòng AL101.",
                        Status = "Rejected",
                        ProposedAt = now.AddDays(-7),
                        DecidedAt = now.AddDays(-6),
                        AdminNote = "Hội trường GA101 vẫn đang có lịch sử dụng cao, giữ nguyên thiết bị."
                    }
                );
                context.SaveChanges();
            }

            // 5. DisposalRequests (Pending, Approved, Rejected)
            if (!context.DisposalRequests.Any())
            {
                context.DisposalRequests.AddRange(
                    new DisposalRequest
                    {
                        EquipmentId = eqP202Ac.EquipmentId,
                        ProposedBy = tech1.UserId,
                        Reason = "Hỏng block nén và rò rỉ dàn lạnh, chi phí sửa chữa vượt quá 70% giá trị máy mới.",
                        Status = "Pending",
                        ProposedAt = now.AddHours(-4)
                    },
                    new DisposalRequest
                    {
                        EquipmentId = eqOldPc.EquipmentId,
                        ProposedBy = tech2.UserId,
                        ApprovedBy = admin.UserId,
                        Reason = "Hư hỏng mainboard và hết vòng đời sử dụng 5 năm, không còn linh kiện thay thế.",
                        Status = "Approved",
                        ProposedAt = now.AddDays(-15),
                        DecidedAt = now.AddDays(-14),
                        AdminNote = "Phê duyệt thanh lý theo biên bản kiểm kê."
                    },
                    new DisposalRequest
                    {
                        EquipmentId = eqP101Prj.EquipmentId,
                        ProposedBy = tech1.UserId,
                        ApprovedBy = admin.UserId,
                        Reason = "Độ sáng giảm nhẹ sau 1 năm sử dụng.",
                        Status = "Rejected",
                        ProposedAt = now.AddDays(-9),
                        DecidedAt = now.AddDays(-8),
                        AdminNote = "Thiết bị vẫn còn bảo hành và dùng tốt, chỉ cần vệ sinh lọc bụi."
                    }
                );

                eqP202Ac.Status = "ProposedDisposal";
                eqP202Ac.UpdatedBy = tech1.UserId;
                eqP202Ac.UpdatedAt = now.AddHours(-4);

                eqOldPc.Status = "Disposed";
                eqOldPc.CurrentRoomId = null;
                eqOldPc.UpdatedBy = admin.UserId;
                eqOldPc.UpdatedAt = now.AddDays(-14);

                context.EquipmentStatusLogs.AddRange(
                    new EquipmentStatusLog { EquipmentId = eqP202Ac.EquipmentId, ChangedBy = tech1.UserId, OldStatus = "InUse", NewStatus = "ProposedDisposal", FieldChanged = "Status", OldValue = "InUse", NewValue = "ProposedDisposal", ChangeReason = "Hỏng block nén, đề xuất thanh lý.", ChangedAt = now.AddHours(-4) },
                    new EquipmentStatusLog { EquipmentId = eqOldPc.EquipmentId, ChangedBy = admin.UserId, OldStatus = "ProposedDisposal", NewStatus = "Disposed", FieldChanged = "Status", OldValue = "ProposedDisposal", NewValue = "Disposed", ChangeReason = "Phê duyệt thanh lý theo biên bản kiểm kê.", ChangedAt = now.AddDays(-14) }
                );

                context.SaveChanges();
            }

            // 6. Notifications liên kết với các entity vừa tạo
            if (!context.Notifications.Any())
            {
                var firstPendingIncident = context.IncidentReports.FirstOrDefault(i => i.EquipmentId == eqP101Spk.EquipmentId);
                var assignedPendingIncident = context.IncidentReports.FirstOrDefault(i => i.EquipmentId == eqP202Prj.EquipmentId);
                var resolvedIncident = context.IncidentReports.FirstOrDefault(i => i.EquipmentId == eqP202Pc.EquipmentId);
                var pendingTransfer = context.TransferRequests.FirstOrDefault(t => t.Status == "Pending");
                var pendingDisposal = context.DisposalRequests.FirstOrDefault(d => d.Status == "Pending");

                var notifications = new List<Notification>();

                if (firstPendingIncident != null)
                {
                    notifications.Add(new Notification
                    {
                        RecipientId = admin.UserId,
                        Title = "Báo cáo sự cố mới",
                        Message = $"{lec1.FullName} đã báo hỏng {eqP101Spk.AssetCode} - {eqP101Spk.EquipmentName} tại {roomAl101.RoomCode}.",
                        Type = "IncidentReported",
                        IsRead = false,
                        SentAt = now.AddMinutes(-20),
                        RelatedEntityType = "IncidentReport",
                        RelatedEntityId = firstPendingIncident.IncidentId
                    });
                }

                if (pendingTransfer != null)
                {
                    notifications.Add(new Notification
                    {
                        RecipientId = admin.UserId,
                        Title = "Yêu cầu luân chuyển thiết bị mới",
                        Message = $"{tech1.FullName} đã đề xuất luân chuyển thiết bị {eqLabPc1.AssetCode} sang phòng {roomAl202.RoomCode}.",
                        Type = "TransferProposed",
                        IsRead = false,
                        SentAt = now.AddHours(-2),
                        RelatedEntityType = "TransferRequest",
                        RelatedEntityId = pendingTransfer.RequestId
                    });
                }

                if (pendingDisposal != null)
                {
                    notifications.Add(new Notification
                    {
                        RecipientId = admin.UserId,
                        Title = "Yêu cầu phê duyệt thanh lý",
                        Message = $"{tech1.FullName} đã đề xuất thanh lý thiết bị {eqP202Ac.AssetCode} - {eqP202Ac.EquipmentName}.",
                        Type = "DisposalProposed",
                        IsRead = false,
                        SentAt = now.AddHours(-4),
                        RelatedEntityType = "DisposalRequest",
                        RelatedEntityId = pendingDisposal.DisposalId
                    });
                }

                if (assignedPendingIncident != null)
                {
                    notifications.Add(new Notification
                    {
                        RecipientId = tech1.UserId,
                        Title = "Phân công xử lý sự cố mới",
                        Message = $"Bạn đã được phân công xử lý sự cố INC-#{assignedPendingIncident.IncidentId}. Vui lòng kiểm tra và tiếp nhận yêu cầu.",
                        Type = "IncidentAssigned",
                        IsRead = false,
                        SentAt = now.AddHours(-2),
                        RelatedEntityType = "IncidentReport",
                        RelatedEntityId = assignedPendingIncident.IncidentId
                    });
                }

                if (resolvedIncident != null)
                {
                    notifications.Add(new Notification
                    {
                        RecipientId = lec1.UserId,
                        Title = "Sự cố phòng học đã xử lý xong",
                        Message = $"Báo cáo sự cố cho thiết bị {eqP202Pc.AssetCode} tại phòng {roomAl202.RoomCode} đã hoàn thành.",
                        Type = "IncidentResolved",
                        IsRead = false,
                        SentAt = now.AddDays(-4),
                        RelatedEntityType = "IncidentReport",
                        RelatedEntityId = resolvedIncident.IncidentId
                    });
                }

                if (notifications.Any())
                {
                    context.Notifications.AddRange(notifications);
                    context.SaveChanges();
                }
            }

            // 7. EquipmentRequests mẫu cho luồng Mô hình A
            if (!context.EquipmentRequests.Any())
            {
                var projectorCat = context.EquipmentCategories.First(c => c.CategoryName == "Máy chiếu");
                var audioCat = context.EquipmentCategories.First(c => c.CategoryName == "Âm thanh");
                var pcCat = context.EquipmentCategories.First(c => c.CategoryName == "Máy tính");

                context.EquipmentRequests.AddRange(
                    new EquipmentRequest
                    {
                        RoomId = roomGa101.RoomId,
                        CategoryId = projectorCat.CategoryId,
                        RequestedBy = lec1.UserId,
                        Quantity = 1,
                        Reason = "Hội trường GA101 hiện chưa có máy chiếu cố định, cần bổ sung 1 máy chiếu để giảng dạy và tổ chức hội thảo.",
                        Status = "Pending",
                        RequestedAt = now.AddHours(-1)
                    },
                    new EquipmentRequest
                    {
                        RoomId = roomAl101.RoomId,
                        CategoryId = audioCat.CategoryId,
                        RequestedBy = lec1.UserId,
                        Quantity = 1,
                        Reason = "Cần bổ sung 1 micro không dây dự phòng cho lớp học đông sinh viên.",
                        Status = "Pending",
                        RequestedAt = now.AddHours(-6)
                    },
                    new EquipmentRequest
                    {
                        RoomId = roomBe301.RoomId,
                        CategoryId = pcCat.CategoryId,
                        RequestedBy = lec2.UserId,
                        ApprovedBy = admin.UserId,
                        Quantity = 1,
                        Reason = "Cần bổ sung thêm máy tính thực hành cho bàn giảng viên.",
                        Status = "Completed",
                        RequestedAt = now.AddDays(-5),
                        DecidedAt = now.AddDays(-4),
                        CompletedAt = now.AddDays(-3),
                        AdminNote = "Đồng ý cấp phát trực tiếp từ kho.",
                        HandoverNote = "Đã cấp phát trực tiếp từ kho và lắp đặt hoàn chỉnh tại phòng BE301."
                    },
                    new EquipmentRequest
                    {
                        RoomId = roomAl202.RoomId,
                        CategoryId = projectorCat.CategoryId,
                        RequestedBy = lec1.UserId,
                        ApprovedBy = admin.UserId,
                        Quantity = 2,
                        Reason = "Đề xuất lắp thêm 2 máy chiếu phụ hai bên phòng.",
                        Status = "Rejected",
                        RequestedAt = now.AddDays(-7),
                        DecidedAt = now.AddDays(-6),
                        AdminNote = "Phòng AL202 đã có máy chiếu chính, hiện kho không đủ số lượng để lắp thêm 2 máy phụ."
                    }
                );
                context.SaveChanges();
            }
        }

        private static void EnsureUser(
            AppDbContext context,
            string userCode,
            string fullName,
            string email,
            string rawPassword,
            string role,
            string phoneNumber,
            bool isActive,
            DateTime createdAt)
        {
            if (context.Users.Any(u => u.UserCode == userCode || u.Email == email))
            {
                return;
            }

            context.Users.Add(new User
            {
                UserCode = userCode,
                FullName = fullName,
                Email = email,
                PasswordHash = PasswordHelper.HashPassword(rawPassword),
                PhoneNumber = phoneNumber,
                Role = role,
                IsActive = isActive,
                CreatedAt = createdAt
            });
        }

        private static void EnsureCategory(AppDbContext context, string name, string description, DateTime createdAt)
        {
            var normalizedName = CodeGeneratorHelper.NormalizeCategoryName(name);
            var existing = context.EquipmentCategories.Local
                    .FirstOrDefault(c => c.CategoryName == name || c.CategoryName == normalizedName)
                ?? context.EquipmentCategories
                    .FirstOrDefault(c => c.CategoryName == name || c.CategoryName == normalizedName);

            if (existing != null)
            {
                if (string.IsNullOrWhiteSpace(existing.CategoryCode))
                {
                    existing.CategoryCode = CodeGeneratorHelper.GenerateUniqueCategoryCode(
                        normalizedName,
                        code => context.EquipmentCategories.Local.Any(c => c.CategoryId != existing.CategoryId && c.CategoryCode == code)
                                || context.EquipmentCategories.Any(c => c.CategoryId != existing.CategoryId && c.CategoryCode == code));
                }
                return;
            }

            var categoryCode = CodeGeneratorHelper.GenerateUniqueCategoryCode(
                normalizedName,
                code => context.EquipmentCategories.Local.Any(c => c.CategoryCode == code)
                        || context.EquipmentCategories.Any(c => c.CategoryCode == code));

            context.EquipmentCategories.Add(new EquipmentCategory
            {
                CategoryCode = categoryCode,
                CategoryName = name,
                Description = description,
                CreatedAt = createdAt
            });
        }

        private static void EnsureRoom(
            AppDbContext context,
            string roomCode,
            string roomName,
            string location,
            int capacity,
            string roomType,
            bool isActive,
            DateTime createdAt)
        {
            var legacyCode = roomCode.Replace("-", string.Empty);
            var existing = context.Rooms.Local.FirstOrDefault(room => room.RoomCode == roomCode || room.RoomCode == legacyCode)
                ?? context.Rooms.FirstOrDefault(room => room.RoomCode == roomCode || room.RoomCode == legacyCode);

            if (existing != null)
            {
                if (existing.RoomCode != roomCode)
                {
                    existing.RoomCode = roomCode;
                    existing.RoomName = roomName;
                }
                if (existing.RoomType == "Nhà vệ sinh (WC)")
                {
                    existing.RoomType = roomType;
                }
                return;
            }

            context.Rooms.Add(new Room
            {
                RoomCode = roomCode,
                RoomName = roomName,
                Location = location,
                Capacity = capacity,
                RoomType = roomType,
                IsActive = isActive,
                CreatedAt = createdAt
            });
        }

        private static void EnsureLecturerRoom(AppDbContext context, int userId, int roomId, DateTime assignedAt)
        {
            if (context.LecturerRooms.Any(lr => lr.UserId == userId && lr.RoomId == roomId))
            {
                return;
            }

            context.LecturerRooms.Add(new LecturerRoom
            {
                UserId = userId,
                RoomId = roomId,
                AssignedAt = assignedAt
            });
        }

        private static void EnsureEquipment(
            AppDbContext context,
            string assetCode,
            string equipmentName,
            int categoryId,
            int? roomId,
            string serialNumber,
            string manufacturer,
            string supplier,
            DateOnly? purchaseDate,
            DateOnly? warrantyExpiry,
            string status,
            int createdBy,
            DateTime createdAt)
        {
            if (context.Equipments.Any(equipment => equipment.AssetCode == assetCode))
            {
                return;
            }

            context.Equipments.Add(new Equipment
            {
                AssetCode = assetCode,
                EquipmentName = equipmentName,
                CategoryId = categoryId,
                CurrentRoomId = roomId,
                SerialNumber = serialNumber,
                Manufacturer = manufacturer,
                Supplier = supplier,
                PurchaseDate = purchaseDate,
                WarrantyExpiry = warrantyExpiry,
                Status = status,
                IsActive = true,
                CreatedBy = createdBy,
                CreatedAt = createdAt
            });
        }
    }
}
