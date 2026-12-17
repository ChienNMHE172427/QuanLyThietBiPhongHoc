using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using PRN_Project.Helpers;
using PRN_Project.Hubs;
using PRN_Project.Models;

namespace PRN_Project.Controllers
{
    [Authorize(Roles = "Technician,Admin")]
    public class EquipmentsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IHubContext<CemsHub>? _hubContext;

        public EquipmentsController(AppDbContext context, IHubContext<CemsHub>? hubContext = null)
        {
            _context = context;
            _hubContext = hubContext;
        }

        private Task NotifyDataChangedAsync() =>
            _hubContext != null ? _hubContext.Clients.All.SendAsync("DataChanged") : Task.CompletedTask;

        // [QUẢN LÝ THIẾT BỊ - DANH SÁCH] Hiển thị kho thiết bị theo danh mục, hỗ trợ lọc/tìm kiếm AJAX
        // GET: Equipments
        [HttpGet]
        public async Task<IActionResult> Index(string? search, int? roomId, string? status, int? expandCategoryId)
        {
            var categories = await _context.EquipmentCategories
                .AsNoTracking()
                .OrderBy(c => c.CategoryName)
                .ToListAsync();

            var activeCountsByCategory = await _context.Equipments
                .AsNoTracking()
                .Where(e => e.IsActive)
                .GroupBy(e => e.CategoryId)
                .Select(g => new { CategoryId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CategoryId, x => x.Count);

            var query = _context.Equipments
                .AsNoTracking()
                .Include(e => e.Category)
                .Include(e => e.CurrentRoom)
                .AsQueryable();

            if (status == "Inactive")
            {
                query = query.Where(e => !e.IsActive);
            }
            else if (status == "All")
            {
                // Hiển thị cả đang hoạt động và ngừng hoạt động
            }
            else if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(e => e.IsActive && e.Status == status);
            }
            else
            {
                query = query.Where(e => e.IsActive);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var cleanSearch = search.Trim();
                query = query.Where(e =>
                    e.EquipmentName.Contains(cleanSearch) ||
                    e.AssetCode.Contains(cleanSearch) ||
                    (e.SerialNumber != null && e.SerialNumber.Contains(cleanSearch)));
            }

            if (roomId.HasValue)
            {
                if (roomId.Value == 0)
                {
                    query = query.Where(e => e.CurrentRoomId == null);
                }
                else
                {
                    query = query.Where(e => e.CurrentRoomId == roomId.Value);
                }
            }

            var equipments = await query
                .OrderByDescending(e => e.IsActive)
                .ThenBy(e =>
                    e.Status == "PendingRepair" ? 1 :
                    e.Status == "InUse" ? 2 : 3)
                .ThenBy(e => e.AssetCode)
                .Select(e => new EquipmentListItemViewModel
                {
                    EquipmentId = e.EquipmentId,
                    CategoryId = e.CategoryId,
                    AssetCode = e.AssetCode,
                    EquipmentName = e.EquipmentName,
                    CategoryName = e.Category.CategoryName,
                    RoomDisplayName = e.CurrentRoom != null
                        ? (e.CurrentRoom.RoomCode == e.CurrentRoom.Location ? e.CurrentRoom.RoomCode : $"{e.CurrentRoom.RoomCode} - {e.CurrentRoom.Location}")
                        : "Lưu kho (Chưa gán)",
                    Status = e.Status,
                    IsActive = e.IsActive,
                    WarrantyExpiry = e.WarrantyExpiry
                })
                .ToListAsync();

            var equipmentsByCategory = equipments
                .GroupBy(e => e.CategoryId)
                .ToDictionary(g => g.Key, g => g.ToList());

            bool isFiltering = !string.IsNullOrWhiteSpace(search) || roomId.HasValue || !string.IsNullOrWhiteSpace(status);

            var categoryGroups = categories.Select(c => new CategoryEquipmentGroupViewModel
            {
                CategoryId = c.CategoryId,
                CategoryName = c.CategoryName,
                Description = c.Description,
                TotalActiveCount = activeCountsByCategory.GetValueOrDefault(c.CategoryId, 0),
                Equipments = equipmentsByCategory.GetValueOrDefault(c.CategoryId, new List<EquipmentListItemViewModel>())
            }).ToList();

            var model = new EquipmentListViewModel
            {
                Search = search,
                RoomId = roomId,
                Status = status,
                ExpandCategoryId = expandCategoryId,
                IsFiltering = isFiltering,
                Equipments = equipments,
                CategoryGroups = categoryGroups,
                Categories = categories.Select(c => new SelectListItem { Value = c.CategoryId.ToString(), Text = c.CategoryName }).ToList(),
                Rooms = await _context.Rooms
                    .Where(r => r.IsActive)
                    .OrderBy(r => r.RoomCode)
                    .Select(r => new SelectListItem
                    {
                        Value = r.RoomId.ToString(),
                        Text = r.RoomCode == r.Location ? r.RoomCode : $"{r.RoomCode} - {r.Location}"
                    })
                    .ToListAsync(),
                Statuses = new List<SelectListItem>
                {
                    new() { Value = "InUse", Text = "Đang sử dụng" },
                    new() { Value = "PendingRepair", Text = "Chờ sửa chữa" },
                    new() { Value = "Inactive", Text = "Ngừng hoạt động" },
                    new() { Value = "All", Text = "Tất cả trạng thái" }
                }
            };

            var pendingTransferIds = await _context.TransferRequests
                .Where(t => t.Status == "Pending")
                .Select(t => t.EquipmentId)
                .Distinct()
                .ToListAsync();
            ViewBag.PendingTransferEquipmentIds = new HashSet<int>(pendingTransferIds);

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return PartialView("_CategoryAccordionList", model);
            }

            return View(model);
        }

        // GET: Equipments/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var equipment = await _context.Equipments
                .Include(e => e.Category)
                .Include(e => e.CurrentRoom)
                .Include(e => e.CreatedByNavigation)
                .Include(e => e.UpdatedByNavigation)
                .Include(e => e.TransferHistories)
                    .ThenInclude(th => th.FromRoom)
                .Include(e => e.TransferHistories)
                    .ThenInclude(th => th.ToRoom)
                .Include(e => e.TransferHistories)
                    .ThenInclude(th => th.TransferredByNavigation)
                .Include(e => e.EquipmentStatusLogs)
                    .ThenInclude(esl => esl.ChangedByNavigation)
                .FirstOrDefaultAsync(e => e.EquipmentId == id);

            if (equipment == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thiết bị.";
                return RedirectToAction(nameof(Index));
            }

            return View(equipment);
        }

        // GET: Equipments/GetNextAssetCode?categoryId=1
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetNextAssetCode(int categoryId)
        {
            var category = await _context.EquipmentCategories
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.CategoryId == categoryId);

            if (category == null || string.IsNullOrWhiteSpace(category.CategoryCode))
            {
                return Json(new { assetCode = string.Empty });
            }

            var prefix = category.CategoryCode + "-";
            var existingCodes = await _context.Equipments
                .AsNoTracking()
                .Where(e => e.AssetCode.StartsWith(prefix))
                .Select(e => e.AssetCode)
                .ToListAsync();

            var assetCode = CodeGeneratorHelper.BuildNextAssetCode(category.CategoryCode, existingCodes);
            return Json(new { assetCode });
        }

        // GET: Equipments/Create
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create(int? categoryId, int? roomId)
        {
            string? previewAssetCode = null;
            if (categoryId.HasValue && categoryId.Value > 0)
            {
                var category = await _context.EquipmentCategories
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.CategoryId == categoryId.Value);
                if (category != null && !string.IsNullOrWhiteSpace(category.CategoryCode))
                {
                    var prefix = category.CategoryCode + "-";
                    var existingCodes = await _context.Equipments
                        .AsNoTracking()
                        .Where(e => e.AssetCode.StartsWith(prefix))
                        .Select(e => e.AssetCode)
                        .ToListAsync();
                    previewAssetCode = CodeGeneratorHelper.BuildNextAssetCode(category.CategoryCode, existingCodes);
                }
            }

            var model = new EquipmentCreateViewModel
            {
                AssetCode = previewAssetCode,
                CategoryId = categoryId ?? 0,
                CurrentRoomId = roomId,
                Categories = await GetCategorySelectList(),
                Rooms = await GetRoomSelectList()
            };
            return View(model);
        }

        // POST: Equipments/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create(EquipmentCreateViewModel model)
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            ModelState.Remove(nameof(model.AssetCode));

            var category = await _context.EquipmentCategories
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.CategoryId == model.CategoryId);

            if (category == null)
            {
                ModelState.AddModelError(nameof(model.CategoryId), "Loại thiết bị không tồn tại.");
            }

            if (model.CurrentRoomId.HasValue)
            {
                var roomIsActive = await _context.Rooms
                    .AnyAsync(r => r.RoomId == model.CurrentRoomId.Value && r.IsActive);
                if (!roomIsActive)
                {
                    ModelState.AddModelError(nameof(model.CurrentRoomId), "Phòng học được chọn không tồn tại hoặc đang tạm ngưng hoạt động.");
                }
            }

            if (!ModelState.IsValid || category == null)
            {
                model.Categories = await GetCategorySelectList();
                model.Rooms = await GetRoomSelectList();
                return View(model);
            }

            const int maxRetries = 3;
            Equipment? createdEquipment = null;

            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                var prefix = category.CategoryCode + "-";
                var existingCodes = await _context.Equipments
                    .AsNoTracking()
                    .Where(e => e.AssetCode.StartsWith(prefix))
                    .Select(e => e.AssetCode)
                    .ToListAsync();

                var generatedAssetCode = CodeGeneratorHelper.BuildNextAssetCode(category.CategoryCode, existingCodes);
                var now = DateTime.Now;

                var equipment = new Equipment
                {
                    AssetCode = generatedAssetCode,
                    EquipmentName = model.EquipmentName.Trim(),
                    CategoryId = model.CategoryId,
                    CurrentRoomId = model.CurrentRoomId,
                    SerialNumber = model.SerialNumber?.Trim(),
                    Manufacturer = model.Manufacturer?.Trim(),
                    Status = "InUse",
                    IsActive = true,
                    Notes = model.Notes?.Trim(),
                    CreatedBy = userId.Value,
                    CreatedAt = now
                };

                await using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    _context.Equipments.Add(equipment);
                    await _context.SaveChangesAsync();

                    if (equipment.CurrentRoomId.HasValue)
                    {
                        var transfer = new TransferHistory
                        {
                            EquipmentId = equipment.EquipmentId,
                            FromRoomId = null,
                            ToRoomId = equipment.CurrentRoomId.Value,
                            TransferredBy = userId.Value,
                            TransferDate = now,
                            Reason = "Khởi tạo thiết bị mới và bàn giao phòng học."
                        };
                        _context.TransferHistories.Add(transfer);
                    }

                    var statusLog = new EquipmentStatusLog
                    {
                        EquipmentId = equipment.EquipmentId,
                        ChangedBy = userId.Value,
                        OldStatus = null,
                        NewStatus = equipment.Status,
                        FieldChanged = "Status",
                        OldValue = null,
                        NewValue = equipment.Status,
                        ChangeReason = "Thêm mới thiết bị vào hệ thống.",
                        ChangedAt = now
                    };
                    _context.EquipmentStatusLogs.Add(statusLog);
                    await _context.SaveChangesAsync();

                    await transaction.CommitAsync();
                    createdEquipment = equipment;
                    break;
                }
                catch (DbUpdateException)
                {
                    await transaction.RollbackAsync();
                    _context.ChangeTracker.Clear();

                    if (attempt == maxRetries)
                    {
                        ModelState.AddModelError(string.Empty, "Không thể sinh mã tài sản duy nhất lúc này. Vui lòng thử lại.");
                        model.Categories = await GetCategorySelectList();
                        model.Rooms = await GetRoomSelectList();
                        return View(model);
                    }
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync();
                    ModelState.AddModelError(string.Empty, "Có lỗi xảy ra khi lưu dữ liệu. Vui lòng thử lại.");
                    model.Categories = await GetCategorySelectList();
                    model.Rooms = await GetRoomSelectList();
                    return View(model);
                }
            }

            if (createdEquipment == null)
            {
                model.Categories = await GetCategorySelectList();
                model.Rooms = await GetRoomSelectList();
                return View(model);
            }

            await NotifyDataChangedAsync();
            TempData["SuccessMessage"] = $"Thêm mới thiết bị {createdEquipment.AssetCode} thành công.";
            return RedirectToAction(nameof(Index), new { expandCategoryId = createdEquipment.CategoryId });
        }

        // GET: Equipments/Edit/5
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int id)
        {
            var equipment = await _context.Equipments
                .Include(e => e.Category)
                .FirstOrDefaultAsync(e => e.EquipmentId == id && e.IsActive);

            if (equipment == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thiết bị hoặc thiết bị đã ngừng hoạt động.";
                return RedirectToAction(nameof(Index));
            }

            var model = new EquipmentEditViewModel
            {
                EquipmentId = equipment.EquipmentId,
                AssetCode = equipment.AssetCode,
                CategoryName = equipment.Category.CategoryName,
                Status = equipment.Status,
                EquipmentName = equipment.EquipmentName,
                SerialNumber = equipment.SerialNumber,
                Manufacturer = equipment.Manufacturer,
                Notes = equipment.Notes
            };

            return View(model);
        }

        // POST: Equipments/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(EquipmentEditViewModel model)
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var equipment = await _context.Equipments
                .Include(e => e.Category)
                .FirstOrDefaultAsync(e => e.EquipmentId == model.EquipmentId && e.IsActive);

            if (equipment == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thiết bị hoặc thiết bị đã ngừng hoạt động.";
                return RedirectToAction(nameof(Index));
            }

            // Luôn lấy Mã tài sản, Loại thiết bị và Trạng thái thật từ DB (không cho sửa tay từ form)
            model.AssetCode = equipment.AssetCode;
            model.CategoryName = equipment.Category.CategoryName;
            model.Status = equipment.Status;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Generate audit logs for changed fields
            var changeTime = DateTime.Now;
            var logs = new List<EquipmentStatusLog>();

            if (equipment.EquipmentName != model.EquipmentName.Trim())
            {
                logs.Add(new EquipmentStatusLog
                {
                    EquipmentId = equipment.EquipmentId,
                    ChangedBy = userId.Value,
                    OldStatus = equipment.Status,
                    NewStatus = equipment.Status,
                    FieldChanged = "Tên thiết bị",
                    OldValue = equipment.EquipmentName,
                    NewValue = model.EquipmentName.Trim(),
                    ChangeReason = "Chỉnh sửa thông tin thiết bị",
                    ChangedAt = changeTime
                });
            }

            if ((equipment.SerialNumber ?? "") != (model.SerialNumber?.Trim() ?? ""))
            {
                logs.Add(new EquipmentStatusLog
                {
                    EquipmentId = equipment.EquipmentId,
                    ChangedBy = userId.Value,
                    OldStatus = equipment.Status,
                    NewStatus = equipment.Status,
                    FieldChanged = "Số Serial",
                    OldValue = string.IsNullOrEmpty(equipment.SerialNumber) ? "Trống" : equipment.SerialNumber,
                    NewValue = string.IsNullOrEmpty(model.SerialNumber) ? "Trống" : model.SerialNumber.Trim(),
                    ChangeReason = "Chỉnh sửa thông tin thiết bị",
                    ChangedAt = changeTime
                });
            }

            if ((equipment.Manufacturer ?? "") != (model.Manufacturer?.Trim() ?? ""))
            {
                logs.Add(new EquipmentStatusLog
                {
                    EquipmentId = equipment.EquipmentId,
                    ChangedBy = userId.Value,
                    OldStatus = equipment.Status,
                    NewStatus = equipment.Status,
                    FieldChanged = "Hãng sản xuất",
                    OldValue = string.IsNullOrEmpty(equipment.Manufacturer) ? "Trống" : equipment.Manufacturer,
                    NewValue = string.IsNullOrEmpty(model.Manufacturer) ? "Trống" : model.Manufacturer.Trim(),
                    ChangeReason = "Chỉnh sửa thông tin thiết bị",
                    ChangedAt = changeTime
                });
            }

            if ((equipment.Notes ?? "") != (model.Notes?.Trim() ?? ""))
            {
                logs.Add(new EquipmentStatusLog
                {
                    EquipmentId = equipment.EquipmentId,
                    ChangedBy = userId.Value,
                    OldStatus = equipment.Status,
                    NewStatus = equipment.Status,
                    FieldChanged = "Ghi chú",
                    OldValue = string.IsNullOrEmpty(equipment.Notes) ? "Trống" : equipment.Notes,
                    NewValue = string.IsNullOrEmpty(model.Notes) ? "Trống" : model.Notes.Trim(),
                    ChangeReason = "Chỉnh sửa thông tin thiết bị",
                    ChangedAt = changeTime
                });
            }

            equipment.EquipmentName = model.EquipmentName.Trim();
            equipment.SerialNumber = model.SerialNumber?.Trim();
            equipment.Manufacturer = model.Manufacturer?.Trim();
            equipment.Notes = model.Notes?.Trim();
            equipment.UpdatedBy = userId.Value;
            equipment.UpdatedAt = changeTime;

            if (logs.Any())
            {
                _context.EquipmentStatusLogs.AddRange(logs);
            }

            try
            {
                _context.Update(equipment);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                ModelState.AddModelError(string.Empty, "Dữ liệu thiết bị vừa được người khác cập nhật. Vui lòng tải lại trang và thử lại.");
                return View(model);
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(string.Empty, "Không thể cập nhật thiết bị do xung đột dữ liệu. Vui lòng kiểm tra lại.");
                return View(model);
            }
            catch (Exception)
            {
                ModelState.AddModelError(string.Empty, "Có lỗi xảy ra khi cập nhật thiết bị. Vui lòng thử lại.");
                return View(model);
            }

            await NotifyDataChangedAsync();
            TempData["SuccessMessage"] = $"Cập nhật thiết bị {equipment.AssetCode} thành công.";
            return RedirectToAction(nameof(Index), new { expandCategoryId = equipment.CategoryId });
        }

        // POST: Equipments/Deactivate
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Deactivate(int equipmentId, string? reason)
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var equipment = await _context.Equipments
                .FirstOrDefaultAsync(e => e.EquipmentId == equipmentId);

            if (equipment == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thiết bị.";
                return RedirectToAction(nameof(Index));
            }

            if (!equipment.IsActive)
            {
                TempData["ErrorMessage"] = "Thiết bị này đã ngừng hoạt động trước đó.";
                return RedirectToAction(nameof(Index), new { status = "Inactive", expandCategoryId = equipment.CategoryId });
            }

            var cleanReason = string.IsNullOrWhiteSpace(reason)
                ? "Ngừng hoạt động và thu hồi thiết bị hỏng về kho."
                : reason.Trim();

            if (cleanReason.Length > 450)
            {
                cleanReason = cleanReason.Substring(0, 450) + "...";
            }

            var now = DateTime.Now;
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Nếu đang nằm trong phòng học -> rút về kho & ghi lịch sử luân chuyển
                if (equipment.CurrentRoomId.HasValue)
                {
                    _context.TransferHistories.Add(new TransferHistory
                    {
                        EquipmentId = equipment.EquipmentId,
                        FromRoomId = equipment.CurrentRoomId,
                        ToRoomId = null,
                        TransferredBy = userId.Value,
                        TransferDate = now,
                        Reason = $"Thu hồi về kho (Ngừng hoạt động): {cleanReason}"
                    });

                    equipment.CurrentRoomId = null;
                }

                equipment.IsActive = false;
                equipment.UpdatedBy = userId.Value;
                equipment.UpdatedAt = now;

                _context.EquipmentStatusLogs.Add(new EquipmentStatusLog
                {
                    EquipmentId = equipment.EquipmentId,
                    ChangedBy = userId.Value,
                    OldStatus = equipment.Status,
                    NewStatus = equipment.Status,
                    FieldChanged = "IsActive",
                    OldValue = "Đang hoạt động",
                    NewValue = "Ngừng hoạt động",
                    ChangeReason = cleanReason,
                    ChangedAt = now
                });

                // Đóng các sự cố đang mở (nếu có) và thông báo lại cho Giảng viên
                var activeIncidents = await _context.IncidentReports
                    .Where(i => i.EquipmentId == equipment.EquipmentId && (i.Status == "Pending" || i.Status == "InProgress"))
                    .ToListAsync();

                foreach (var incident in activeIncidents)
                {
                    incident.Status = "Resolved";
                    incident.ResolvedAt = now;
                    incident.ResolutionNote = $"Thiết bị đã ngừng hoạt động và thu hồi về kho: {cleanReason}";

                    _context.Notifications.Add(new Notification
                    {
                        RecipientId = incident.ReportedBy,
                        Title = "Sự cố phòng học đã kết thúc",
                        Message = $"Báo cáo sự cố cho thiết bị {equipment.AssetCode} đã đóng do thiết bị ngừng hoạt động và thu hồi về kho.",
                        Type = "IncidentResolved",
                        IsRead = false,
                        SentAt = now,
                        RelatedEntityType = "IncidentReport",
                        RelatedEntityId = incident.IncidentId
                    });
                }

                // Hủy các yêu cầu luân chuyển đang chờ (nếu có)
                var pendingTransfers = await _context.TransferRequests
                    .Where(t => t.EquipmentId == equipment.EquipmentId && t.Status == "Pending")
                    .ToListAsync();

                foreach (var tr in pendingTransfers)
                {
                    tr.Status = "Rejected";
                    tr.ApprovedBy = userId.Value;
                    tr.DecidedAt = now;
                    tr.AdminNote = "Thiết bị đã chuyển sang trạng thái ngừng hoạt động.";
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Đã ngừng hoạt động và đưa thiết bị {equipment.AssetCode} về kho.";
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Thiết bị vừa được cập nhật bởi thao tác khác. Vui lòng tải lại trang và thử lại.";
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Không thể ngừng hoạt động thiết bị do xung đột dữ liệu. Vui lòng thử lại.";
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi ngừng hoạt động thiết bị. Vui lòng thử lại.";
            }

            await NotifyDataChangedAsync();
            return RedirectToAction(nameof(Index), new { expandCategoryId = equipment.CategoryId });
        }

        // POST: Equipments/Reactivate
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Reactivate(int equipmentId)
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var equipment = await _context.Equipments
                .FirstOrDefaultAsync(e => e.EquipmentId == equipmentId);

            if (equipment == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thiết bị.";
                return RedirectToAction(nameof(Index));
            }

            if (equipment.IsActive)
            {
                TempData["ErrorMessage"] = "Thiết bị này đang hoạt động.";
                return RedirectToAction(nameof(Index), new { expandCategoryId = equipment.CategoryId });
            }

            var now = DateTime.Now;
            var oldStatus = equipment.Status;
            equipment.IsActive = true;
            equipment.Status = "InUse";
            equipment.UpdatedBy = userId.Value;
            equipment.UpdatedAt = now;

            _context.EquipmentStatusLogs.Add(new EquipmentStatusLog
            {
                EquipmentId = equipment.EquipmentId,
                ChangedBy = userId.Value,
                OldStatus = oldStatus,
                NewStatus = "InUse",
                FieldChanged = "IsActive",
                OldValue = "Ngừng hoạt động",
                NewValue = "Đang hoạt động",
                ChangeReason = "Kích hoạt lại thiết bị tại kho",
                ChangedAt = now
            });

            try
            {
                await _context.SaveChangesAsync();
                await NotifyDataChangedAsync();

                TempData["SuccessMessage"] = $"Đã kích hoạt lại thiết bị {equipment.AssetCode} (đang lưu kho).";
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Thiết bị vừa được cập nhật bởi thao tác khác. Vui lòng tải lại trang và thử lại.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi kích hoạt lại thiết bị. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Index), new { expandCategoryId = equipment.CategoryId });
        }

        // GET: Equipments/Transfers
        // [LUÂN CHUYỂN - DANH SÁCH THIẾT BỊ] Màn hình Technician chọn thiết bị để đề xuất luân chuyển (chặn trùng đề xuất Pending)
        [HttpGet]
        [Authorize(Roles = "Technician")]
        public async Task<IActionResult> Transfers(string? search, int? categoryId, int? roomId)
        {
            var query = _context.Equipments
                .Include(e => e.Category)
                .Include(e => e.CurrentRoom)
                .Where(e => e.IsActive)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var cleanSearch = search.Trim();
                query = query.Where(e => e.EquipmentName.Contains(cleanSearch) || e.AssetCode.Contains(cleanSearch) || (e.SerialNumber != null && e.SerialNumber.Contains(cleanSearch)));
            }

            if (categoryId.HasValue)
            {
                query = query.Where(e => e.CategoryId == categoryId.Value);
            }

            if (roomId.HasValue)
            {
                query = query.Where(e => e.CurrentRoomId == roomId.Value);
            }

            var equipments = await query
                .OrderBy(e => e.AssetCode)
                .Select(e => new EquipmentListItemViewModel
                {
                    EquipmentId = e.EquipmentId,
                    CategoryId = e.CategoryId,
                    AssetCode = e.AssetCode,
                    EquipmentName = e.EquipmentName,
                    CategoryName = e.Category.CategoryName,
                    RoomDisplayName = e.CurrentRoom != null ? e.CurrentRoom.RoomCode == e.CurrentRoom.Location ? e.CurrentRoom.RoomCode : $"{e.CurrentRoom.RoomCode} - {e.CurrentRoom.Location}" : "Chưa gán / Lưu kho",
                    Status = e.Status,
                    IsActive = e.IsActive,
                    WarrantyExpiry = e.WarrantyExpiry
                })
                .ToListAsync();

            var pendingTransferIds = await _context.TransferRequests
                .Where(t => t.Status == "Pending")
                .Select(t => t.EquipmentId)
                .Distinct()
                .ToListAsync();
            ViewBag.PendingTransferEquipmentIds = new HashSet<int>(pendingTransferIds);

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return PartialView("_TransferTableBody", equipments);
            }

            var model = new EquipmentListViewModel
            {
                Search = search,
                CategoryId = categoryId,
                RoomId = roomId,
                Equipments = equipments,
                Categories = await GetCategorySelectList(),
                Rooms = await GetRoomSelectList()
            };

            return View(model);
        }

        // [LUÂN CHUYỂN - ĐỀ XUẤT (GET)] Mở form đề xuất luân chuyển thiết bị sang phòng khác / kho
        // GET: Equipments/ProposeTransfer/5
        [HttpGet]
        [Authorize(Roles = "Technician,Admin")]
        public async Task<IActionResult> ProposeTransfer(int id)
        {
            var equipment = await _context.Equipments
                .Include(e => e.CurrentRoom)
                .FirstOrDefaultAsync(e => e.EquipmentId == id && e.IsActive);

            if (equipment == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thiết bị hoặc thiết bị đã ngừng hoạt động.";
                return RedirectToAction(nameof(Index));
            }

            if (equipment.Status != "InUse")
            {
                TempData["ErrorMessage"] = $"Thiết bị {equipment.AssetCode} đang ở trạng thái chờ sửa chữa hoặc bảo trì nên không thể luân chuyển. Vui lòng hoàn tất sửa chữa trước.";
                return RedirectToAction(nameof(Transfers));
            }

            if (!User.IsInRole("Admin") && await _context.TransferRequests.AnyAsync(t => t.EquipmentId == id && t.Status == "Pending"))
            {
                TempData["WarningMessage"] = $"Thiết bị {equipment.AssetCode} đang có đề xuất luân chuyển chờ Admin duyệt. Không thể gửi trùng đề xuất.";
                return RedirectToAction(nameof(Transfers));
            }

            var roomsList = await GetTransferTargetRooms(equipment.CurrentRoomId);

            var model = new ProposeTransferViewModel
            {
                EquipmentId = equipment.EquipmentId,
                AssetCode = equipment.AssetCode,
                EquipmentName = equipment.EquipmentName,
                CurrentRoomId = equipment.CurrentRoomId,
                CurrentRoomDisplayName = equipment.CurrentRoom != null
                    ? (equipment.CurrentRoom.RoomCode == equipment.CurrentRoom.Location ? equipment.CurrentRoom.RoomCode : $"{equipment.CurrentRoom.RoomCode} - {equipment.CurrentRoom.Location}")
                    : "Lưu kho (Chưa gán)",
                Rooms = roomsList
            };

            return View(model);
        }

        // [LUÂN CHUYỂN - ĐỀ XUẤT (POST)] Lưu đề xuất luân chuyển vào DB (Admin chuyển thẳng; Technician tạo đơn Pending chờ duyệt)
        // POST: Equipments/ProposeTransfer/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Technician,Admin")]
        public async Task<IActionResult> ProposeTransfer(ProposeTransferViewModel model)
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            if (!ModelState.IsValid)
            {
                model.Rooms = await GetTransferTargetRooms(model.CurrentRoomId);
                return View(model);
            }

            var equipment = await _context.Equipments.FirstOrDefaultAsync(e => e.EquipmentId == model.EquipmentId && e.IsActive);
            if (equipment == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thiết bị hoặc thiết bị đã ngừng hoạt động.";
                return RedirectToAction(nameof(Index));
            }

            if (equipment.Status != "InUse")
            {
                TempData["ErrorMessage"] = $"Thiết bị {equipment.AssetCode} đang ở trạng thái chờ sửa chữa hoặc bảo trì nên không thể luân chuyển. Vui lòng hoàn tất sửa chữa trước.";
                return RedirectToAction(nameof(Transfers));
            }

            if (!User.IsInRole("Admin") && await _context.TransferRequests.AnyAsync(t => t.EquipmentId == model.EquipmentId && t.Status == "Pending"))
            {
                TempData["WarningMessage"] = $"Thiết bị {equipment.AssetCode} đang có đề xuất luân chuyển chờ Admin duyệt. Không thể gửi trùng đề xuất.";
                return RedirectToAction(nameof(Transfers));
            }

            if (equipment.CurrentRoomId == model.ToRoomId)
            {
                ModelState.AddModelError(nameof(model.ToRoomId), "Phòng đích không được trùng với phòng học hiện tại.");
                model.Rooms = await GetTransferTargetRooms(model.CurrentRoomId);
                return View(model);
            }

            if (User.IsInRole("Admin"))
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    var oldRoomId = equipment.CurrentRoomId;
                    equipment.CurrentRoomId = model.ToRoomId;
                    equipment.UpdatedBy = userId.Value;
                    equipment.UpdatedAt = DateTime.Now;

                    _context.TransferHistories.Add(new TransferHistory
                    {
                        EquipmentId = equipment.EquipmentId,
                        FromRoomId = oldRoomId,
                        ToRoomId = model.ToRoomId,
                        TransferredBy = userId.Value,
                        TransferDate = DateTime.Now,
                        Reason = model.Reason.Trim()
                    });

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    await transaction.RollbackAsync();
                    ModelState.AddModelError(string.Empty, "Dữ liệu thiết bị vừa thay đổi bởi thao tác khác. Vui lòng tải lại trang và thử lại.");
                    model.Rooms = await GetTransferTargetRooms(model.CurrentRoomId);
                    return View(model);
                }
                catch (DbUpdateException)
                {
                    await transaction.RollbackAsync();
                    ModelState.AddModelError(string.Empty, "Không thể điều chuyển thiết bị do xung đột dữ liệu. Vui lòng kiểm tra lại.");
                    model.Rooms = await GetTransferTargetRooms(model.CurrentRoomId);
                    return View(model);
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync();
                    ModelState.AddModelError(string.Empty, "Có lỗi xảy ra trong quá trình điều chuyển. Vui lòng thử lại.");
                    model.Rooms = await GetTransferTargetRooms(model.CurrentRoomId);
                    return View(model);
                }

                await NotifyDataChangedAsync();
                TempData["SuccessMessage"] = $"Đã điều chuyển thiết bị {equipment.AssetCode} thành công.";
                return RedirectToAction(nameof(Index), new { expandCategoryId = equipment.CategoryId });
            }

            // Technician: kiểm tra trùng yêu cầu đang Pending
            var hasPendingTransfer = await _context.TransferRequests
                .AnyAsync(r => r.EquipmentId == equipment.EquipmentId && r.Status == "Pending");
            if (hasPendingTransfer)
            {
                ModelState.AddModelError(string.Empty, "Thiết bị này đang có một yêu cầu luân chuyển chờ duyệt.");
                model.Rooms = await GetTransferTargetRooms(model.CurrentRoomId);
                return View(model);
            }

            await using var techTransaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var request = new TransferRequest
                {
                    EquipmentId = equipment.EquipmentId,
                    FromRoomId = equipment.CurrentRoomId,
                    ToRoomId = model.ToRoomId,
                    ProposedBy = userId.Value,
                    Reason = model.Reason.Trim(),
                    Status = "Pending",
                    ProposedAt = DateTime.Now
                };

                _context.TransferRequests.Add(request);
                await _context.SaveChangesAsync();

                var admins = await _context.Users.Where(u => u.IsActive && u.Role == "Admin").ToListAsync();
                var technicianName = User.Identity?.Name ?? "Kỹ thuật viên";
                var title = "Yêu cầu luân chuyển thiết bị mới";
                var message = $"{technicianName} đã đề xuất luân chuyển thiết bị {equipment.AssetCode} sang phòng khác.";

                foreach (var admin in admins)
                {
                    _context.Notifications.Add(new Notification
                    {
                        RecipientId = admin.UserId,
                        Title = title,
                        Message = message,
                        Type = "TransferProposed",
                        IsRead = false,
                        SentAt = DateTime.Now,
                        RelatedEntityType = "TransferRequest",
                        RelatedEntityId = request.RequestId
                    });
                }

                await _context.SaveChangesAsync();
                await techTransaction.CommitAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                await techTransaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, "Dữ liệu thiết bị vừa thay đổi bởi thao tác khác. Vui lòng tải lại trang và thử lại.");
                model.Rooms = await GetTransferTargetRooms(model.CurrentRoomId);
                return View(model);
            }
            catch (DbUpdateException)
            {
                await techTransaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, "Thiết bị này vừa có yêu cầu luân chuyển chờ duyệt hoặc dữ liệu không hợp lệ.");
                model.Rooms = await GetTransferTargetRooms(model.CurrentRoomId);
                return View(model);
            }
            catch (Exception)
            {
                await techTransaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, "Có lỗi xảy ra trong quá trình điều chuyển. Vui lòng thử lại.");
                model.Rooms = await GetTransferTargetRooms(model.CurrentRoomId);
                return View(model);
            }

            await NotifyDataChangedAsync();
            TempData["SuccessMessage"] = $"Đã gửi đề xuất luân chuyển thiết bị {equipment.AssetCode} thành công. Vui lòng chờ Admin phê duyệt.";
            return RedirectToAction(nameof(Index), new { expandCategoryId = equipment.CategoryId });
        }

        // GET: Equipments/TransferRequests
        [HttpGet]
        [Authorize(Roles = "Technician,Admin")]
        public async Task<IActionResult> TransferRequests(string? status)
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var query = _context.TransferRequests
                .Include(r => r.Equipment)
                .Include(r => r.FromRoom)
                .Include(r => r.ToRoom)
                .Include(r => r.ProposedByNavigation)
                .Include(r => r.ApprovedByNavigation)
                .AsQueryable();

            if (User.IsInRole("Technician") && !User.IsInRole("Admin"))
            {
                query = query.Where(r => r.ProposedBy == userId.Value);
            }

            if (!string.IsNullOrEmpty(status))
            {
                query = query.Where(r => r.Status == status);
            }

            var requests = await query
                .OrderByDescending(r => r.ProposedAt)
                .Select(r => new TransferRequestListItemViewModel
                {
                    RequestId = r.RequestId,
                    EquipmentId = r.EquipmentId,
                    AssetCode = r.Equipment.AssetCode,
                    EquipmentName = r.Equipment.EquipmentName,
                    FromRoomDisplayName = r.FromRoom != null ? r.FromRoom.RoomCode == r.FromRoom.Location ? r.FromRoom.RoomCode : $"{r.FromRoom.RoomCode} - {r.FromRoom.Location}" : "Chưa gán / Lưu kho",
                    ToRoomDisplayName = r.ToRoom != null ? r.ToRoom.RoomCode == r.ToRoom.Location ? r.ToRoom.RoomCode : $"{r.ToRoom.RoomCode} - {r.ToRoom.Location}" : "Kho / Chờ xử lý",
                    ProposedBy = r.ProposedByNavigation.FullName,
                    ProposedAt = r.ProposedAt,
                    Reason = r.Reason,
                    Status = r.Status,
                    AdminNote = r.AdminNote,
                    DecidedAt = r.DecidedAt,
                    ApprovedBy = r.ApprovedByNavigation != null ? r.ApprovedByNavigation.FullName : null
                })
                .ToListAsync();

            var model = new TransferRequestListViewModel
            {
                Requests = requests,
                StatusFilter = status
            };

            return View(model);
        }

        // POST: Equipments/ReviewTransferRequest
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ReviewTransferRequest(ReviewTransferRequestViewModel model)
        {
            var userId = GetCurrentUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            var request = await _context.TransferRequests
                .Include(r => r.Equipment)
                .FirstOrDefaultAsync(r => r.RequestId == model.RequestId);

            if (request == null || request.Status != "Pending")
            {
                TempData["ErrorMessage"] = "Yêu cầu không tồn tại hoặc đã được xử lý.";
                return RedirectToAction(nameof(TransferRequests));
            }

            if (model.Action == "Approve")
            {
                if (!request.Equipment.IsActive)
                {
                    TempData["ErrorMessage"] = "Không thể duyệt vì thiết bị đã ngừng hoạt động.";
                    return RedirectToAction(nameof(TransferRequests));
                }

                if (request.Equipment.Status != "InUse")
                {
                    TempData["ErrorMessage"] = $"Không thể duyệt vì thiết bị {request.Equipment.AssetCode} đang chờ sửa chữa hoặc bảo trì. Vui lòng hoàn tất sửa chữa trước.";
                    return RedirectToAction(nameof(TransferRequests));
                }

                await using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    request.Status = "Approved";
                    request.ApprovedBy = userId;
                    request.DecidedAt = DateTime.Now;
                    request.AdminNote = model.AdminNote?.Trim();

                    var oldRoomId = request.Equipment.CurrentRoomId;
                    request.Equipment.CurrentRoomId = request.ToRoomId;
                    request.Equipment.UpdatedBy = userId.Value;
                    request.Equipment.UpdatedAt = DateTime.Now;

                    var transfer = new TransferHistory
                    {
                        EquipmentId = request.EquipmentId,
                        FromRoomId = oldRoomId,
                        ToRoomId = request.ToRoomId,
                        TransferredBy = userId.Value,
                        TransferDate = DateTime.Now,
                        Reason = request.Reason
                    };

                    _context.TransferHistories.Add(transfer);

                    _context.Notifications.Add(new Notification
                    {
                        RecipientId = request.ProposedBy,
                        Title = "Đề xuất luân chuyển được duyệt",
                        Message = $"Đề xuất luân chuyển thiết bị {request.Equipment.AssetCode} của bạn đã được duyệt.",
                        Type = "TransferApproved",
                        IsRead = false,
                        SentAt = DateTime.Now,
                        RelatedEntityType = "TransferRequest",
                        RelatedEntityId = request.RequestId
                    });

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    await NotifyDataChangedAsync();

                    TempData["SuccessMessage"] = "Đã duyệt yêu cầu luân chuyển thành công.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    await transaction.RollbackAsync();
                    TempData["ErrorMessage"] = "Yêu cầu hoặc thiết bị vừa bị cập nhật bởi thao tác khác. Vui lòng tải lại trang.";
                }
                catch (DbUpdateException)
                {
                    await transaction.RollbackAsync();
                    TempData["ErrorMessage"] = "Không thể duyệt yêu cầu luân chuyển do xung đột dữ liệu. Vui lòng kiểm tra lại.";
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync();
                    TempData["ErrorMessage"] = "Có lỗi xảy ra khi duyệt yêu cầu.";
                }
            }
            else if (model.Action == "Reject")
            {
                request.Status = "Rejected";
                request.ApprovedBy = userId;
                request.DecidedAt = DateTime.Now;
                request.AdminNote = model.AdminNote?.Trim();

                _context.Notifications.Add(new Notification
                {
                    RecipientId = request.ProposedBy,
                    Title = "Đề xuất luân chuyển bị từ chối",
                    Message = $"Đề xuất luân chuyển thiết bị {request.Equipment.AssetCode} của bạn đã bị từ chối.",
                    Type = "TransferRejected",
                    IsRead = false,
                    SentAt = DateTime.Now,
                    RelatedEntityType = "TransferRequest",
                    RelatedEntityId = request.RequestId
                });

                try
                {
                    await _context.SaveChangesAsync();
                    await NotifyDataChangedAsync();
                    TempData["ErrorMessage"] = "Đã từ chối yêu cầu luân chuyển.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    TempData["ErrorMessage"] = "Yêu cầu luân chuyển vừa được xử lý bởi thao tác khác. Vui lòng tải lại trang.";
                }
                catch (DbUpdateException)
                {
                    TempData["ErrorMessage"] = "Có lỗi xảy ra khi từ chối yêu cầu luân chuyển.";
                }
            }

            return RedirectToAction(nameof(TransferRequests));
        }

        private async Task<List<SelectListItem>> GetTransferTargetRooms(int? currentRoomId)
        {
            var roomsList = await _context.Rooms
                .Where(r => r.IsActive && r.RoomId != currentRoomId)
                .OrderBy(r => r.RoomCode)
                .Select(r => new SelectListItem
                {
                    Value = r.RoomId.ToString(),
                    Text = r.RoomCode == r.Location ? r.RoomCode : $"{r.RoomCode} - {r.Location}"
                })
                .ToListAsync();

            if (currentRoomId != null)
            {
                roomsList.Insert(0, new SelectListItem { Value = "", Text = "Kho / Chờ xử lý (Không chọn phòng đích)" });
            }

            return roomsList;
        }

        private static List<SelectListItem> GetEditableStatusList()
        {
            return new List<SelectListItem>
            {
                new() { Value = "InUse", Text = "Đang sử dụng" },
                new() { Value = "PendingRepair", Text = "Chờ sửa chữa" }
            };
        }

        private async Task<List<SelectListItem>> GetCategorySelectList()
        {
            return await _context.EquipmentCategories
                .OrderBy(c => c.CategoryName)
                .Select(c => new SelectListItem { Value = c.CategoryId.ToString(), Text = c.CategoryName })
                .ToListAsync();
        }

        private async Task<List<SelectListItem>> GetRoomSelectList()
        {
            return await _context.Rooms
                .Where(r => r.IsActive)
                .OrderBy(r => r.RoomCode)
                .Select(r => new SelectListItem { Value = r.RoomId.ToString(), Text = $"{r.RoomCode} - {r.Location}" })
                .ToListAsync();
        }

        private int? GetCurrentUserId()
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(userIdValue, out var userId) ? userId : null;
        }
    }
}
