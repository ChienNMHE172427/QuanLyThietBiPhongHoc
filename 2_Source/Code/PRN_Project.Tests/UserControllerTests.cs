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
using Moq;
using PRN_Project.Controllers;
using PRN_Project.Hubs;
using PRN_Project.Models;
using PRN_Project.Services;
using Xunit;

namespace PRN_Project.Tests
{
    public class UserControllerTests
    {
        private AppDbContext GetInMemoryDbContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            var context = new AppDbContext(options);

            // Seed mock data
            context.Users.AddRange(new List<User>
            {
                new User { UserId = 1, UserCode = "ADMIN01", FullName = "Admin User", Role = "Admin", Email = "a@cems.com", IsActive = true, PasswordHash = "dummy", CreatedAt = DateTime.Now },
                new User { UserId = 2, UserCode = "TECH01", FullName = "Tech User 1", Role = "Technician", Email = "t1@cems.com", IsActive = true, PasswordHash = "dummy", CreatedAt = DateTime.Now },
                new User { UserId = 3, UserCode = "TECH02", FullName = "Tech User 2", Role = "Technician", Email = "t2@cems.com", IsActive = false, PasswordHash = "dummy", CreatedAt = DateTime.Now },
                new User { UserId = 4, UserCode = "LEC01", FullName = "Lecturer User", Role = "Lecturer", Email = "l1@cems.com", IsActive = true, PasswordHash = "dummy", CreatedAt = DateTime.Now }
            });
            context.SaveChanges();

            return context;
        }

        [Fact]
        public async Task Index_ReturnsViewResult_WithListOfUsers()
        {
            var context = GetInMemoryDbContext();
            var mockEmailService = new Mock<IEmailService>();
            var controller = new UserController(context, mockEmailService.Object);

            var result = await controller.Index(null, null, null, null, null, 1);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<UserListViewModel>(viewResult.Model);
            Assert.Equal(4, model.Users.Count());
            Assert.Equal(1, model.CurrentPage);
            Assert.Equal(1, model.TotalPages);
        }

        [Fact]
        public async Task Index_WithRoleFilter_ReturnsFilteredUsers()
        {
            var context = GetInMemoryDbContext();
            var mockEmailService = new Mock<IEmailService>();
            var controller = new UserController(context, mockEmailService.Object);

            var result = await controller.Index(null, "Technician", null, null, null, 1);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<UserListViewModel>(viewResult.Model);
            Assert.Equal(2, model.Users.Count());
        }

        [Fact]
        public async Task Index_WithSearchTerm_ReturnsMatchingUsers()
        {
            var context = GetInMemoryDbContext();
            var mockEmailService = new Mock<IEmailService>();
            var controller = new UserController(context, mockEmailService.Object);

            var result = await controller.Index("Tech User 2", null, null, null, null, 1);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<UserListViewModel>(viewResult.Model);
            Assert.Single(model.Users);
            Assert.Equal("TECH02", model.Users.First().UserCode);
        }

        [Fact]
        public async Task Index_WithStatusFilter_ReturnsFilteredUsers()
        {
            var context = GetInMemoryDbContext();
            var mockEmailService = new Mock<IEmailService>();
            var controller = new UserController(context, mockEmailService.Object);

            var result = await controller.Index(null, null, "Inactive", null, null, 1);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<UserListViewModel>(viewResult.Model);
            Assert.Single(model.Users);
            Assert.False(model.Users.First().IsActive);
        }

        [Fact]
        public async Task Index_ServerSideSortAndPagination_PageSize10()
        {
            var context = GetInMemoryDbContext();
            for (int i = 2; i <= 9; i++)
            {
                context.Users.Add(new User
                {
                    UserId = 100 + i,
                    UserCode = $"LEC{i:D2}",
                    FullName = $"Zed Lecturer {i:D2}",
                    Role = "Lecturer",
                    Email = $"lec{i}@cems.com",
                    IsActive = true,
                    PasswordHash = "dummy",
                    CreatedAt = DateTime.Now
                });
            }
            await context.SaveChangesAsync();

            var controller = new UserController(context, Mock.Of<IEmailService>());

            // 12 users -> pageSize 10 -> 2 pages
            var p1 = await controller.Index(null, null, null, sortBy: "usercode", sortDir: "desc", page: 1);
            var v1 = Assert.IsType<ViewResult>(p1);
            var m1 = Assert.IsType<UserListViewModel>(v1.Model);
            Assert.Equal(2, m1.TotalPages);
            Assert.Equal(10, m1.PageSize);
            Assert.Equal(10, m1.Users.Count());
            Assert.Equal("TECH02", m1.Users.First().UserCode);

            var p2 = await controller.Index(null, null, null, sortBy: "usercode", sortDir: "desc", page: 2);
            var v2 = Assert.IsType<ViewResult>(p2);
            var m2 = Assert.IsType<UserListViewModel>(v2.Model);
            Assert.Equal(2, m2.Users.Count());
            Assert.Equal("ADMIN01", m2.Users.Last().UserCode);
        }

        [Fact]
        public async Task Create_Post_ValidModel_CreatesUser_SendsEmail_AndEmitsSignalR()
        {
            var context = GetInMemoryDbContext();
            var mockEmailService = new Mock<IEmailService>();
            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = new UserController(context, mockEmailService.Object, hubMock.Object);
            controller.TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

            var model = new CreateUserViewModel
            {
                UserCode = "TECH99",
                FullName = "New User",
                Email = "new@cems.com",
                Role = "Technician"
            };

            var result = await controller.Create(model);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectResult.ActionName);

            var userInDb = context.Users.FirstOrDefault(u => u.Email == "new@cems.com");
            Assert.NotNull(userInDb);
            Assert.True(Helpers.PasswordHelper.VerifyPassword("Cems@123", userInDb!.PasswordHash));

            mockEmailService.Verify(e => e.SendEmailAsync(
                It.Is<string>(s => s == "new@cems.com"),
                It.IsAny<string>(),
                It.Is<string>(body => body.Contains("Cems@123"))),
                Times.Once);
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }

        [Fact]
        public async Task Edit_Post_ValidModel_UpdatesUser_AndEmitsSignalR()
        {
            var context = GetInMemoryDbContext();
            var mockEmailService = new Mock<IEmailService>();
            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = new UserController(context, mockEmailService.Object, hubMock.Object);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "2")
            }));
            var httpContext = new DefaultHttpContext { User = user };
            controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());

            var model = new EditUserViewModel
            {
                UserId = 1,
                UserCode = "TECH99",
                FullName = null,
                Email = "a@cems.com",
                Role = "Technician"
            };

            var result = await controller.Edit(1, model);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectResult.ActionName);

            var userInDb = context.Users.Find(1);
            Assert.Equal("Admin User", userInDb!.FullName);
            Assert.Equal("Technician", userInDb.Role);
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }

        [Fact]
        public async Task ToggleStatus_NotSelf_TogglesActiveStatus_AndEmitsSignalR()
        {
            var context = GetInMemoryDbContext();
            var mockEmailService = new Mock<IEmailService>();
            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = new UserController(context, mockEmailService.Object, hubMock.Object);

            var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "1")
            }));
            var httpContext = new DefaultHttpContext { User = user };
            controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());

            var result = await controller.ToggleStatus(2);

            Assert.IsType<RedirectToActionResult>(result);
            var user2 = context.Users.Find(2);
            Assert.False(user2!.IsActive);
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }

        [Fact]
        public async Task ToggleStatus_Self_CannotToggle()
        {
            var context = GetInMemoryDbContext();
            var mockEmailService = new Mock<IEmailService>();
            var controller = new UserController(context, mockEmailService.Object);

            var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "1")
            }));
            var httpContext = new DefaultHttpContext { User = user };
            controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());

            var result = await controller.ToggleStatus(1);

            Assert.IsType<RedirectToActionResult>(result);
            var user1 = context.Users.Find(1);
            Assert.True(user1!.IsActive);
        }
    }
}
