using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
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
    public class RoomControllerTests
    {
        private AppDbContext GetInMemoryDbContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options;

            var context = new AppDbContext(options);

            // Seed data theo spec mới
            context.Rooms.AddRange(
                new Room { RoomId = 1, RoomCode = "AL-101", RoomName = "AL-101", RoomType = "Phòng học (P)", Location = "Alpha", Capacity = 35, IsActive = true, CreatedAt = DateTime.Now },
                new Room { RoomId = 2, RoomCode = "BE-001", RoomName = "BE-001", RoomType = "Phòng LAB", Location = "Beta", Capacity = 30, IsActive = true, CreatedAt = DateTime.Now },
                new Room { RoomId = 3, RoomCode = "DE-001", RoomName = "DE-001", RoomType = "Phòng học (P)", Location = "Delta", Capacity = 20, IsActive = false, CreatedAt = DateTime.Now }
            );
            context.SaveChanges();

            return context;
        }

        private RoomController CreateController(AppDbContext context, string role = "Admin", IHubContext<CemsHub>? hub = null)
        {
            var controller = new RoomController(context, hub);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new Claim[]
            {
                new Claim(ClaimTypes.NameIdentifier, "1"),
                new Claim(ClaimTypes.Name, "TestUser"),
                new Claim(ClaimTypes.Role, role)
            }, "mock"));

            var httpContext = new DefaultHttpContext { User = user };
            controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
            return controller;
        }

        [Fact]
        public async Task Index_ReturnsViewResult_WithListOfRooms()
        {
            var context = GetInMemoryDbContext();
            var controller = CreateController(context);

            var result = await controller.Index();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<RoomListViewModel>(viewResult.ViewData.Model);
            Assert.Equal(3, model.Rooms.Count);
        }

        [Fact]
        public async Task Index_ServerSideSortAndPagination_PageSize10()
        {
            var context = GetInMemoryDbContext();
            for (int i = 2; i <= 11; i++)
            {
                context.Rooms.Add(new Room
                {
                    RoomId = 100 + i,
                    RoomCode = $"GA-{i:D3}",
                    RoomName = $"GA-{i:D3}",
                    RoomType = "Phòng hội trường",
                    Location = "Gamma",
                    Capacity = 50 + i,
                    IsActive = true,
                    CreatedAt = DateTime.Now
                });
            }
            await context.SaveChangesAsync();

            var controller = CreateController(context);

            // 13 rooms total -> pageSize 10 -> 2 pages
            var page1Result = await controller.Index(sortBy: "capacity", sortDir: "desc", page: 1);
            var page1View = Assert.IsType<ViewResult>(page1Result);
            var page1Model = Assert.IsType<RoomListViewModel>(page1View.Model);
            Assert.Equal(13, page1Model.TotalItems);
            Assert.Equal(2, page1Model.TotalPages);
            Assert.Equal(10, page1Model.Rooms.Count);
            Assert.Equal(61, page1Model.Rooms.First().Capacity);

            var page2Result = await controller.Index(sortBy: "capacity", sortDir: "desc", page: 2);
            var page2View = Assert.IsType<ViewResult>(page2Result);
            var page2Model = Assert.IsType<RoomListViewModel>(page2View.Model);
            Assert.Equal(3, page2Model.Rooms.Count);
            Assert.Equal(20, page2Model.Rooms.Last().Capacity);
        }

        [Fact]
        public async Task Create_Post_ValidModel_BuildsDashedRoomCode_IgnoresTamperedCode_AndEmitsSignalR()
        {
            var context = GetInMemoryDbContext();
            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = CreateController(context, "Admin", hubMock.Object);
            var model = new CreateRoomViewModel
            {
                RoomCode = "HACK-999",
                RoomNumber = 1,
                RoomType = "Phòng học (P)",
                Location = "Alpha",
                Capacity = 35
            };

            var result = await controller.Create(model);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectResult.ActionName);

            var roomInDb = context.Rooms.FirstOrDefault(r => r.RoomCode == "AL-001");
            Assert.NotNull(roomInDb);
            Assert.Equal("AL-001", roomInDb!.RoomName);
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }

        [Fact]
        public async Task Create_Post_InvalidLocation_ReturnsViewWithModelError()
        {
            var context = GetInMemoryDbContext();
            var controller = CreateController(context);
            var model = new CreateRoomViewModel
            {
                RoomNumber = 101,
                RoomType = "Phòng học (P)",
                Location = "InvalidBuilding"
            };

            var result = await controller.Create(model);

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey("Location"));
        }

        [Fact]
        public async Task Create_Post_ToiletRoomType_IsRejected()
        {
            var context = GetInMemoryDbContext();
            var controller = CreateController(context);
            var model = new CreateRoomViewModel
            {
                RoomNumber = 105,
                RoomType = "Nhà vệ sinh (WC)",
                Location = "Alpha",
                Capacity = 10
            };

            var result = await controller.Create(model);

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey(nameof(model.RoomType)));
        }

        [Fact]
        public async Task Create_Post_InvalidCapacityForStudyRoom_ReturnsViewWithModelError()
        {
            var context = GetInMemoryDbContext();
            var controller = CreateController(context);
            var model = new CreateRoomViewModel
            {
                RoomNumber = 202,
                RoomType = "Phòng học (P)",
                Location = "Alpha",
                Capacity = 36
            };

            var validationContext = new System.ComponentModel.DataAnnotations.ValidationContext(model);
            var validationResults = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
            System.ComponentModel.DataAnnotations.Validator.TryValidateObject(model, validationContext, validationResults, true);
            foreach (var validationResult in validationResults)
            {
                controller.ModelState.AddModelError(validationResult.MemberNames.First(), validationResult.ErrorMessage!);
            }

            var result = await controller.Create(model);

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey("Capacity"));
        }

        [Fact]
        public async Task Create_Post_InvalidCapacityForAuditorium_ReturnsViewWithModelError()
        {
            var context = GetInMemoryDbContext();
            var controller = CreateController(context);
            var model = new CreateRoomViewModel
            {
                RoomNumber = 203,
                RoomType = "Phòng hội trường",
                Location = "Alpha",
                Capacity = 101
            };

            var validationContext = new System.ComponentModel.DataAnnotations.ValidationContext(model);
            var validationResults = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
            System.ComponentModel.DataAnnotations.Validator.TryValidateObject(model, validationContext, validationResults, true);
            foreach (var validationResult in validationResults)
            {
                controller.ModelState.AddModelError(validationResult.MemberNames.First(), validationResult.ErrorMessage!);
            }

            var result = await controller.Create(model);

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey("Capacity"));
        }

        [Fact]
        public async Task Create_Post_DuplicateRoomCode_ReturnsViewWithModelError()
        {
            var context = GetInMemoryDbContext();
            var controller = CreateController(context);
            var model = new CreateRoomViewModel
            {
                RoomNumber = 101,
                RoomType = "Phòng học (P)",
                Location = "Alpha"
            };

            var result = await controller.Create(model);

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey("RoomNumber"));
        }

        [Fact]
        public async Task Edit_Get_ValidId_ReturnsViewWithExtractedRoomNumber()
        {
            var context = GetInMemoryDbContext();
            var controller = CreateController(context);

            var result = await controller.Edit(1);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<EditRoomViewModel>(viewResult.ViewData.Model);
            Assert.Equal("AL-101", model.RoomCode);
            Assert.Equal(101, model.RoomNumber);
        }

        [Fact]
        public async Task Edit_Post_ValidModel_UpdatesToNewBuildingCode_AndEmitsSignalR()
        {
            var context = GetInMemoryDbContext();
            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = CreateController(context, "Admin", hubMock.Object);
            var model = new EditRoomViewModel
            {
                RoomId = 1,
                RoomNumber = 5,
                RoomType = "Phòng LAB",
                Location = "Beta",
                Capacity = 35
            };

            var result = await controller.Edit(model);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectResult.ActionName);

            var roomInDb = context.Rooms.Find(1);
            Assert.Equal("BE-005", roomInDb!.RoomCode);
            Assert.Equal("BE-005", roomInDb.RoomName);
            Assert.Equal("Beta", roomInDb.Location);
            Assert.Equal(35, roomInDb.Capacity);
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }

        [Fact]
        public async Task Edit_Post_ToiletRoomType_IsRejected()
        {
            var context = GetInMemoryDbContext();
            var controller = CreateController(context);
            var model = new EditRoomViewModel
            {
                RoomId = 1,
                RoomNumber = 101,
                RoomType = "Nhà vệ sinh (WC)",
                Location = "Alpha",
                Capacity = 20
            };

            var result = await controller.Edit(model);

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey(nameof(model.RoomType)));
        }

        [Fact]
        public async Task ToggleStatus_LockRoom_PushesEquipmentsToStorage_NotifiesIncidents_AutoRejectsPendingRequests_AndEmitsSignalR()
        {
            var context = GetInMemoryDbContext();
            var now = DateTime.Now;

            context.Users.AddRange(
                new User { UserId = 1, UserCode = "ADM01", FullName = "Admin", Email = "a@cems.com", PasswordHash = "x", Role = "Admin", IsActive = true, CreatedAt = now },
                new User { UserId = 2, UserCode = "TECH01", FullName = "Tech", Email = "t@cems.com", PasswordHash = "x", Role = "Technician", IsActive = true, CreatedAt = now },
                new User { UserId = 3, UserCode = "LEC01", FullName = "Lec", Email = "l@cems.com", PasswordHash = "x", Role = "Lecturer", IsActive = true, CreatedAt = now }
            );
            context.EquipmentCategories.Add(new EquipmentCategory { CategoryId = 1, CategoryCode = "MC", CategoryName = "Máy Chiếu", CreatedAt = now });
            context.Equipments.AddRange(
                new Equipment { EquipmentId = 1, AssetCode = "MC-001", EquipmentName = "Máy chiếu 1", CategoryId = 1, CurrentRoomId = 1, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now },
                new Equipment { EquipmentId = 2, AssetCode = "MC-002", EquipmentName = "Máy chiếu 2", CategoryId = 1, CurrentRoomId = 1, Status = "PendingRepair", IsActive = true, CreatedBy = 1, CreatedAt = now }
            );
            context.IncidentReports.Add(new IncidentReport
            {
                IncidentId = 10,
                EquipmentId = 2,
                RoomId = 1,
                ReportedBy = 3,
                AssignedTo = 2,
                Description = "Hỏng bóng đèn",
                Status = "InProgress",
                ReportedAt = now.AddHours(-2)
            });
            context.EquipmentRequests.Add(new EquipmentRequest
            {
                RequestId = 20,
                RoomId = 1,
                CategoryId = 1,
                RequestedBy = 3,
                Quantity = 1,
                Reason = "Cần thêm máy chiếu",
                Status = "Pending",
                RequestedAt = now.AddHours(-1)
            });
            context.TransferRequests.Add(new TransferRequest
            {
                RequestId = 30,
                EquipmentId = 1,
                FromRoomId = 1,
                ToRoomId = 2,
                ProposedBy = 2,
                Reason = "Đề xuất luân chuyển",
                Status = "Pending",
                ProposedAt = now.AddHours(-1)
            });
            await context.SaveChangesAsync();

            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = CreateController(context, "Admin", hubMock.Object);

            var result = await controller.ToggleStatus(1);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectResult.ActionName);
            Assert.NotNull(controller.TempData["SuccessMessage"]);

            // 1. Phòng bị khóa + log
            var roomInDb = await context.Rooms.FindAsync(1);
            Assert.False(roomInDb!.IsActive);
            Assert.Single(context.RoomStatusLogs.Where(l => l.RoomId == 1 && l.NewStatus == false));

            // 2. Toàn bộ thiết bị đẩy về kho + ghi TransferHistory
            Assert.Null((await context.Equipments.FindAsync(1))!.CurrentRoomId);
            Assert.Null((await context.Equipments.FindAsync(2))!.CurrentRoomId);
            var histories = context.TransferHistories.ToList();
            Assert.Equal(2, histories.Count);
            Assert.All(histories, h =>
            {
                Assert.Equal(1, h.FromRoomId);
                Assert.Null(h.ToRoomId);
            });

            // 3. IncidentReport vẫn giữ nguyên InProgress + gửi notification cho Tech & Admin
            var incident = await context.IncidentReports.FindAsync(10);
            Assert.Equal("InProgress", incident!.Status);
            var notifs = context.Notifications.ToList();
            Assert.Contains(notifs, n => n.RecipientId == 2 && n.Type == "IncidentAssigned" && n.RelatedEntityId == 10);
            Assert.Contains(notifs, n => n.RecipientId == 1 && n.Type == "IncidentReported" && n.RelatedEntityId == 10);

            // 4. Auto-Reject EquipmentRequest & TransferRequest Pending + gửi Notification
            var equipReq = await context.EquipmentRequests.FindAsync(20);
            Assert.Equal("Rejected", equipReq!.Status);
            Assert.Contains(notifs, n => n.RecipientId == 3 && n.Type == "EquipmentRequestRejected" && n.RelatedEntityId == 20);

            var transferReq = await context.TransferRequests.FindAsync(30);
            Assert.Equal("Rejected", transferReq!.Status);
            Assert.Contains(notifs, n => n.RecipientId == 2 && n.Type == "TransferRejected" && n.RelatedEntityId == 30);

            // 5. SignalR DataChanged
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }

        [Fact]
        public async Task ToggleStatus_UnlockInactiveRoom_ActivatesRoomAndEmitsSignalR()
        {
            var context = GetInMemoryDbContext();
            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = CreateController(context, "Admin", hubMock.Object);

            // Phòng 3 đang IsActive = false
            var result = await controller.ToggleStatus(3);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectResult.ActionName);

            var roomInDb = await context.Rooms.FindAsync(3);
            Assert.True(roomInDb!.IsActive);
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }

        [Fact]
        public async Task ActivityHistory_SupportsSortAndPagination_PageSize10()
        {
            var context = GetInMemoryDbContext();
            var now = DateTime.Now;
            context.Users.Add(new User { UserId = 1, UserCode = "ADM01", FullName = "Admin One", Email = "a@cems.com", PasswordHash = "x", Role = "Admin", IsActive = true, CreatedAt = now });
            for (int i = 1; i <= 12; i++)
            {
                context.RoomStatusLogs.Add(new RoomStatusLog
                {
                    LogId = i,
                    RoomId = i % 2 == 0 ? 2 : 1,
                    ChangedBy = 1,
                    OldStatus = false,
                    NewStatus = i % 2 == 0,
                    ChangeReason = "Mở khóa phòng học",
                    ChangedAt = now.AddMinutes(-i)
                });
            }
            await context.SaveChangesAsync();

            var controller = CreateController(context);
            var p1 = await controller.ActivityHistory(sortBy: "roomcode", sortDir: "asc", page: 1);
            var v1 = Assert.IsType<ViewResult>(p1);
            var m1 = Assert.IsType<RoomHistoryViewModel>(v1.Model);

            Assert.Equal(12, m1.TotalItems);
            Assert.Equal(2, m1.TotalPages);
            Assert.Equal(10, m1.Logs.Count);
            Assert.Equal("AL-101", m1.Logs.First().Room.RoomCode);

            var p2 = await controller.ActivityHistory(sortBy: "roomcode", sortDir: "asc", page: 2);
            var v2 = Assert.IsType<ViewResult>(p2);
            var m2 = Assert.IsType<RoomHistoryViewModel>(v2.Model);
            Assert.Equal(2, m2.Logs.Count);
            Assert.Equal("BE-001", m2.Logs.Last().Room.RoomCode);
        }

        [Fact]
        public async Task Equipments_ExcludesStorageEquipmentsWithPendingOrInProgressIncidents()
        {
            var context = GetInMemoryDbContext();
            var now = DateTime.Now;
            context.EquipmentCategories.Add(new EquipmentCategory { CategoryId = 1, CategoryCode = "MC", CategoryName = "Máy Chiếu", CreatedAt = now });
            context.Equipments.AddRange(
                new Equipment { EquipmentId = 10, AssetCode = "MC-010", EquipmentName = "OK", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now },
                new Equipment { EquipmentId = 11, AssetCode = "MC-011", EquipmentName = "PendingInc", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now },
                new Equipment { EquipmentId = 12, AssetCode = "MC-012", EquipmentName = "InProgInc", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now },
                new Equipment { EquipmentId = 13, AssetCode = "MC-013", EquipmentName = "ResolvedInc", CategoryId = 1, CurrentRoomId = null, Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now }
            );
            context.IncidentReports.AddRange(
                new IncidentReport { IncidentId = 1, EquipmentId = 11, RoomId = 1, ReportedBy = 1, Description = "Pending", Status = "Pending", ReportedAt = now },
                new IncidentReport { IncidentId = 2, EquipmentId = 12, RoomId = 1, ReportedBy = 1, Description = "InProgress", Status = "InProgress", ReportedAt = now },
                new IncidentReport { IncidentId = 3, EquipmentId = 13, RoomId = 1, ReportedBy = 1, Description = "Resolved", Status = "Resolved", ReportedAt = now }
            );
            context.SaveChanges();

            var controller = CreateController(context);
            var result = await controller.Equipments(1);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<RoomEquipmentsViewModel>(viewResult.Model);
            var availableIds = model.AvailableStorageEquipments.Select(e => e.EquipmentId).OrderBy(id => id).ToArray();
            Assert.Equal(new[] { 10, 13 }, availableIds);
        }

        [Theory]
        [InlineData("Pending")]
        [InlineData("InProgress")]
        public async Task AssignEquipmentsFromStorage_BlocksEquipmentWithPendingOrInProgressIncident(string incidentStatus)
        {
            var context = GetInMemoryDbContext();
            var now = DateTime.Now;
            context.EquipmentCategories.Add(new EquipmentCategory { CategoryId = 1, CategoryCode = "MC", CategoryName = "Máy Chiếu", CreatedAt = now });
            context.Equipments.Add(new Equipment
            {
                EquipmentId = 20,
                AssetCode = "MC-020",
                EquipmentName = "Faulty",
                CategoryId = 1,
                CurrentRoomId = null,
                Status = "InUse",
                IsActive = true,
                CreatedBy = 1,
                CreatedAt = now
            });
            context.IncidentReports.Add(new IncidentReport
            {
                IncidentId = 10,
                EquipmentId = 20,
                RoomId = 1,
                ReportedBy = 1,
                Description = "Broken",
                Status = incidentStatus,
                ReportedAt = now
            });
            context.SaveChanges();

            var controller = CreateController(context);
            var result = await controller.AssignEquipmentsFromStorage(1, new List<int> { 20 }, "Test assign");

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Equipments", redirect.ActionName);
            Assert.NotNull(controller.TempData["ErrorMessage"]);

            var eq = context.Equipments.Find(20);
            Assert.Null(eq!.CurrentRoomId);
            Assert.Empty(context.TransferHistories.ToList());
        }

        [Fact]
        public async Task AssignEquipmentsFromStorage_ValidEquipment_AssignsToRoomAndCreatesHistory_AndEmitsSignalR()
        {
            var context = GetInMemoryDbContext();
            var now = DateTime.Now;
            context.EquipmentCategories.Add(new EquipmentCategory { CategoryId = 1, CategoryCode = "MC", CategoryName = "Máy Chiếu", CreatedAt = now });
            context.Equipments.Add(new Equipment
            {
                EquipmentId = 21,
                AssetCode = "MC-021",
                EquipmentName = "Good",
                CategoryId = 1,
                CurrentRoomId = null,
                Status = "InUse",
                IsActive = true,
                CreatedBy = 1,
                CreatedAt = now
            });
            context.SaveChanges();

            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = CreateController(context, "Admin", hubMock.Object);
            var result = await controller.AssignEquipmentsFromStorage(1, new List<int> { 21 }, "Cấp phát từ kho");

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Equipments", redirect.ActionName);
            Assert.NotNull(controller.TempData["SuccessMessage"]);

            var eq = context.Equipments.Find(21);
            Assert.Equal(1, eq!.CurrentRoomId);
            var history = Assert.Single(context.TransferHistories.ToList());
            Assert.Null(history.FromRoomId);
            Assert.Equal(1, history.ToRoomId);
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }
    }
}
