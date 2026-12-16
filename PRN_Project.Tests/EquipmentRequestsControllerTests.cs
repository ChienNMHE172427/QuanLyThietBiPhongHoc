using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using PRN_Project.Controllers;
using PRN_Project.Hubs;
using PRN_Project.Models;
using Xunit;

namespace PRN_Project.Tests
{
    public class EquipmentRequestsControllerTests
    {
        private static AppDbContext CreateInMemoryContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options;

            return new AppDbContext(options);
        }

        private static EquipmentRequestsController CreateController(AppDbContext context, int userId, string role, string name = "Test User", IHubContext<CemsHub>? hub = null)
        {
            var controller = new EquipmentRequestsController(context, hub);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, name),
                new Claim(ClaimTypes.Role, role)
            }, "mock"));

            var httpContext = new DefaultHttpContext { User = user };
            controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
            return controller;
        }

        private static void SeedBaseScenario(AppDbContext context)
        {
            var now = DateTime.Now;
            context.Users.AddRange(
                new User { UserId = 1, UserCode = "ADMIN01", FullName = "Admin One", Email = "admin@cems.com", PasswordHash = "x", Role = "Admin", IsActive = true, CreatedAt = now },
                new User { UserId = 2, UserCode = "LEC01", FullName = "Lecturer One", Email = "lec1@cems.com", PasswordHash = "x", Role = "Lecturer", IsActive = true, CreatedAt = now },
                new User { UserId = 3, UserCode = "LEC02", FullName = "Lecturer Two", Email = "lec2@cems.com", PasswordHash = "x", Role = "Lecturer", IsActive = true, CreatedAt = now },
                new User { UserId = 4, UserCode = "LEC_LOCK", FullName = "Locked Lecturer", Email = "lec3@cems.com", PasswordHash = "x", Role = "Lecturer", IsActive = false, CreatedAt = now },
                new User { UserId = 5, UserCode = "TECH01", FullName = "Tech One", Email = "tech1@cems.com", PasswordHash = "x", Role = "Technician", IsActive = true, CreatedAt = now }
            );

            context.Rooms.AddRange(
                new Room { RoomId = 10, RoomCode = "AL101", RoomName = "AL101", Location = "Alpha", RoomType = "Phòng học (P)", Capacity = 35, IsActive = true, CreatedAt = now },
                new Room { RoomId = 20, RoomCode = "BE201", RoomName = "BE201", Location = "Beta", RoomType = "Phòng LAB", Capacity = 35, IsActive = true, CreatedAt = now },
                new Room { RoomId = 30, RoomCode = "DE301", RoomName = "DE301", Location = "Delta", RoomType = "Phòng học (P)", Capacity = 35, IsActive = false, CreatedAt = now }
            );

            context.LecturerRooms.AddRange(
                new LecturerRoom { UserId = 2, RoomId = 10, AssignedAt = now },
                new LecturerRoom { UserId = 3, RoomId = 20, AssignedAt = now },
                new LecturerRoom { UserId = 4, RoomId = 20, AssignedAt = now }
            );

            context.EquipmentCategories.AddRange(
                new EquipmentCategory { CategoryId = 1, CategoryCode = "MC", CategoryName = "Máy Chiếu", CreatedAt = now },
                new EquipmentCategory { CategoryId = 2, CategoryCode = "AT", CategoryName = "Âm Thanh", CreatedAt = now }
            );

            context.SaveChanges();
        }

        [Fact]
        public void Controller_HasAuthorizeAttribute_ForLecturerAndAdminOnly()
        {
            var authorizeAttr = typeof(EquipmentRequestsController).GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(authorizeAttr);
            Assert.Equal("Lecturer,Admin", authorizeAttr!.Roles);
        }

        [Fact]
        public void Controller_DoesNotContain_AssignTechnician_Or_CompleteHandover()
        {
            var methodNames = typeof(EquipmentRequestsController)
                .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Select(m => m.Name)
                .ToList();

            Assert.DoesNotContain("AssignTechnician", methodNames);
            Assert.DoesNotContain("CompleteHandover", methodNames);
            Assert.Contains("Approve", methodNames);
            Assert.Contains("Reject", methodNames);
        }

        [Fact]
        public void Actions_HaveExpectedRoleAuthorizeAttributes()
        {
            var approveAttr = typeof(EquipmentRequestsController).GetMethod("Approve")!.GetCustomAttribute<AuthorizeAttribute>();
            var rejectAttr = typeof(EquipmentRequestsController).GetMethod("Reject")!.GetCustomAttribute<AuthorizeAttribute>();
            var createGetAttr = typeof(EquipmentRequestsController).GetMethods().First(m => m.Name == "Create" && m.GetCustomAttribute<HttpGetAttribute>() != null).GetCustomAttribute<AuthorizeAttribute>();

            Assert.NotNull(approveAttr);
            Assert.Equal("Admin", approveAttr!.Roles);
            Assert.NotNull(rejectAttr);
            Assert.Equal("Admin", rejectAttr!.Roles);
            Assert.NotNull(createGetAttr);
            Assert.Equal("Lecturer", createGetAttr!.Roles);
        }

        [Fact]
        public async Task Index_AsAdmin_ExcludesEquipmentsWithPendingOrInProgressIncident_AndComputesCounts()
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            var now = DateTime.Now;

            context.Equipments.AddRange(
                new Equipment { EquipmentId = 101, AssetCode = "PRJ-STO-1", EquipmentName = "Máy chiếu kho 1", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now },
                new Equipment { EquipmentId = 102, AssetCode = "PRJ-STO-INC-P", EquipmentName = "Máy chiếu kho lỗi Pending", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now },
                new Equipment { EquipmentId = 103, AssetCode = "PRJ-BE-1", EquipmentName = "Máy chiếu phòng BE201", CategoryId = 1, CurrentRoomId = 20, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now },
                new Equipment { EquipmentId = 104, AssetCode = "PRJ-BE-INC-IP", EquipmentName = "Máy chiếu phòng BE201 lỗi InProgress", CategoryId = 1, CurrentRoomId = 20, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now },
                new Equipment { EquipmentId = 105, AssetCode = "PRJ-STO-RES", EquipmentName = "Máy chiếu kho đã Resolved", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now }
            );

            context.IncidentReports.AddRange(
                new IncidentReport { IncidentId = 1, EquipmentId = 102, RoomId = 10, ReportedBy = 2, Description = "Pending", Status = "Pending", ReportedAt = now },
                new IncidentReport { IncidentId = 2, EquipmentId = 104, RoomId = 20, ReportedBy = 3, Description = "InProgress", Status = "InProgress", ReportedAt = now },
                new IncidentReport { IncidentId = 3, EquipmentId = 105, RoomId = 10, ReportedBy = 2, Description = "Resolved", Status = "Resolved", ReportedAt = now }
            );

            context.EquipmentRequests.Add(new EquipmentRequest
            {
                RequestId = 1,
                RoomId = 10,
                CategoryId = 1,
                RequestedBy = 2,
                Quantity = 2,
                Reason = "Cần thêm máy chiếu",
                Status = "Pending",
                RequestedAt = now
            });
            await context.SaveChangesAsync();

            var controller = CreateController(context, 1, "Admin");
            var result = await controller.Index(null, null, null, null);

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<EquipmentRequestListViewModel>(view.Model);

            Assert.DoesNotContain("InProgress", model.Statuses.Select(s => s.Value));
            Assert.Equal(new[] { 101, 105, 103 }, model.AvailableEquipments.Select(e => e.EquipmentId).ToArray());

            var reqItem = Assert.Single(model.Requests);
            Assert.Equal(2, reqItem.AvailableStockCount);
            Assert.Equal(1, reqItem.AvailableTransferCount);
        }

        [Fact]
        public async Task Index_AsLecturer_ReturnsOnlyOwnRequests_AndNoAvailableEquipments()
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            var now = DateTime.Now;

            context.Equipments.Add(new Equipment { EquipmentId = 101, AssetCode = "PRJ-STO-1", EquipmentName = "Máy chiếu kho", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now });
            context.EquipmentRequests.AddRange(
                new EquipmentRequest { RequestId = 1, RoomId = 10, CategoryId = 1, RequestedBy = 2, Quantity = 1, Reason = "Req LEC01", Status = "Pending", RequestedAt = now },
                new EquipmentRequest { RequestId = 2, RoomId = 20, CategoryId = 1, RequestedBy = 3, Quantity = 1, Reason = "Req LEC02", Status = "Pending", RequestedAt = now }
            );
            await context.SaveChangesAsync();

            var controller = CreateController(context, 2, "Lecturer");
            var result = await controller.Index(null, null, null, null);

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<EquipmentRequestListViewModel>(view.Model);

            var req = Assert.Single(model.Requests);
            Assert.Equal(1, req.RequestId);
            Assert.Empty(model.AvailableEquipments);
        }

        [Fact]
        public async Task Approve_FromStorage_ValidPartialQuantity_CompletesRequest_CreatesHistoryAndNotification()
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            var now = DateTime.Now;

            context.Equipments.AddRange(
                new Equipment { EquipmentId = 101, AssetCode = "PRJ-STO-01", EquipmentName = "Epson 1", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now },
                new Equipment { EquipmentId = 102, AssetCode = "PRJ-STO-02", EquipmentName = "Epson 2", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now }
            );
            context.EquipmentRequests.Add(new EquipmentRequest
            {
                RequestId = 1,
                RoomId = 10,
                CategoryId = 1,
                RequestedBy = 2,
                Quantity = 2,
                Reason = "Cần 2 máy chiếu",
                Status = "Pending",
                RequestedAt = now
            });
            await context.SaveChangesAsync();

            var controller = CreateController(context, 1, "Admin");
            var result = await controller.Approve(1, new List<int> { 101 }, "  Cấp phát trước 1 máy từ kho  ");

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.NotNull(controller.TempData["SuccessMessage"]);

            var req = await context.EquipmentRequests.FindAsync(1);
            Assert.Equal("Completed", req!.Status);
            Assert.Equal(1, req.ApprovedBy);
            Assert.Null(req.AssignedTo);
            Assert.NotNull(req.DecidedAt);
            Assert.NotNull(req.CompletedAt);
            Assert.Equal("Cấp phát trước 1 máy từ kho", req.AdminNote);
            Assert.Contains("PRJ-STO-01", req.HandoverNote);

            var eq1 = await context.Equipments.FindAsync(101);
            var eq2 = await context.Equipments.FindAsync(102);
            Assert.Equal(10, eq1!.CurrentRoomId);
            Assert.Equal(1, eq1.UpdatedBy);
            Assert.Null(eq2!.CurrentRoomId);

            var history = Assert.Single(context.TransferHistories.ToList());
            Assert.Equal(101, history.EquipmentId);
            Assert.Null(history.FromRoomId);
            Assert.Equal(10, history.ToRoomId);
            Assert.Equal(1, history.TransferredBy);

            var notif = Assert.Single(context.Notifications.ToList());
            Assert.Equal(2, notif.RecipientId);
            Assert.Equal("EquipmentRequestCompleted", notif.Type);
            Assert.Equal("EquipmentRequest", notif.RelatedEntityType);
            Assert.Equal(1, notif.RelatedEntityId);
        }

        [Fact]
        public async Task Approve_TransferFromOtherRoom_NotifiesSourceLecturer_AndAutoRejectsPendingTransferRequest()
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            var now = DateTime.Now;

            context.Equipments.Add(new Equipment
            {
                EquipmentId = 201,
                AssetCode = "PRJ-BE-01",
                EquipmentName = "Sony BE201",
                CategoryId = 1,
                CurrentRoomId = 20, // BE201 (phụ trách bởi LEC02 id=3 active, LEC_LOCK id=4 inactive)
                Status = "InUse",
                IsActive = true,
                CreatedBy = 1,
                CreatedAt = now
            });

            context.TransferRequests.AddRange(
                new TransferRequest
                {
                    RequestId = 50,
                    EquipmentId = 201,
                    FromRoomId = 20,
                    ToRoomId = 10,
                    ProposedBy = 5, // TECH01
                    Reason = "Đề xuất cũ",
                    Status = "Pending",
                    ProposedAt = now.AddHours(-2)
                },
                new TransferRequest
                {
                    RequestId = 51,
                    EquipmentId = 201,
                    FromRoomId = 10,
                    ToRoomId = 20,
                    ProposedBy = 5,
                    ApprovedBy = 1,
                    Reason = "Lịch sử cũ",
                    Status = "Approved",
                    ProposedAt = now.AddDays(-5),
                    DecidedAt = now.AddDays(-4)
                }
            );

            context.EquipmentRequests.Add(new EquipmentRequest
            {
                RequestId = 2,
                RoomId = 10, // AL101
                CategoryId = 1,
                RequestedBy = 2, // LEC01
                Quantity = 1,
                Reason = "Cần gấp máy chiếu cho AL101",
                Status = "Pending",
                RequestedAt = now
            });
            await context.SaveChangesAsync();

            var controller = CreateController(context, 1, "Admin");
            var result = await controller.Approve(2, new List<int> { 201 }, null);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.NotNull(controller.TempData["SuccessMessage"]);

            var eq = await context.Equipments.FindAsync(201);
            Assert.Equal(10, eq!.CurrentRoomId);

            var history = Assert.Single(context.TransferHistories.ToList());
            Assert.Equal(20, history.FromRoomId);
            Assert.Equal(10, history.ToRoomId);

            var pendingTr = await context.TransferRequests.FindAsync(50);
            Assert.Equal("Rejected", pendingTr!.Status);
            Assert.Equal(1, pendingTr.ApprovedBy);
            Assert.NotNull(pendingTr.DecidedAt);

            var approvedTr = await context.TransferRequests.FindAsync(51);
            Assert.Equal("Approved", approvedTr!.Status);

            var notifs = context.Notifications.ToList();
            Assert.Equal(3, notifs.Count);

            // 1. Requester (LEC01)
            Assert.Contains(notifs, n => n.RecipientId == 2 && n.Type == "EquipmentRequestCompleted" && n.RelatedEntityType == "EquipmentRequest" && n.RelatedEntityId == 2);
            // 2. Active source room lecturer (LEC02), not locked lecturer (id=4)
            Assert.Contains(notifs, n => n.RecipientId == 3 && n.Type == "TransferApproved" && n.RelatedEntityType == "LecturerRoom" && n.RelatedEntityId == 20);
            Assert.DoesNotContain(notifs, n => n.RecipientId == 4);
            // 3. Proposer of auto-rejected TransferRequest (TECH01)
            Assert.Contains(notifs, n => n.RecipientId == 5 && n.Type == "TransferRejected" && n.RelatedEntityType == "TransferRequest" && n.RelatedEntityId == 50);
        }

        [Fact]
        public async Task Approve_EmptyEquipmentIds_ReturnsError_AndKeepsPending()
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            context.EquipmentRequests.Add(new EquipmentRequest { RequestId = 1, RoomId = 10, CategoryId = 1, RequestedBy = 2, Quantity = 1, Reason = "Test", Status = "Pending", RequestedAt = DateTime.Now });
            await context.SaveChangesAsync();

            var controller = CreateController(context, 1, "Admin");
            var result = await controller.Approve(1, new List<int>(), null);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.NotNull(controller.TempData["ErrorMessage"]);
            Assert.Equal("Pending", (await context.EquipmentRequests.FindAsync(1))!.Status);
        }

        [Fact]
        public async Task Approve_ExceedsQuantity_ReturnsError_AndKeepsPending()
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            var now = DateTime.Now;
            context.Equipments.AddRange(
                new Equipment { EquipmentId = 101, AssetCode = "PRJ-1", EquipmentName = "P1", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now },
                new Equipment { EquipmentId = 102, AssetCode = "PRJ-2", EquipmentName = "P2", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now }
            );
            context.EquipmentRequests.Add(new EquipmentRequest { RequestId = 1, RoomId = 10, CategoryId = 1, RequestedBy = 2, Quantity = 1, Reason = "Test", Status = "Pending", RequestedAt = now });
            await context.SaveChangesAsync();

            var controller = CreateController(context, 1, "Admin");
            var result = await controller.Approve(1, new List<int> { 101, 102 }, null);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.NotNull(controller.TempData["ErrorMessage"]);
            Assert.Equal("Pending", (await context.EquipmentRequests.FindAsync(1))!.Status);
            Assert.Null((await context.Equipments.FindAsync(101))!.CurrentRoomId);
            Assert.Null((await context.Equipments.FindAsync(102))!.CurrentRoomId);
        }

        [Fact]
        public async Task Approve_InactiveTargetRoom_ReturnsError_AndKeepsPending()
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            var now = DateTime.Now;
            context.Equipments.Add(new Equipment { EquipmentId = 101, AssetCode = "PRJ-1", EquipmentName = "P1", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now });
            context.EquipmentRequests.Add(new EquipmentRequest { RequestId = 1, RoomId = 30, CategoryId = 1, RequestedBy = 2, Quantity = 1, Reason = "Test", Status = "Pending", RequestedAt = now });
            await context.SaveChangesAsync();

            var controller = CreateController(context, 1, "Admin");
            var result = await controller.Approve(1, new List<int> { 101 }, null);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Phòng học này đang tạm ngưng hoạt động, không thể cấp phát thiết bị.", controller.TempData["ErrorMessage"]);
            Assert.Equal("Pending", (await context.EquipmentRequests.FindAsync(1))!.Status);
            Assert.Null((await context.Equipments.FindAsync(101))!.CurrentRoomId);
        }

        [Theory]
        [InlineData("WrongCategory")]
        [InlineData("SameRoom")]
        [InlineData("PendingIncident")]
        [InlineData("InProgressIncident")]
        [InlineData("InactiveEquipment")]
        [InlineData("NotInUseStatus")]
        public async Task Approve_InvalidEquipmentCondition_ReturnsError_AndRollsBack(string scenario)
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            var now = DateTime.Now;

            var eq = new Equipment
            {
                EquipmentId = 301,
                AssetCode = "EQ-TEST",
                EquipmentName = "Test Eq",
                CategoryId = scenario == "WrongCategory" ? 2 : 1,
                CurrentRoomId = scenario == "SameRoom" ? 10 : null,
                Status = scenario == "NotInUseStatus" ? "PendingRepair" : "InUse",
                IsActive = scenario != "InactiveEquipment",
                CreatedBy = 1,
                CreatedAt = now
            };
            context.Equipments.Add(eq);

            if (scenario == "PendingIncident" || scenario == "InProgressIncident")
            {
                context.IncidentReports.Add(new IncidentReport
                {
                    IncidentId = 99,
                    EquipmentId = 301,
                    RoomId = 10,
                    ReportedBy = 2,
                    Description = "Fault",
                    Status = scenario == "PendingIncident" ? "Pending" : "InProgress",
                    ReportedAt = now
                });
            }

            context.EquipmentRequests.Add(new EquipmentRequest { RequestId = 1, RoomId = 10, CategoryId = 1, RequestedBy = 2, Quantity = 1, Reason = "Need 1", Status = "Pending", RequestedAt = now });
            await context.SaveChangesAsync();

            var controller = CreateController(context, 1, "Admin");
            var result = await controller.Approve(1, new List<int> { 301 }, null);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.NotNull(controller.TempData["ErrorMessage"]);
            Assert.Equal("Pending", (await context.EquipmentRequests.FindAsync(1))!.Status);
            Assert.Empty(context.TransferHistories.ToList());
            Assert.Empty(context.Notifications.ToList());
        }

        [Fact]
        public async Task Approve_OneValidAndOneInvalidEquipment_RollsBackAll_NoEquipmentMoved_RequestStaysPending()
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            var now = DateTime.Now;

            // Valid equipment from storage
            var validEq = new Equipment { EquipmentId = 401, AssetCode = "PRJ-VALID", EquipmentName = "Valid", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now };
            // Invalid equipment: has Pending incident
            var invalidEq = new Equipment { EquipmentId = 402, AssetCode = "PRJ-INVALID", EquipmentName = "Invalid", CategoryId = 1, CurrentRoomId = 20, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now };
            context.Equipments.AddRange(validEq, invalidEq);

            context.IncidentReports.Add(new IncidentReport
            {
                IncidentId = 10,
                EquipmentId = 402,
                RoomId = 20,
                ReportedBy = 3,
                Description = "Broken lamp",
                Status = "Pending",
                ReportedAt = now
            });

            context.TransferRequests.Add(new TransferRequest
            {
                RequestId = 60,
                EquipmentId = 401,
                FromRoomId = 20,
                ToRoomId = 10,
                ProposedBy = 5,
                Reason = "Pending transfer",
                Status = "Pending",
                ProposedAt = now
            });

            context.EquipmentRequests.Add(new EquipmentRequest
            {
                RequestId = 1,
                RoomId = 10,
                CategoryId = 1,
                RequestedBy = 2,
                Quantity = 2,
                Reason = "Cần 2 máy",
                Status = "Pending",
                RequestedAt = now
            });
            await context.SaveChangesAsync();

            var controller = CreateController(context, 1, "Admin");
            var result = await controller.Approve(1, new List<int> { 401, 402 }, null);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.NotNull(controller.TempData["ErrorMessage"]);

            // Neither equipment moved
            Assert.Null((await context.Equipments.FindAsync(401))!.CurrentRoomId);
            Assert.Equal(20, (await context.Equipments.FindAsync(402))!.CurrentRoomId);
            // Request remains Pending
            Assert.Equal("Pending", (await context.EquipmentRequests.FindAsync(1))!.Status);
            // Pending transfer untouched
            Assert.Equal("Pending", (await context.TransferRequests.FindAsync(60))!.Status);
            // No histories or notifications written
            Assert.Empty(context.TransferHistories.ToList());
            Assert.Empty(context.Notifications.ToList());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Reject_MissingAdminNote_ReturnsError_AndKeepsPending(string? note)
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            context.EquipmentRequests.Add(new EquipmentRequest { RequestId = 1, RoomId = 10, CategoryId = 1, RequestedBy = 2, Quantity = 1, Reason = "Test", Status = "Pending", RequestedAt = DateTime.Now });
            await context.SaveChangesAsync();

            var controller = CreateController(context, 1, "Admin");
            var result = await controller.Reject(1, note);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Vui lòng nhập lý do từ chối yêu cầu.", controller.TempData["ErrorMessage"]);
            Assert.Equal("Pending", (await context.EquipmentRequests.FindAsync(1))!.Status);
            Assert.Empty(context.Notifications.ToList());
        }

        [Fact]
        public async Task Reject_ValidAdminNote_UpdatesStatusAndSendsNotification()
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            context.EquipmentRequests.Add(new EquipmentRequest { RequestId = 1, RoomId = 10, CategoryId = 1, RequestedBy = 2, Quantity = 1, Reason = "Test", Status = "Pending", RequestedAt = DateTime.Now });
            await context.SaveChangesAsync();

            var controller = CreateController(context, 1, "Admin");
            var result = await controller.Reject(1, "  Kho tạm hết máy chiếu  ");

            Assert.IsType<RedirectToActionResult>(result);
            Assert.NotNull(controller.TempData["SuccessMessage"]);

            var req = await context.EquipmentRequests.FindAsync(1);
            Assert.Equal("Rejected", req!.Status);
            Assert.Equal(1, req.ApprovedBy);
            Assert.NotNull(req.DecidedAt);
            Assert.Equal("Kho tạm hết máy chiếu", req.AdminNote);

            var notif = Assert.Single(context.Notifications.ToList());
            Assert.Equal(2, notif.RecipientId);
            Assert.Equal("EquipmentRequestRejected", notif.Type);
            Assert.Equal("EquipmentRequest", notif.RelatedEntityType);
            Assert.Equal(1, notif.RelatedEntityId);
        }

        [Fact]
        public async Task Index_ServerSideSortAndPagination_PageSize10()
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            var now = DateTime.Now;

            for (int i = 1; i <= 12; i++)
            {
                context.EquipmentRequests.Add(new EquipmentRequest
                {
                    RequestId = i,
                    RoomId = i % 2 == 0 ? 20 : 10,
                    CategoryId = 1,
                    RequestedBy = 2,
                    Quantity = i,
                    Reason = $"Yêu cầu {i}",
                    Status = "Pending",
                    RequestedAt = now.AddMinutes(-i)
                });
            }
            await context.SaveChangesAsync();

            var controller = CreateController(context, 1, "Admin");

            var p1 = await controller.Index(null, null, null, null, sortBy: "quantity", sortDir: "desc", page: 1);
            var v1 = Assert.IsType<ViewResult>(p1);
            var m1 = Assert.IsType<EquipmentRequestListViewModel>(v1.Model);
            Assert.Equal(12, m1.TotalItems);
            Assert.Equal(2, m1.TotalPages);
            Assert.Equal(10, m1.Requests.Count);
            Assert.Equal(12, m1.Requests.First().Quantity);

            var p2 = await controller.Index(null, null, null, null, sortBy: "quantity", sortDir: "desc", page: 2);
            var v2 = Assert.IsType<ViewResult>(p2);
            var m2 = Assert.IsType<EquipmentRequestListViewModel>(v2.Model);
            Assert.Equal(2, m2.Requests.Count);
            Assert.Equal(1, m2.Requests.Last().Quantity);
        }

        [Fact]
        public async Task Approve_And_Reject_EmitSignalRDataChanged()
        {
            using var context = CreateInMemoryContext();
            SeedBaseScenario(context);
            var now = DateTime.Now;
            context.Equipments.Add(new Equipment { EquipmentId = 101, AssetCode = "MC-001", EquipmentName = "Epson", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now });
            context.EquipmentRequests.AddRange(
                new EquipmentRequest { RequestId = 1, RoomId = 10, CategoryId = 1, RequestedBy = 2, Quantity = 1, Reason = "Req 1", Status = "Pending", RequestedAt = now },
                new EquipmentRequest { RequestId = 2, RoomId = 10, CategoryId = 1, RequestedBy = 2, Quantity = 1, Reason = "Req 2", Status = "Pending", RequestedAt = now }
            );
            await context.SaveChangesAsync();

            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = CreateController(context, 1, "Admin", "Admin", hubMock.Object);

            await controller.Approve(1, new List<int> { 101 }, "OK");
            await controller.Reject(2, "Hết hàng");

            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Exactly(2));
        }

        [Fact]
        public async Task Approve_DbUpdateConcurrencyException_RollsBackAndSetsErrorMessage()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options;

            using var context = new ThrowingAppDbContext(options);
            SeedBaseScenario(context);
            var now = DateTime.Now;
            context.Equipments.Add(new Equipment { EquipmentId = 101, AssetCode = "MC-001", EquipmentName = "Epson", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now });
            context.EquipmentRequests.Add(new EquipmentRequest { RequestId = 1, RoomId = 10, CategoryId = 1, RequestedBy = 2, Quantity = 1, Reason = "Req 1", Status = "Pending", RequestedAt = now });
            await context.SaveChangesAsync();

            context.ExceptionFactory = () => new DbUpdateConcurrencyException("RowVersion mismatch");
            var controller = CreateController(context, 1, "Admin");

            var result = await controller.Approve(1, new List<int> { 101 }, "OK");

            Assert.IsType<RedirectToActionResult>(result);
            Assert.NotNull(controller.TempData["ErrorMessage"]);
            Assert.Contains("thay đổi bởi thao tác khác", controller.TempData["ErrorMessage"]!.ToString());
        }
    }
}
