using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Moq;
using PRN_Project.Controllers;
using PRN_Project.Hubs;
using PRN_Project.Models;
using Xunit;

namespace PRN_Project.Tests
{
    public class TechnicianIncidentsControllerTests
    {
        private static AppDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            return new AppDbContext(options);
        }

        private static TechnicianIncidentsController CreateController(
            AppDbContext context,
            int userId = 1,
            string role = "Admin",
            IHubContext<CemsHub>? hub = null,
            bool isAjax = false)
        {
            var controller = new TechnicianIncidentsController(context, hub);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, "TestUser"),
                new Claim(ClaimTypes.Role, role)
            }, "mock"));

            var httpContext = new DefaultHttpContext { User = user };
            if (isAjax)
            {
                httpContext.Request.Headers["X-Requested-With"] = "XMLHttpRequest";
            }

            controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
            return controller;
        }

        private static void SeedIncidents(AppDbContext context, int count)
        {
            var now = DateTime.Now;
            context.Users.AddRange(
                new User { UserId = 1, UserCode = "ADM01", FullName = "Admin", Email = "adm@cems.com", PasswordHash = "x", Role = "Admin", IsActive = true, CreatedAt = now },
                new User { UserId = 2, UserCode = "LEC01", FullName = "Lecturer", Email = "lec@cems.com", PasswordHash = "x", Role = "Lecturer", IsActive = true, CreatedAt = now },
                new User { UserId = 3, UserCode = "TECH01", FullName = "Tech", Email = "tech@cems.com", PasswordHash = "x", Role = "Technician", IsActive = true, CreatedAt = now }
            );
            context.EquipmentCategories.Add(new EquipmentCategory { CategoryId = 1, CategoryCode = "MC", CategoryName = "Máy Chiếu", CreatedAt = now });
            context.Rooms.AddRange(
                new Room { RoomId = 1, RoomCode = "AL-101", RoomName = "AL-101", Location = "Alpha", RoomType = "Phòng học (P)", Capacity = 35, IsActive = true, CreatedAt = now },
                new Room { RoomId = 2, RoomCode = "BE-201", RoomName = "BE-201", Location = "Beta", RoomType = "Phòng LAB", Capacity = 35, IsActive = true, CreatedAt = now }
            );

            for (int i = 1; i <= count; i++)
            {
                context.Equipments.Add(new Equipment
                {
                    EquipmentId = i,
                    CategoryId = 1,
                    AssetCode = $"MC-{i:D3}",
                    EquipmentName = $"Máy chiếu {i:D2}",
                    CurrentRoomId = i % 2 == 0 ? 2 : 1,
                    Status = "PendingRepair",
                    IsActive = true,
                    CreatedBy = 1,
                    CreatedAt = now
                });

                context.IncidentReports.Add(new IncidentReport
                {
                    IncidentId = i,
                    EquipmentId = i,
                    RoomId = i % 2 == 0 ? 2 : 1,
                    ReportedBy = 2,
                    AssignedTo = 3,
                    Description = $"Lỗi #{i}",
                    Status = i <= 4 ? "Pending" : (i <= 8 ? "InProgress" : "Resolved"),
                    ReportedAt = now.AddMinutes(-i),
                    IsOverdue = false
                });
            }

            context.SaveChanges();
        }

        [Fact]
        public async Task Index_ServerSideSortAndPagination_PageSize10()
        {
            using var context = CreateContext();
            SeedIncidents(context, 12);

            var controller = CreateController(context, userId: 1, role: "Admin");

            var p1 = await controller.Index(null, null, null, sortBy: "equipment", sortDir: "desc", page: 1);
            var v1 = Assert.IsType<ViewResult>(p1);
            var m1 = Assert.IsType<TechnicianIncidentListViewModel>(v1.Model);

            Assert.Equal(2, m1.TotalPages);
            Assert.Equal(10, m1.PageSize);
            Assert.Equal(10, m1.Incidents.Count);
            Assert.Equal("MC-012", m1.Incidents.First().Equipment.AssetCode);

            var p2 = await controller.Index(null, null, null, sortBy: "equipment", sortDir: "desc", page: 2);
            var v2 = Assert.IsType<ViewResult>(p2);
            var m2 = Assert.IsType<TechnicianIncidentListViewModel>(v2.Model);
            Assert.Equal(2, m2.Incidents.Count);
            Assert.Equal("MC-001", m2.Incidents.Last().Equipment.AssetCode);
        }

        [Fact]
        public async Task Index_AjaxRequest_ReturnsPartialView_IncidentListPartial()
        {
            using var context = CreateContext();
            SeedIncidents(context, 3);

            var controller = CreateController(context, userId: 1, role: "Admin", isAjax: true);

            var result = await controller.Index(null, null, null, sortBy: "incidentid", sortDir: "asc", page: 1);

            var partial = Assert.IsType<PartialViewResult>(result);
            Assert.Equal("_IncidentListPartial", partial.ViewName);
            var model = Assert.IsType<TechnicianIncidentListViewModel>(partial.Model);
            Assert.Equal(3, model.Incidents.Count);
        }

        [Fact]
        public async Task Accept_DbUpdateConcurrencyException_RedirectsToIndexWithFriendlyError()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            using var context = new ThrowingAppDbContext(options);
            SeedIncidents(context, 1);

            context.ExceptionFactory = () => new DbUpdateConcurrencyException("Concurrency error on incident");
            var controller = CreateController(context, userId: 3, role: "Technician");

            var result = await controller.Accept(1);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.NotNull(controller.TempData["ErrorMessage"]);
        }
    }
}
