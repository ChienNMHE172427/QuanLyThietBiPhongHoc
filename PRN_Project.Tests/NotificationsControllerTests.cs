using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PRN_Project.Controllers;
using PRN_Project.Models;
using Xunit;

namespace PRN_Project.Tests
{
    public class NotificationsControllerTests
    {
        private static AppDbContext CreateInMemoryContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new AppDbContext(options);
        }

        private static NotificationsController CreateController(AppDbContext context, int userId, string role)
        {
            var controller = new NotificationsController(context);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, "TestUser"),
                new Claim(ClaimTypes.Role, role)
            }, "mock"));

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = user }
            };
            return controller;
        }

        [Fact]
        public async Task Read_LecturerRoomNotification_MarksReadAndRedirectsToLecturerRoomsWithRoomId()
        {
            using var context = CreateInMemoryContext();
            context.Notifications.Add(new Notification
            {
                NotificationId = 1,
                RecipientId = 10,
                Title = "Điều chuyển thiết bị",
                Message = "Thiết bị đã được điều chuyển",
                Type = "TransferApproved",
                IsRead = false,
                SentAt = DateTime.Now,
                RelatedEntityType = "LecturerRoom",
                RelatedEntityId = 25
            });
            await context.SaveChangesAsync();

            var controller = CreateController(context, 10, "Lecturer");
            var result = await controller.Read(1);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Equal("LecturerRooms", redirect.ControllerName);
            Assert.NotNull(redirect.RouteValues);
            Assert.Equal(25, redirect.RouteValues!["roomId"]);

            var notif = await context.Notifications.FindAsync(1);
            Assert.True(notif!.IsRead);
        }

        [Fact]
        public async Task Read_EquipmentRequestNotification_MarksReadAndRedirectsToEquipmentRequests()
        {
            using var context = CreateInMemoryContext();
            context.Notifications.Add(new Notification
            {
                NotificationId = 2,
                RecipientId = 10,
                Title = "Yêu cầu thiết bị đã được cấp phát",
                Message = "Đã cấp phát",
                Type = "EquipmentRequestCompleted",
                IsRead = false,
                SentAt = DateTime.Now,
                RelatedEntityType = "EquipmentRequest",
                RelatedEntityId = 7
            });
            await context.SaveChangesAsync();

            var controller = CreateController(context, 10, "Lecturer");
            var result = await controller.Read(2);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Equal("EquipmentRequests", redirect.ControllerName);

            var notif = await context.Notifications.FindAsync(2);
            Assert.True(notif!.IsRead);
        }
    }
}
