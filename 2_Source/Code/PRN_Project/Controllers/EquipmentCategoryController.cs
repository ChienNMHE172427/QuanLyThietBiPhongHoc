using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using PRN_Project.Helpers;
using PRN_Project.Hubs;
using PRN_Project.Models;
using System.Linq;
using System.Threading.Tasks;

namespace PRN_Project.Controllers
{
    [Authorize(Roles = "Admin")]
    public class EquipmentCategoryController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IHubContext<CemsHub>? _hubContext;

        public EquipmentCategoryController(AppDbContext context, IHubContext<CemsHub>? hubContext = null)
        {
            _context = context;
            _hubContext = hubContext;
        }

        private Task NotifyDataChangedAsync() =>
            _hubContext != null ? _hubContext.Clients.All.SendAsync("DataChanged") : Task.CompletedTask;

        public async Task<IActionResult> Index()
        {
            var categories = await _context.EquipmentCategories
                .Select(c => new CategoryListViewModel
                {
                    CategoryId = c.CategoryId,
                    CategoryCode = c.CategoryCode,
                    CategoryName = c.CategoryName,
                    CreatedAt = c.CreatedAt,
                    EquipmentCount = c.Equipment.Count
                })
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            return View(categories);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateCategoryViewModel model)
        {
            model.CategoryName = CodeGeneratorHelper.NormalizeCategoryName(model.CategoryName);
            if (string.IsNullOrWhiteSpace(model.CategoryName))
            {
                ModelState.AddModelError("CategoryName", "Tên danh mục không được để trống");
            }

            if (ModelState.IsValid)
            {
                if (await _context.EquipmentCategories.AnyAsync(c => c.CategoryName == model.CategoryName))
                {
                    ModelState.AddModelError("CategoryName", "Tên danh mục này đã tồn tại.");
                    return View(model);
                }

                const int maxRetries = 3;
                for (int attempt = 1; attempt <= maxRetries; attempt++)
                {
                    var categoryCode = CodeGeneratorHelper.GenerateUniqueCategoryCode(
                        model.CategoryName,
                        code => _context.EquipmentCategories.Any(c => c.CategoryCode == code));

                    var category = new EquipmentCategory
                    {
                        CategoryCode = categoryCode,
                        CategoryName = model.CategoryName,
                        CreatedAt = System.DateTime.Now
                    };

                    _context.EquipmentCategories.Add(category);
                    try
                    {
                        await _context.SaveChangesAsync();
                        await NotifyDataChangedAsync();

                        TempData["SuccessMessage"] = $"Đã thêm danh mục thiết bị {category.CategoryName} ({category.CategoryCode}) thành công.";
                        return RedirectToAction("Index", "Equipments");
                    }
                    catch (DbUpdateException)
                    {
                        _context.Entry(category).State = EntityState.Detached;

                        if (await _context.EquipmentCategories.AnyAsync(c => c.CategoryName == model.CategoryName))
                        {
                            ModelState.AddModelError("CategoryName", "Tên danh mục này đã tồn tại.");
                            return View(model);
                        }

                        if (attempt == maxRetries)
                        {
                            ModelState.AddModelError(string.Empty, "Không thể sinh mã danh mục duy nhất. Vui lòng thử lại.");
                            return View(model);
                        }
                    }
                }
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var category = await _context.EquipmentCategories.FindAsync(id);
            if (category == null)
            {
                return NotFound();
            }

            var model = new EditCategoryViewModel
            {
                CategoryId = category.CategoryId,
                CategoryCode = category.CategoryCode,
                CategoryName = category.CategoryName
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, EditCategoryViewModel model)
        {
            if (id != model.CategoryId)
            {
                return NotFound();
            }

            var category = await _context.EquipmentCategories.FindAsync(id);
            if (category == null)
            {
                return NotFound();
            }

            model.CategoryCode = category.CategoryCode;
            model.CategoryName = CodeGeneratorHelper.NormalizeCategoryName(model.CategoryName);
            if (string.IsNullOrWhiteSpace(model.CategoryName))
            {
                ModelState.AddModelError("CategoryName", "Tên danh mục không được để trống");
            }

            if (ModelState.IsValid)
            {
                if (category.CategoryName != model.CategoryName && await _context.EquipmentCategories.AnyAsync(c => c.CategoryName == model.CategoryName))
                {
                    ModelState.AddModelError("CategoryName", "Tên danh mục này đã tồn tại.");
                    return View(model);
                }

                category.CategoryName = model.CategoryName;
                try
                {
                    _context.Update(category);
                    await _context.SaveChangesAsync();
                    await NotifyDataChangedAsync();

                    TempData["SuccessMessage"] = "Cập nhật danh mục thiết bị thành công.";
                    return RedirectToAction("Index", "Equipments");
                }
                catch (DbUpdateConcurrencyException)
                {
                    ModelState.AddModelError(string.Empty, "Danh mục vừa bị thay đổi bởi thao tác khác. Vui lòng tải lại trang.");
                }
                catch (DbUpdateException)
                {
                    ModelState.AddModelError("CategoryName", "Tên danh mục này đã tồn tại hoặc dữ liệu không hợp lệ.");
                }
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var category = await _context.EquipmentCategories
                .Include(c => c.Equipment)
                .FirstOrDefaultAsync(c => c.CategoryId == id);

            if (category == null)
            {
                return NotFound();
            }

            if (category.Equipment.Any())
            {
                TempData["ErrorMessage"] = "Không thể xóa danh mục này vì đang có thiết bị thuộc về nó.";
                return RedirectToAction("Index", "Equipments");
            }

            try
            {
                _context.EquipmentCategories.Remove(category);
                await _context.SaveChangesAsync();
                await NotifyDataChangedAsync();

                TempData["SuccessMessage"] = "Đã xóa danh mục thiết bị thành công.";
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Danh mục vừa bị thay đổi hoặc xóa bởi thao tác khác.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] = "Không thể xóa danh mục này vì đang có dữ liệu liên kết.";
            }

            return RedirectToAction("Index", "Equipments");
        }
    }
}
