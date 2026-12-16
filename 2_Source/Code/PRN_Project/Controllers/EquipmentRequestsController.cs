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
using PRN_Project.Hubs;
using PRN_Project.Models;

namespace PRN_Project.Controllers
{
    [Authorize(Roles = "Lecturer,Admin")]
    public class EquipmentRequestsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IHubContext<CemsHub>? _hubContext;

        public EquipmentRequestsController(AppDbContext context, IHubContext<CemsHub>? hubContext = null)
        {
            _context = context;
            _hubContext = hubContext;
        }

        private Task NotifyDataChangedAsync() =>
            _hubContext != null ? _hubContext.Clients.All.SendAsync("DataChanged") : Task.CompletedTask;

        // GET: EquipmentRequests
        [HttpGet]
        public async Task<IActionResult> Index(string? search, int? roomId, int? categoryId, string? status, string? sortBy = null, string? sortDir = null, int page = 1)
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var query = _context.EquipmentRequests
                .AsNoTracking()
                .Include(r => r.Room)
                .Include(r => r.Category)
                .Include(r => r.RequestedByNavigation)
                .Include(r => r.ApprovedByNavigation)
                .Include(r => r.AssignedToNavigation)
                .AsQueryable();

            if (User.IsInRole("Lecturer"))
            {
                query = query.Where(r => r.RequestedBy == userId.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var cleanSearch = search.Trim();
                query = query.Where(r =>
                    r.Room.RoomCode.Contains(cleanSearch) ||
                    r.Room.RoomName.Contains(cleanSearch) ||
                    r.Category.CategoryName.Contains(cleanSearch) ||
                    r.Reason.Contains(cleanSearch) ||
                    r.RequestedByNavigation.FullName.Contains(cleanSearch));
            }

            if (roomId.HasValue)
            {
                query = query.Where(r => r.RoomId == roomId.Value);
            }

            if (categoryId.HasValue)
            {
                query = query.Where(r => r.CategoryId == categoryId.Value);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(r => r.Status == status);
            }

            int pageSize = 10;
            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
            if (page > totalPages && totalPages > 0) page = totalPages;
            if (page < 1) page = 1;

            var eligibleCategoryRooms = await _context.Equipments
                .AsNoTracking()
                .Where(e => e.IsActive
                            && e.Status == "InUse"
                            && !_context.IncidentReports.Any(i => i.EquipmentId == e.EquipmentId && (i.Status == "Pending" || i.Status == "InProgress")))
                .Select(e => new { e.CategoryId, e.CurrentRoomId })
                .ToListAsync();

            var normalizedSortBy = sortBy?.Trim().ToLowerInvariant();
            var normalizedSortDir = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";
            bool isDesc = normalizedSortDir == "desc";

            query = normalizedSortBy switch
            {
                "requestid" or "id" => isDesc ? query.OrderByDescending(r => r.RequestId) : query.OrderBy(r => r.RequestId),
                "room" => isDesc ? query.OrderByDescending(r => r.Room.RoomCode).ThenByDescending(r => r.RequestedAt) : query.OrderBy(r => r.Room.RoomCode).ThenByDescending(r => r.RequestedAt),
                "category" => isDesc ? query.OrderByDescending(r => r.Category.CategoryName).ThenByDescending(r => r.RequestedAt) : query.OrderBy(r => r.Category.CategoryName).ThenByDescending(r => r.RequestedAt),
                "quantity" => isDesc ? query.OrderByDescending(r => r.Quantity).ThenByDescending(r => r.RequestedAt) : query.OrderBy(r => r.Quantity).ThenByDescending(r => r.RequestedAt),
                "status" => isDesc ? query.OrderByDescending(r => r.Status).ThenByDescending(r => r.RequestedAt) : query.OrderBy(r => r.Status).ThenByDescending(r => r.RequestedAt),
                "requester" => isDesc ? query.OrderByDescending(r => r.RequestedByNavigation.FullName).ThenByDescending(r => r.RequestedAt) : query.OrderBy(r => r.RequestedByNavigation.FullName).ThenByDescending(r => r.RequestedAt),
                "requestedat" => isDesc ? query.OrderByDescending(r => r.RequestedAt) : query.OrderBy(r => r.RequestedAt),
                _ => query
                    .OrderBy(r =>
                        r.Status == "Pending" ? 1 :
                        r.Status == "Completed" ? 2 : 3)
                    .ThenByDescending(r => r.RequestedAt)
            };

            var rawRequests = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var requests = rawRequests.Select(r => new EquipmentRequestItemViewModel
            {
                RequestId = r.RequestId,
                RoomId = r.RoomId,
                RoomDisplayName = r.Room.RoomCode == r.Room.Location || string.IsNullOrEmpty(r.Room.Location)
                    ? r.Room.RoomCode
                    : $"{r.Room.RoomCode} - {r.Room.Location}",
                CategoryId = r.CategoryId,
                CategoryName = r.Category.CategoryName,
                RequestedBy = r.RequestedBy,
                RequestedByName = r.RequestedByNavigation.FullName,
                ApprovedByName = r.ApprovedByNavigation?.FullName,
                AssignedTo = r.AssignedTo,
                AssignedToName = r.AssignedToNavigation?.FullName,
                Quantity = r.Quantity,
                Reason = r.Reason,
                Status = r.Status,
                RequestedAt = r.RequestedAt,
                DecidedAt = r.DecidedAt,
                CompletedAt = r.CompletedAt,
                AdminNote = r.AdminNote,
                HandoverNote = r.HandoverNote,
                AvailableStockCount = eligibleCategoryRooms.Count(e => e.CategoryId == r.CategoryId && e.CurrentRoomId == null),
                AvailableTransferCount = eligibleCategoryRooms.Count(e => e.CategoryId == r.CategoryId && e.CurrentRoomId != null && e.CurrentRoomId != r.RoomId)
            }).ToList();

            var roomsQuery = User.IsInRole("Lecturer")
                ? _context.Rooms.Where(r => r.IsActive && r.LecturerRooms.Any(lr => lr.UserId == userId.Value))
                : _context.Rooms.Where(r => r.IsActive);

            var model = new EquipmentRequestListViewModel
            {
                Search = search,
                RoomId = roomId,
                CategoryId = categoryId,
                Status = status,
                SortBy = sortBy,
                SortDir = sortDir,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalItems = totalItems,
                Requests = requests,
                Rooms = await roomsQuery
                    .OrderBy(r => r.RoomCode)
                    .Select(r => new SelectListItem
                    {
                        Value = r.RoomId.ToString(),
                        Text = string.IsNullOrEmpty(r.Location) ? r.RoomCode : $"{r.RoomCode} - {r.Location}"
                    })
                    .ToListAsync(),
                Categories = await _context.EquipmentCategories
                    .OrderBy(c => c.CategoryName)
                    .Select(c => new SelectListItem { Value = c.CategoryId.ToString(), Text = c.CategoryName })
                    .ToListAsync(),
                Statuses = new List<SelectListItem>
                {
                    new() { Value = "Pending", Text = "Chờ duyệt" },
                    new() { Value = "Completed", Text = "Đã cấp phát" },
                    new() { Value = "Rejected", Text = "Đã từ chối" }
                }
            };

            if (User.IsInRole("Admin"))
            {
                model.AvailableEquipments = await _context.Equipments
                    .AsNoTracking()
                    .Include(e => e.Category)
                    .Include(e => e.CurrentRoom)
                    .Where(e => e.IsActive
                                && e.Status == "InUse"
                                && !_context.IncidentReports.Any(i => i.EquipmentId == e.EquipmentId && (i.Status == "Pending" || i.Status == "InProgress")))
                    .OrderBy(e => e.CurrentRoomId == null ? 0 : 1)
                    .ThenBy(e => e.CurrentRoom != null ? e.CurrentRoom.RoomCode : string.Empty)
                    .ThenBy(e => e.AssetCode)
                    .Select(e => new AvailableEquipmentOptionViewModel
                    {
                        EquipmentId = e.EquipmentId,
                        CategoryId = e.CategoryId,
                        AssetCode = e.AssetCode,
                        EquipmentName = e.EquipmentName,
                        CategoryName = e.Category.CategoryName,
                        CurrentRoomId = e.CurrentRoomId,
                        CurrentRoomDisplayName = e.CurrentRoom != null ? e.CurrentRoom.RoomCode : "Lưu kho"
                    })
                    .ToListAsync();
            }

            return View(model);
        }

        // GET: EquipmentRequests/Create
        [HttpGet]
        [Authorize(Roles = "Lecturer")]
        public async Task<IActionResult> Create(int? roomId)
        {
            var userId = GetCurrentUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            var model = new CreateEquipmentRequestViewModel
            {
                RoomId = roomId ?? 0,
                Rooms = await GetLecturerRoomSelectList(userId.Value),
                Categories = await GetCategorySelectList()
            };

            return View(model);
        }

        // POST: EquipmentRequests/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Lecturer")]
        public async Task<IActionResult> Create(CreateEquipmentRequestViewModel model, string? returnToRoom)
        {
            var userId = GetCurrentUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            var isAssignedRoom = await _context.LecturerRooms
                .AnyAsync(lr => lr.UserId == userId.Value && lr.RoomId == model.RoomId && lr.Room.IsActive);

            if (!isAssignedRoom)
            {
                ModelState.AddModelError(nameof(model.RoomId), "Bạn chỉ có thể gửi yêu cầu cho các phòng đang phụ trách.");
            }

            if (!ModelState.IsValid)
            {
                if (!string.IsNullOrEmpty(returnToRoom))
                {
                    TempData["ErrorMessage"] = "Vui lòng điền đầy đủ thông tin hợp lệ cho yêu cầu thiết bị.";
                    return RedirectToAction("Index", "LecturerRooms", new { roomId = model.RoomId });
                }

                model.Rooms = await GetLecturerRoomSelectList(userId.Value);
                model.Categories = await GetCategorySelectList();
                return View(model);
            }

            var room = await _context.Rooms.FindAsync(model.RoomId);
            var category = await _context.EquipmentCategories.FindAsync(model.CategoryId);

            if (room == null || category == null)
            {
                TempData["ErrorMessage"] = "Phòng học hoặc loại thiết bị không hợp lệ.";
                return RedirectToAction(nameof(Index));
            }

            // Chặn gửi trùng: phòng này đã có yêu cầu cùng loại thiết bị đang chờ duyệt
            var duplicate = await _context.EquipmentRequests
                .FirstOrDefaultAsync(r => r.RoomId == model.RoomId && r.CategoryId == model.CategoryId && r.Status == "Pending");
            if (duplicate != null)
            {
                TempData["ErrorMessage"] = $"Phòng {room.RoomCode} đã có yêu cầu {category.CategoryName} đang chờ duyệt (#REQ-{duplicate.RequestId}). Vui lòng chỉnh sửa yêu cầu cũ thay vì gửi mới.";
                if (!string.IsNullOrEmpty(returnToRoom))
                {
                    return RedirectToAction("Index", "LecturerRooms", new { roomId = model.RoomId });
                }
                return RedirectToAction(nameof(Index));
            }

            var now = DateTime.Now;
            var request = new EquipmentRequest
            {
                RoomId = model.RoomId,
                CategoryId = model.CategoryId,
                RequestedBy = userId.Value,
                Quantity = model.Quantity,
                Reason = model.Reason.Trim(),
                Status = "Pending",
                RequestedAt = now
            };

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                _context.EquipmentRequests.Add(request);
                await _context.SaveChangesAsync();

                var admins = await _context.Users
                    .Where(u => u.IsActive && u.Role == "Admin")
                    .Select(u => u.UserId)
                    .ToListAsync();

                var lecturerName = User.Identity?.Name ?? "Giảng viên";
                foreach (var adminId in admins)
                {
                    _context.Notifications.Add(new Notification
                    {
                        RecipientId = adminId,
                        Title = "Yêu cầu bổ sung thiết bị mới",
                        Message = $"{lecturerName} yêu cầu {request.Quantity} {category.CategoryName} cho phòng {room.RoomCode}.",
                        Type = "EquipmentRequested",
                        IsRead = false,
                        SentAt = now,
                        RelatedEntityType = "EquipmentRequest",
                        RelatedEntityId = request.RequestId
                    });
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                await NotifyDataChangedAsync();
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi gửi yêu cầu thiết bị. Vui lòng thử lại.";
                if (!string.IsNullOrEmpty(returnToRoom))
                {
                    return RedirectToAction("Index", "LecturerRooms", new { roomId = model.RoomId });
                }
                model.Rooms = await GetLecturerRoomSelectList(userId.Value);
                model.Categories = await GetCategorySelectList();
                return View(model);
            }

            TempData["SuccessMessage"] = $"Đã gửi yêu cầu bổ sung {request.Quantity} {category.CategoryName} cho phòng {room.RoomCode}.";
            if (!string.IsNullOrEmpty(returnToRoom))
            {
                return RedirectToAction("Index", "LecturerRooms", new { roomId = model.RoomId });
            }
            return RedirectToAction(nameof(Index));
        }

        // GET: EquipmentRequests/Edit/5
        [HttpGet]
        [Authorize(Roles = "Lecturer")]
        public async Task<IActionResult> Edit(int id)
        {
            var userId = GetCurrentUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            var request = await _context.EquipmentRequests
                .FirstOrDefaultAsync(r => r.RequestId == id && r.RequestedBy == userId.Value);

            if (request == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy yêu cầu hoặc bạn không có quyền chỉnh sửa.";
                return RedirectToAction(nameof(Index));
            }

            if (request.Status != "Pending")
            {
                TempData["ErrorMessage"] = "Chỉ có thể chỉnh sửa yêu cầu khi đang ở trạng thái Chờ duyệt.";
                return RedirectToAction(nameof(Index));
            }

            var model = new EditEquipmentRequestViewModel
            {
                RequestId = request.RequestId,
                RoomId = request.RoomId,
                CategoryId = request.CategoryId,
                Quantity = request.Quantity,
                Reason = request.Reason,
                Rooms = await GetLecturerRoomSelectList(userId.Value),
                Categories = await GetCategorySelectList()
            };

            return View(model);
        }

        // POST: EquipmentRequests/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Lecturer")]
        public async Task<IActionResult> Edit(int id, EditEquipmentRequestViewModel model)
        {
            var userId = GetCurrentUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            if (id != model.RequestId)
            {
                return NotFound();
            }

            var request = await _context.EquipmentRequests
                .FirstOrDefaultAsync(r => r.RequestId == id && r.RequestedBy == userId.Value);

            if (request == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy yêu cầu hoặc bạn không có quyền chỉnh sửa.";
                return RedirectToAction(nameof(Index));
            }

            if (request.Status != "Pending")
            {
                TempData["ErrorMessage"] = "Yêu cầu đã được xử lý, không thể chỉnh sửa.";
                return RedirectToAction(nameof(Index));
            }

            var isAssignedRoom = await _context.LecturerRooms
                .AnyAsync(lr => lr.UserId == userId.Value && lr.RoomId == model.RoomId && lr.Room.IsActive);

            if (!isAssignedRoom)
            {
                ModelState.AddModelError(nameof(model.RoomId), "Bạn chỉ có thể chọn phòng mình đang phụ trách.");
            }

            if (!ModelState.IsValid)
            {
                model.Rooms = await GetLecturerRoomSelectList(userId.Value);
                model.Categories = await GetCategorySelectList();
                return View(model);
            }

            // Chặn sửa thành yêu cầu trùng với một yêu cầu khác đang chờ duyệt
            var duplicateExists = await _context.EquipmentRequests
                .AnyAsync(r => r.RequestId != request.RequestId && r.RoomId == model.RoomId && r.CategoryId == model.CategoryId && r.Status == "Pending");
            if (duplicateExists)
            {
                ModelState.AddModelError(nameof(model.CategoryId), "Phòng này đã có một yêu cầu khác cùng loại thiết bị đang chờ duyệt.");
                model.Rooms = await GetLecturerRoomSelectList(userId.Value);
                model.Categories = await GetCategorySelectList();
                return View(model);
            }

            request.RoomId = model.RoomId;
            request.CategoryId = model.CategoryId;
            request.Quantity = model.Quantity;
            request.Reason = model.Reason.Trim();

            try
            {
                await _context.SaveChangesAsync();
                await NotifyDataChangedAsync();
                TempData["SuccessMessage"] = $"Đã cập nhật yêu cầu #REQ-{request.RequestId} thành công.";
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Yêu cầu này vừa được Admin xử lý hoặc cập nhật bởi thao tác khác.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] = "Không thể cập nhật yêu cầu do dữ liệu không hợp lệ hoặc xung đột.";
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: EquipmentRequests/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Lecturer")]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = GetCurrentUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            var request = await _context.EquipmentRequests
                .FirstOrDefaultAsync(r => r.RequestId == id && r.RequestedBy == userId.Value);

            if (request == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy yêu cầu hoặc bạn không có quyền xóa.";
                return RedirectToAction(nameof(Index));
            }

            if (request.Status != "Pending")
            {
                TempData["ErrorMessage"] = "Yêu cầu đã được tiếp nhận hoặc xử lý, không thể xóa.";
                return RedirectToAction(nameof(Index));
            }

            var relatedNotifs = await _context.Notifications
                .Where(n => n.RelatedEntityType == "EquipmentRequest" && n.RelatedEntityId == request.RequestId)
                .ToListAsync();

            if (relatedNotifs.Any())
            {
                _context.Notifications.RemoveRange(relatedNotifs);
            }

            _context.EquipmentRequests.Remove(request);
            try
            {
                await _context.SaveChangesAsync();
                await NotifyDataChangedAsync();
                TempData["SuccessMessage"] = $"Đã xóa yêu cầu #REQ-{id} thành công.";
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Yêu cầu vừa được xử lý hoặc xóa bởi thao tác khác.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] = "Không thể xóa yêu cầu lúc này. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: EquipmentRequests/Reject
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Reject(int requestId, string? adminNote)
        {
            var userId = GetCurrentUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            if (string.IsNullOrWhiteSpace(adminNote))
            {
                TempData["ErrorMessage"] = "Vui lòng nhập lý do từ chối yêu cầu.";
                return RedirectToAction(nameof(Index));
            }

            var request = await _context.EquipmentRequests
                .Include(r => r.Room)
                .Include(r => r.Category)
                .FirstOrDefaultAsync(r => r.RequestId == requestId);

            if (request == null || request.Status != "Pending")
            {
                TempData["ErrorMessage"] = "Yêu cầu không tồn tại hoặc đã được xử lý trước đó.";
                return RedirectToAction(nameof(Index));
            }

            var now = DateTime.Now;
            request.Status = "Rejected";
            request.ApprovedBy = userId.Value;
            request.DecidedAt = now;
            request.AdminNote = adminNote.Trim();

            _context.Notifications.Add(new Notification
            {
                RecipientId = request.RequestedBy,
                Title = "Yêu cầu thiết bị bị từ chối",
                Message = $"Yêu cầu {request.Quantity} {request.Category.CategoryName} cho phòng {request.Room.RoomCode} đã bị từ chối: {request.AdminNote}",
                Type = "EquipmentRequestRejected",
                IsRead = false,
                SentAt = now,
                RelatedEntityType = "EquipmentRequest",
                RelatedEntityId = request.RequestId
            });

            try
            {
                await _context.SaveChangesAsync();
                await NotifyDataChangedAsync();
                TempData["SuccessMessage"] = $"Đã từ chối yêu cầu #REQ-{request.RequestId}.";
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Yêu cầu vừa được xử lý hoặc cập nhật bởi thao tác khác. Vui lòng tải lại trang.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi từ chối yêu cầu. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: EquipmentRequests/Approve (Admin duyệt & cấp phát từ Kho hoặc điều chuyển từ phòng khác)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Approve(int requestId, List<int> equipmentIds, string? adminNote)
        {
            var userId = GetCurrentUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            var request = await _context.EquipmentRequests
                .Include(r => r.Room)
                .Include(r => r.Category)
                .FirstOrDefaultAsync(r => r.RequestId == requestId);

            if (request == null || request.Status != "Pending")
            {
                TempData["ErrorMessage"] = "Yêu cầu không tồn tại hoặc đã được xử lý trước đó.";
                return RedirectToAction(nameof(Index));
            }

            if (!request.Room.IsActive)
            {
                TempData["ErrorMessage"] = "Phòng học này đang tạm ngưng hoạt động, không thể cấp phát thiết bị.";
                return RedirectToAction(nameof(Index));
            }

            equipmentIds = equipmentIds?.Distinct().ToList() ?? new List<int>();
            if (equipmentIds.Count < 1)
            {
                TempData["ErrorMessage"] = "Vui lòng chọn ít nhất một thiết bị khả dụng để cấp phát hoặc điều chuyển.";
                return RedirectToAction(nameof(Index));
            }

            if (equipmentIds.Count > request.Quantity)
            {
                TempData["ErrorMessage"] = $"Số lượng thiết bị được chọn ({equipmentIds.Count}) không được vượt quá số lượng yêu cầu ({request.Quantity}).";
                return RedirectToAction(nameof(Index));
            }

            var now = DateTime.Now;
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var selectedEquipments = await _context.Equipments
                    .Include(e => e.CurrentRoom)
                    .Where(e => equipmentIds.Contains(e.EquipmentId)
                                && e.IsActive
                                && e.Status == "InUse"
                                && e.CategoryId == request.CategoryId
                                && (e.CurrentRoomId == null || e.CurrentRoomId != request.RoomId)
                                && !_context.IncidentReports.Any(i => i.EquipmentId == e.EquipmentId && (i.Status == "Pending" || i.Status == "InProgress")))
                    .ToListAsync();

                if (selectedEquipments.Count != equipmentIds.Count)
                {
                    await transaction.RollbackAsync();
                    TempData["ErrorMessage"] = "Một hoặc nhiều thiết bị được chọn không còn hợp lệ/khả dụng. Giao dịch đã được hoàn tác, vui lòng kiểm tra lại.";
                    return RedirectToAction(nameof(Index));
                }

                var assetCodes = string.Join(", ", selectedEquipments.Select(e => e.AssetCode));
                var transferredFromRooms = new List<(int RoomId, string RoomCode, string AssetCode)>();

                foreach (var equipment in selectedEquipments)
                {
                    var oldRoomId = equipment.CurrentRoomId;
                    var oldRoomCode = equipment.CurrentRoom?.RoomCode;

                    equipment.CurrentRoomId = request.RoomId;
                    equipment.UpdatedBy = userId.Value;
                    equipment.UpdatedAt = now;

                    var transferReason = oldRoomId == null
                        ? $"Cấp phát từ kho vào phòng {request.Room.RoomCode} theo yêu cầu #REQ-{request.RequestId}."
                        : $"Điều chuyển từ phòng {oldRoomCode} sang phòng {request.Room.RoomCode} theo yêu cầu #REQ-{request.RequestId}.";

                    _context.TransferHistories.Add(new TransferHistory
                    {
                        EquipmentId = equipment.EquipmentId,
                        FromRoomId = oldRoomId,
                        ToRoomId = request.RoomId,
                        TransferredBy = userId.Value,
                        TransferDate = now,
                        Reason = transferReason
                    });

                    if (oldRoomId.HasValue && !string.IsNullOrEmpty(oldRoomCode))
                    {
                        transferredFromRooms.Add((oldRoomId.Value, oldRoomCode, equipment.AssetCode));
                    }
                }

                var pendingTransfers = await _context.TransferRequests
                    .Where(t => equipmentIds.Contains(t.EquipmentId) && t.Status == "Pending")
                    .ToListAsync();

                foreach (var tr in pendingTransfers)
                {
                    tr.Status = "Rejected";
                    tr.ApprovedBy = userId.Value;
                    tr.DecidedAt = now;
                    tr.AdminNote = $"Thiết bị đã được Admin cấp phát/điều chuyển trực tiếp vào phòng {request.Room.RoomCode} theo yêu cầu #REQ-{request.RequestId}.";

                    _context.Notifications.Add(new Notification
                    {
                        RecipientId = tr.ProposedBy,
                        Title = "Đề xuất luân chuyển bị từ chối tự động",
                        Message = $"Đề xuất luân chuyển #TR-{tr.RequestId} đã bị từ chối vì thiết bị đã được Admin cấp phát/điều chuyển trực tiếp vào phòng {request.Room.RoomCode} theo yêu cầu #REQ-{request.RequestId}.",
                        Type = "TransferRejected",
                        IsRead = false,
                        SentAt = now,
                        RelatedEntityType = "TransferRequest",
                        RelatedEntityId = tr.RequestId
                    });
                }

                var trimmedAdminNote = string.IsNullOrWhiteSpace(adminNote)
                    ? "Admin đã duyệt và cấp phát/điều chuyển thiết bị vào phòng."
                    : adminNote.Trim();
                if (trimmedAdminNote.Length > 500)
                {
                    trimmedAdminNote = trimmedAdminNote.Substring(0, 500);
                }

                // Ghi rõ số lượng đã cấp / số lượng yêu cầu (trường hợp cấp thiếu)
                var quantityText = $"{selectedEquipments.Count}/{request.Quantity}";
                var isPartial = selectedEquipments.Count < request.Quantity;

                var handoverNoteText = $"Đã cấp {quantityText} thiết bị: {assetCodes}";
                if (handoverNoteText.Length > 500)
                {
                    handoverNoteText = handoverNoteText.Substring(0, 497) + "...";
                }

                request.Status = "Completed";
                request.ApprovedBy = userId.Value;
                request.AssignedTo = null;
                request.DecidedAt = now;
                request.CompletedAt = now;
                request.AdminNote = trimmedAdminNote;
                request.HandoverNote = handoverNoteText;

                _context.Notifications.Add(new Notification
                {
                    RecipientId = request.RequestedBy,
                    Title = isPartial ? "Yêu cầu thiết bị được cấp một phần" : "Yêu cầu thiết bị đã được cấp phát",
                    Message = isPartial
                        ? $"Phòng {request.Room.RoomCode} được cấp {quantityText} thiết bị ({assetCodes}) theo yêu cầu #REQ-{request.RequestId}. Nếu vẫn còn thiếu, vui lòng gửi yêu cầu mới."
                        : $"Phòng {request.Room.RoomCode} đã được cấp đủ {quantityText} thiết bị ({assetCodes}) theo yêu cầu #REQ-{request.RequestId}.",
                    Type = "EquipmentRequestCompleted",
                    IsRead = false,
                    SentAt = now,
                    RelatedEntityType = "EquipmentRequest",
                    RelatedEntityId = request.RequestId
                });

                if (transferredFromRooms.Any())
                {
                    var sourceRoomGroups = transferredFromRooms
                        .GroupBy(x => new { x.RoomId, x.RoomCode })
                        .ToList();
                    var sourceRoomIds = sourceRoomGroups.Select(g => g.Key.RoomId).ToList();

                    var sourceLecturersByRoom = await _context.LecturerRooms
                        .AsNoTracking()
                        .Where(lr => sourceRoomIds.Contains(lr.RoomId) && lr.User.IsActive)
                        .Select(lr => new { lr.RoomId, lr.UserId })
                        .ToListAsync();

                    foreach (var group in sourceRoomGroups)
                    {
                        var movedAssetCodes = string.Join(", ", group.Select(x => x.AssetCode));
                        var recipientIds = sourceLecturersByRoom
                            .Where(x => x.RoomId == group.Key.RoomId)
                            .Select(x => x.UserId)
                            .Distinct()
                            .ToList();

                        foreach (var lecturerId in recipientIds)
                        {
                            _context.Notifications.Add(new Notification
                            {
                                RecipientId = lecturerId,
                                Title = $"Điều chuyển thiết bị từ phòng {group.Key.RoomCode}",
                                Message = $"Thiết bị ({movedAssetCodes}) đã được Admin điều chuyển từ phòng {group.Key.RoomCode} sang phòng {request.Room.RoomCode} theo yêu cầu #REQ-{request.RequestId}.",
                                Type = "TransferApproved",
                                IsRead = false,
                                SentAt = now,
                                RelatedEntityType = "LecturerRoom",
                                RelatedEntityId = group.Key.RoomId
                            });
                        }
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                await NotifyDataChangedAsync();

                TempData["SuccessMessage"] = $"Đã cấp phát/điều chuyển {selectedEquipments.Count} thiết bị ({assetCodes}) vào phòng {request.Room.RoomCode} cho yêu cầu #REQ-{request.RequestId}.";
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Yêu cầu hoặc một số thiết bị được chọn vừa thay đổi bởi thao tác khác. Giao dịch đã hoàn tác, vui lòng kiểm tra lại.";
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Không thể hoàn tất cấp phát do xung đột dữ liệu. Giao dịch đã hoàn tác, vui lòng kiểm tra lại.";
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi duyệt và cấp phát thiết bị. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task<List<SelectListItem>> GetLecturerRoomSelectList(int userId)
        {
            return await _context.Rooms
                .AsNoTracking()
                .Where(r => r.IsActive && r.LecturerRooms.Any(lr => lr.UserId == userId))
                .OrderBy(r => r.RoomCode)
                .Select(r => new SelectListItem
                {
                    Value = r.RoomId.ToString(),
                    Text = string.IsNullOrEmpty(r.Location) ? r.RoomCode : $"{r.RoomCode} - {r.Location}"
                })
                .ToListAsync();
        }

        private async Task<List<SelectListItem>> GetCategorySelectList()
        {
            return await _context.EquipmentCategories
                .AsNoTracking()
                .OrderBy(c => c.CategoryName)
                .Select(c => new SelectListItem
                {
                    Value = c.CategoryId.ToString(),
                    Text = c.CategoryName
                })
                .ToListAsync();
        }

        private int? GetCurrentUserId()
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(userIdValue, out var userId) ? userId : null;
        }
    }
}
