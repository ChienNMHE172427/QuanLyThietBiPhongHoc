using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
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
    public class EquipmentsControllerTests
    {
        private static AppDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options;

            return new AppDbContext(options);
        }

        private static EquipmentsController CreateController(AppDbContext context, int userId = 1, string role = "Admin", IHubContext<CemsHub>? hub = null)
        {
            var controller = new EquipmentsController(context, hub);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, "TestUser"),
                new Claim(ClaimTypes.Role, role)
            }, "mock"));

            var httpContext = new DefaultHttpContext { User = user };
            controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
            return controller;
        }

        private static void SeedBasicData(AppDbContext context)
        {
            var now = DateTime.Now;
            context.Users.AddRange(
                new User { UserId = 1, UserCode = "ADM01", FullName = "Admin", Email = "adm@cems.com", PasswordHash = "x", Role = "Admin", IsActive = true, CreatedAt = now },
                new User { UserId = 2, UserCode = "TECH01", FullName = "Tech", Email = "tech@cems.com", PasswordHash = "x", Role = "Technician", IsActive = true, CreatedAt = now }
            );
            context.EquipmentCategories.Add(new EquipmentCategory { CategoryId = 1, CategoryCode = "MC", CategoryName = "Máy Chiếu", CreatedAt = now });
            context.Rooms.AddRange(
                new Room { RoomId = 1, RoomCode = "AL-101", RoomName = "AL-101", Location = "Alpha", RoomType = "Phòng học (P)", Capacity = 35, IsActive = true, CreatedAt = now },
                new Room { RoomId = 2, RoomCode = "BE-201", RoomName = "BE-201", Location = "Beta", RoomType = "Phòng LAB", Capacity = 35, IsActive = true, CreatedAt = now },
                new Room { RoomId = 3, RoomCode = "DE-404", RoomName = "DE-404", Location = "Delta", RoomType = "Phòng học (P)", Capacity = 20, IsActive = false, CreatedAt = now }
            );
            context.SaveChanges();
        }

        [Fact]
        public async Task GetNextAssetCode_ReturnsSequentialCode_AndIgnoresLegacyEqCodes()
        {
            using var context = CreateContext();
            SeedBasicData(context);
            var now = DateTime.Now;
            context.Equipments.AddRange(
                new Equipment { EquipmentId = 1, CategoryId = 1, AssetCode = "EQ-P101-PRJ-001", EquipmentName = "Legacy", Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now },
                new Equipment { EquipmentId = 2, CategoryId = 1, AssetCode = "MC-001", EquipmentName = "New 1", Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now },
                new Equipment { EquipmentId = 3, CategoryId = 1, AssetCode = "MC-002", EquipmentName = "New 2", Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = now }
            );
            await context.SaveChangesAsync();

            var controller = CreateController(context);
            var result = await controller.GetNextAssetCode(1);

            var json = Assert.IsType<JsonResult>(result);
            var prop = json.Value!.GetType().GetProperty("assetCode");
            Assert.Equal("MC-003", prop!.GetValue(json.Value)?.ToString());
        }

        [Fact]
        public async Task Create_Post_IgnoresTamperedAssetCode_AutoGeneratesSequential_CreatesLogsAndEmitsSignalR()
        {
            using var context = CreateContext();
            SeedBasicData(context);
            context.Equipments.Add(new Equipment
            {
                EquipmentId = 1,
                CategoryId = 1,
                AssetCode = "MC-001",
                EquipmentName = "Existing",
                Status = "InUse",
                IsActive = true,
                CreatedBy = 1,
                CreatedAt = DateTime.Now
            });
            await context.SaveChangesAsync();

            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = CreateController(context, 1, "Admin", hubMock.Object);

            var model = new EquipmentCreateViewModel
            {
                AssetCode = "CUSTOM-HACK-999",
                EquipmentName = "  Máy chiếu BenQ  ",
                CategoryId = 1,
                CurrentRoomId = 1
            };

            var result = await controller.Create(model);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var created = await context.Equipments.FirstOrDefaultAsync(e => e.EquipmentName == "Máy chiếu BenQ");
            Assert.NotNull(created);
            Assert.Equal("MC-002", created!.AssetCode);
            Assert.Equal("InUse", created.Status);
            Assert.Single(context.TransferHistories.Where(t => t.EquipmentId == created.EquipmentId));
            Assert.Single(context.EquipmentStatusLogs.Where(l => l.EquipmentId == created.EquipmentId));
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }

        [Fact]
        public async Task Create_Post_InactiveRoom_ReturnsViewWithModelError()
        {
            using var context = CreateContext();
            SeedBasicData(context);

            var controller = CreateController(context);
            var model = new EquipmentCreateViewModel
            {
                EquipmentName = "Máy chiếu Test",
                CategoryId = 1,
                CurrentRoomId = 3 // Inactive DE-404
            };

            var result = await controller.Create(model);

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey(nameof(model.CurrentRoomId)));
        }

        [Fact]
        public async Task Index_And_GetEditableStatusList_DoNotContainUnderMaintenance()
        {
            using var context = CreateContext();
            SeedBasicData(context);

            var controller = CreateController(context);
            var result = await controller.Index(null, null, null, null);
            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<EquipmentListViewModel>(view.Model);

            Assert.DoesNotContain(model.Statuses, s => s.Value == "UnderMaintenance");

            var helperMethod = typeof(EquipmentsController).GetMethod("GetEditableStatusList", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(helperMethod);
            var editableStatuses = Assert.IsAssignableFrom<List<SelectListItem>>(helperMethod!.Invoke(null, null));
            Assert.DoesNotContain(editableStatuses, s => s.Value == "UnderMaintenance");
            Assert.Equal(new[] { "InUse", "PendingRepair" }, editableStatuses.Select(s => s.Value).ToArray());
        }

        [Fact]
        public async Task ProposeTransfer_AsAdmin_DirectTransfer_UpdatesRoom_CreatesHistory_AndEmitsSignalR()
        {
            using var context = CreateContext();
            SeedBasicData(context);
            context.Equipments.Add(new Equipment
            {
                EquipmentId = 10,
                CategoryId = 1,
                AssetCode = "MC-001",
                EquipmentName = "Epson",
                CurrentRoomId = 1,
                Status = "InUse",
                IsActive = true,
                CreatedBy = 1,
                CreatedAt = DateTime.Now
            });
            await context.SaveChangesAsync();

            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = CreateController(context, 1, "Admin", hubMock.Object);

            var result = await controller.ProposeTransfer(new ProposeTransferViewModel
            {
                EquipmentId = 10,
                CurrentRoomId = 1,
                ToRoomId = 2,
                Reason = "Điều chuyển sang BE-201"
            });

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Equal(2, (await context.Equipments.FindAsync(10))!.CurrentRoomId);
            Assert.Single(context.TransferHistories.ToList());
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }

        [Fact]
        public async Task Edit_Post_DbUpdateConcurrencyException_ReturnsViewWithFriendlyError()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            using var context = new ThrowingAppDbContext(options);
            SeedBasicData(context);
            context.Equipments.Add(new Equipment
            {
                EquipmentId = 10,
                CategoryId = 1,
                AssetCode = "MC-001",
                EquipmentName = "Epson",
                Status = "InUse",
                IsActive = true,
                CreatedBy = 1,
                CreatedAt = DateTime.Now
            });
            await context.SaveChangesAsync();

            context.ExceptionFactory = () => new DbUpdateConcurrencyException("Concurrency error");
            var controller = CreateController(context, 1, "Admin");

            var result = await controller.Edit(new EquipmentEditViewModel
            {
                EquipmentId = 10,
                AssetCode = "MC-001",
                CategoryName = "Máy Chiếu",
                Status = "InUse",
                EquipmentName = "Epson Updated"
            });

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
        }
    }
}
