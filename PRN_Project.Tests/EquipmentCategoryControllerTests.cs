using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using PRN_Project.Controllers;
using PRN_Project.Models;
using Xunit;

namespace PRN_Project.Tests
{
    public class EquipmentCategoryControllerTests
    {
        private static AppDbContext GetContextWithData()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            var context = new AppDbContext(options);

            context.EquipmentCategories.AddRange(
                new EquipmentCategory { CategoryId = 1, CategoryCode = "MC", CategoryName = "Máy Chiếu", CreatedAt = DateTime.Now },
                new EquipmentCategory { CategoryId = 2, CategoryCode = "TV", CategoryName = "Tivi", CreatedAt = DateTime.Now }
            );

            // Thêm 1 equipment thuộc category 1 để test chặn xóa
            context.Equipments.Add(
                new Equipment { EquipmentId = 1, CategoryId = 1, AssetCode = "MC-001", EquipmentName = "Máy chiếu Panasonic", Status = "InUse", IsActive = true, CreatedBy = 1, CreatedAt = DateTime.Now }
            );

            context.SaveChanges();
            return context;
        }

        private static EquipmentCategoryController CreateController(AppDbContext context, Mock<Microsoft.AspNetCore.SignalR.IHubContext<PRN_Project.Hubs.CemsHub>>? hubMock = null)
        {
            var controller = new EquipmentCategoryController(context, hubMock?.Object);
            controller.TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());
            return controller;
        }

        [Fact]
        public async Task Index_ReturnsViewResult_WithListOfCategories()
        {
            using var context = GetContextWithData();
            var controller = CreateController(context);

            var result = await controller.Index();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<CategoryListViewModel>>(viewResult.Model);
            Assert.Equal(2, model.Count());
        }

        [Fact]
        public async Task Create_ReturnsError_WhenNameExists()
        {
            using var context = GetContextWithData();
            var controller = CreateController(context);
            var newCategory = new CreateCategoryViewModel { CategoryName = "máy   chiếu" }; // Chuẩn hóa thành "Máy Chiếu" -> trùng

            var result = await controller.Create(newCategory);

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey("CategoryName"));
        }

        [Fact]
        public async Task Create_NormalizesTitleCase_GeneratesUniqueCode_AndEmitsSignalR()
        {
            using var context = GetContextWithData();
            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = CreateController(context, hubMock);
            var newCategory = new CreateCategoryViewModel { CategoryName = "  công   cụ  ngồi " };

            var result = await controller.Create(newCategory);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Equal("Equipments", redirect.ControllerName);

            var saved = await context.EquipmentCategories.FirstOrDefaultAsync(c => c.CategoryName == "Công Cụ Ngồi");
            Assert.NotNull(saved);
            Assert.Equal("CCN", saved!.CategoryCode);
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }

        [Fact]
        public async Task Create_ResolvesPrefixCollision_GeneratesNonCollidingCode()
        {
            using var context = GetContextWithData();
            var (hubMock, _) = MockHubHelper.CreateHubMock();
            var controller = CreateController(context, hubMock);

            // "MC" đã dùng cho "Máy Chiếu" -> "Máy Chủ" phải tự mở rộng thành "MAC"
            var result = await controller.Create(new CreateCategoryViewModel { CategoryName = "máy chủ" });

            Assert.IsType<RedirectToActionResult>(result);
            var saved = await context.EquipmentCategories.FirstOrDefaultAsync(c => c.CategoryName == "Máy Chủ");
            Assert.NotNull(saved);
            Assert.Equal("MAC", saved!.CategoryCode);
        }

        [Fact]
        public async Task Edit_PreservesCategoryCode_NormalizesName_AndEmitsSignalR()
        {
            using var context = GetContextWithData();
            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = CreateController(context, hubMock);

            var model = new EditCategoryViewModel
            {
                CategoryId = 2,
                CategoryCode = "TAMPERED",
                CategoryName = "  màn   hình  tương  tác "
            };

            var result = await controller.Edit(2, model);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Equipments", redirect.ControllerName);

            var updated = await context.EquipmentCategories.FindAsync(2);
            Assert.Equal("TV", updated!.CategoryCode); // Code preserved
            Assert.Equal("Màn Hình Tương Tác", updated.CategoryName);
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }

        [Fact]
        public async Task Edit_DbUpdateConcurrencyException_ReturnsViewWithError()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            using var context = new ThrowingAppDbContext(options);
            context.EquipmentCategories.Add(new EquipmentCategory { CategoryId = 2, CategoryCode = "TV", CategoryName = "Tivi", CreatedAt = DateTime.Now });
            await context.SaveChangesAsync();

            context.ExceptionFactory = () => new DbUpdateConcurrencyException("Concurrency conflict");
            var controller = CreateController(context);

            var result = await controller.Edit(2, new EditCategoryViewModel { CategoryId = 2, CategoryCode = "TV", CategoryName = "Smart Tivi" });

            Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
        }

        [Fact]
        public async Task Delete_ReturnsError_WhenCategoryHasEquipments()
        {
            using var context = GetContextWithData();
            var controller = CreateController(context);

            var result = await controller.Delete(1);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Không thể xóa danh mục này vì đang có thiết bị thuộc về nó.", controller.TempData["ErrorMessage"]);
            Assert.NotNull(await context.EquipmentCategories.FindAsync(1));
        }

        [Fact]
        public async Task Delete_Success_WhenCategoryIsEmpty_AndEmitsSignalR()
        {
            using var context = GetContextWithData();
            var (hubMock, clientProxyMock) = MockHubHelper.CreateHubMock();
            var controller = CreateController(context, hubMock);

            var result = await controller.Delete(2);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Đã xóa danh mục thiết bị thành công.", controller.TempData["SuccessMessage"]);
            Assert.Null(await context.EquipmentCategories.FindAsync(2));
            MockHubHelper.VerifyDataChangedSent(clientProxyMock, Times.Once());
        }
    }
}
