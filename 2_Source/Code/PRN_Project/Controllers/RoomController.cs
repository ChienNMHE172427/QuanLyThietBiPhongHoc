using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using PRN_Project.Helpers;
using PRN_Project.Hubs;
using PRN_Project.Models;

namespace PRN_Project.Controllers
{
    [Authorize(Roles = "Admin")]
    public class RoomController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IHubContext<CemsHub>? _hubContext;

        public RoomController(AppDbContext context, IHubContext<CemsHub>? hubContext = null)
        {
            _context = context;
            _hubContext = hubContext;
        }

        private Task NotifyDataChangedAsync() =>
            _hubContext != null ? _hubContext.Clients.All.SendAsync("DataChanged") : Task.CompletedTask;

        public async Task<IActionResult> Index(string? searchTerm = null, string? statusFilter = null, string? typeFilter = null, string? sortBy = null, string? sortDir = null, int page = 1)
        {
            var query = _context.Rooms.AsQueryable();

            if (!string.IsNullOrEmpty(searchTerm))
            {
                query = query.Where(r => r.RoomCode.Contains(searchTerm) || (r.Location != null && r.Location.Contains(searchTerm)));
            }

            if (!string.IsNullOrEmpty(statusFilter))
            {
                bool isActive = statusFilter == "Active";
                query = query.Where(r => r.IsActive == isActive);
            }

            if (!string.IsNullOrEmpty(typeFilter))
            {
                query = query.Where(r => r.RoomType == typeFilter);
            }

            var normalizedSortBy = sortBy?.Trim().ToLowerInvariant();
            var normalizedSortDir = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";
            bool isDesc = normalizedSortDir == "desc";

            query = normalizedSortBy switch
            {
                "roomtype" => isDesc ? query.OrderByDescending(r => r.RoomType).ThenBy(r => r.RoomCode) : query.OrderBy(r => r.RoomType).ThenBy(r => r.RoomCode),
                "location" => isDesc ? query.OrderByDescending(r => r.Location).ThenBy(r => r.RoomCode) : query.OrderBy(r => r.Location).ThenBy(r => r.RoomCode),
                "capacity" => isDesc ? query.OrderByDescending(r => r.Capacity).ThenBy(r => r.RoomCode) : query.OrderBy(r => r.Capacity).ThenBy(r => r.RoomCode),
                "status" or "isactive" => isDesc ? query.OrderByDescending(r => r.IsActive).ThenBy(r => r.RoomCode) : query.OrderBy(r => r.IsActive).ThenBy(r => r.RoomCode),
                _ => isDesc ? query.OrderByDescending(r => r.RoomCode) : query.OrderBy(r => r.RoomCode)
            };

            int pageSize = 10;
            var totalItems = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
            page = Math.Max(1, Math.Min(page, totalPages > 0 ? totalPages : 1));

            var rooms = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.SortBy = sortBy;
            ViewBag.SortDir = sortDir;

            var viewModel = new RoomListViewModel
            {
                Rooms = rooms,
                SearchTerm = searchTerm ?? string.Empty,
                StatusFilter = statusFilter ?? string.Empty,
                TypeFilter = typeFilter ?? string.Empty,
                SortBy = sortBy,
                SortDir = sortDir,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalItems = totalItems
            };

            return View(viewModel);
        }

        [Authorize(Roles = "Admin")]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateRoomViewModel model)
        {
            ModelState.Remove(nameof(model.RoomCode));

            if (model.RoomType == "Nhà vệ sinh (WC)")
            {
                ModelState.AddModelError(nameof(model.RoomType), "Loại phòng này không còn được hỗ trợ.");
            }

            var prefix = CodeGeneratorHelper.GetBuildingPrefix(model.Location);
            if (string.IsNullOrEmpty(prefix))
            {
                ModelState.AddModelError(nameof(model.Location), "Vui lòng chọn tòa nhà hợp lệ (Alpha, Beta, Delta, Gamma).");
            }
            else if (model.RoomNumber >= 1 && model.RoomNumber <= 999)
            {
                model.RoomCode = CodeGeneratorHelper.BuildRoomCode(model.Location, model.RoomNumber);
            }

            if (ModelState.IsValid && !string.IsNullOrEmpty(model.RoomCode))
            {
                if (await _context.Rooms.AnyAsync(r => r.RoomCode == model.RoomCode))
                {
                    ModelState.AddModelError(nameof(model.RoomNumber), $"Mã phòng {model.RoomCode} đã tồn tại trong hệ thống.");
                    return View(model);
                }

                var room = new Room
                {
                    RoomCode = model.RoomCode,
                    RoomName = model.RoomCode,
                    RoomType = model.RoomType,
                    Location = model.Location,
                    Capacity = model.Capacity,
                    IsActive = true,
                    CreatedAt = DateTime.Now
                };

                try
                {
                    _context.Rooms.Add(room);
                    await _context.SaveChangesAsync();

                    var log = new RoomStatusLog
                    {
                        RoomId = room.RoomId,
                        ChangedBy = GetCurrentUserId(),
                        OldStatus = null,
                        NewStatus = true,
                        ChangeReason = "Thêm phòng mới",
                        ChangedAt = DateTime.Now
                    };
                    _context.RoomStatusLogs.Add(log);
                    await _context.SaveChangesAsync();
                    await NotifyDataChangedAsync();

                    TempData["SuccessMessage"] = $"Thêm phòng học {room.RoomCode} thành công.";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateException)
                {
                    ModelState.AddModelError(nameof(model.RoomNumber), $"Mã phòng {model.RoomCode} đã tồn tại hoặc dữ liệu không hợp lệ.");
                }
            }
            return View(model);
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int id)
        {
            var room = await _context.Rooms.FindAsync(id);
            if (room == null)
            {
                return NotFound();
            }

            CodeGeneratorHelper.TryExtractRoomNumber(room.RoomCode, out int roomNumber);

            var model = new EditRoomViewModel
            {
                RoomId = room.RoomId,
                RoomCode = room.RoomCode,
                RoomNumber = roomNumber >= 1 && roomNumber <= 999 ? roomNumber : 1,
                RoomType = room.RoomType ?? string.Empty,
                Location = room.Location ?? string.Empty,
                Capacity = room.Capacity
            };

            return View(model);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(EditRoomViewModel model)
        {
            ModelState.Remove(nameof(model.RoomCode));

            if (model.RoomType == "Nhà vệ sinh (WC)")
            {
                ModelState.AddModelError(nameof(model.RoomType), "Loại phòng này không còn được hỗ trợ.");
            }

            var prefix = CodeGeneratorHelper.GetBuildingPrefix(model.Location);
            if (string.IsNullOrEmpty(prefix))
            {
                ModelState.AddModelError(nameof(model.Location), "Vui lòng chọn tòa nhà hợp lệ (Alpha, Beta, Delta, Gamma).");
            }
            else if (model.RoomNumber >= 1 && model.RoomNumber <= 999)
            {
                model.RoomCode = CodeGeneratorHelper.BuildRoomCode(model.Location, model.RoomNumber);
            }

            if (ModelState.IsValid && !string.IsNullOrEmpty(model.RoomCode))
            {
                var room = await _context.Rooms.FindAsync(model.RoomId);
                if (room == null)
                {
                    return NotFound();
                }

                if (await _context.Rooms.AnyAsync(r => r.RoomCode == model.RoomCode && r.RoomId != model.RoomId))
                {
                    ModelState.AddModelError(nameof(model.RoomNumber), $"Mã phòng {model.RoomCode} đã tồn tại trong hệ thống.");
                    return View(model);
                }

                room.RoomCode = model.RoomCode;
                room.RoomName = model.RoomCode;
                room.RoomType = model.RoomType;
                room.Location = model.Location;
                room.Capacity = model.Capacity;

                try
                {
                    await _context.SaveChangesAsync();
                    await NotifyDataChangedAsync();

                    TempData["SuccessMessage"] = $"Cập nhật thông tin phòng học {room.RoomCode} thành công.";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    ModelState.AddModelError(string.Empty, "Thông tin phòng vừa bị cập nhật đồng thời. Vui lòng tải lại trang.");
                }
                catch (DbUpdateException)
                {
                    ModelState.AddModelError(nameof(model.RoomNumber), $"Mã phòng {model.RoomCode} đã tồn tại hoặc dữ liệu không hợp lệ.");
                }
            }
            return View(model);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            var room = await _context.Rooms.FindAsync(id);
            if (room == null)
            {
                return NotFound();
            }

            var userId = GetCurrentUserId();
            var now = DateTime.Now;
            var oldStatus = room.IsActive;

            // Nếu đang tạm ngưng (false -> true): mở khóa phòng đơn giản
            if (!oldStatus)
            {
                room.IsActive = true;
                _context.RoomStatusLogs.Add(new RoomStatusLog
                {
                    RoomId = room.RoomId,
                    ChangedBy = userId,
                    OldStatus = oldStatus,
                    NewStatus = true,
                    ChangeReason = "Mở khóa phòng học",
                    ChangedAt = now
                });

                try
                {
                    await _context.SaveChangesAsync();
                    await NotifyDataChangedAsync();
                    TempData["SuccessMessage"] = $"Đã mở khóa phòng học {room.RoomCode}.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    TempData["ErrorMessage"] = "Trạng thái phòng vừa thay đổi bởi thao tác khác. Vui lòng thử lại.";
                }
                catch (DbUpdateException)
                {
                    TempData["ErrorMessage"] = "Có lỗi xảy ra khi mở khóa phòng học.";
                }

                return RedirectToAction(nameof(Index));
            }

            // Đang khóa phòng (true -> false): thực hiện đồng bộ trong Transaction
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Đẩy toàn bộ thiết bị trong phòng về kho (CurrentRoomId = null) + ghi TransferHistory
                var roomEquipments = await _context.Equipments
                    .Where(e => e.CurrentRoomId == id)
                    .ToListAsync();

                foreach (var equipment in roomEquipments)
                {
                    equipment.CurrentRoomId = null;
                    equipment.UpdatedBy = userId;
                    equipment.UpdatedAt = now;

                    _context.TransferHistories.Add(new TransferHistory
                    {
                        EquipmentId = equipment.EquipmentId,
                        FromRoomId = id,
                        ToRoomId = null,
                        TransferredBy = userId,
                        TransferDate = now,
                        Reason = $"Thu hồi về kho do tạm ngưng phòng {room.RoomCode}."
                    });
                }

                // 2. IncidentReports đang Pending/InProgress của phòng: giữ nguyên, gửi Notification cho KTV & Admin
                var activeIncidents = await _context.IncidentReports
                    .Include(i => i.Equipment)
                    .Where(i => i.RoomId == id && (i.Status == "Pending" || i.Status == "InProgress"))
                    .ToListAsync();

                if (activeIncidents.Any())
                {
                    var activeAdminIds = await _context.Users
                        .Where(u => u.IsActive && u.Role == "Admin")
                        .Select(u => u.UserId)
                        .ToListAsync();

                    foreach (var incident in activeIncidents)
                    {
                        var assetCode = incident.Equipment?.AssetCode ?? $"#{incident.EquipmentId}";

                        if (incident.AssignedTo.HasValue)
                        {
                            _context.Notifications.Add(new Notification
                            {
                                RecipientId = incident.AssignedTo.Value,
                                Title = "Thiết bị sự cố đã chuyển về kho",
                                Message = $"Phòng {room.RoomCode} đã tạm ngưng. Thiết bị {assetCode} (sự cố INC-#{incident.IncidentId}) đã được chuyển về kho để tiếp tục sửa chữa.",
                                Type = "IncidentAssigned",
                                IsRead = false,
                                SentAt = now,
                                RelatedEntityType = "IncidentReport",
                                RelatedEntityId = incident.IncidentId
                            });
                        }

                        foreach (var adminId in activeAdminIds)
                        {
                            _context.Notifications.Add(new Notification
                            {
                                RecipientId = adminId,
                                Title = "Thiết bị sự cố chuyển về kho do khóa phòng",
                                Message = $"Phòng {room.RoomCode} tạm ngưng hoạt động; thiết bị {assetCode} (INC-#{incident.IncidentId}) đã chuyển về kho để tiếp tục xử lý.",
                                Type = "IncidentReported",
                                IsRead = false,
                                SentAt = now,
                                RelatedEntityType = "IncidentReport",
                                RelatedEntityId = incident.IncidentId
                            });
                        }
                    }
                }

                // 3. Tự động Reject các EquipmentRequests (Pending && RoomId == id) và TransferRequests (Pending && liên quan phòng)
                var pendingEquipRequests = await _context.EquipmentRequests
                    .Include(r => r.Category)
                    .Where(r => r.Status == "Pending" && r.RoomId == id)
                    .ToListAsync();

                foreach (var req in pendingEquipRequests)
                {
                    req.Status = "Rejected";
                    req.ApprovedBy = userId;
                    req.DecidedAt = now;
                    req.AdminNote = $"Phòng {room.RoomCode} đã tạm ngưng hoạt động.";

                    _context.Notifications.Add(new Notification
                    {
                        RecipientId = req.RequestedBy,
                        Title = "Yêu cầu thiết bị bị từ chối tự động",
                        Message = $"Yêu cầu #REQ-{req.RequestId} ({req.Quantity} {req.Category?.CategoryName}) cho phòng {room.RoomCode} đã bị từ chối vì phòng tạm ngưng hoạt động.",
                        Type = "EquipmentRequestRejected",
                        IsRead = false,
                        SentAt = now,
                        RelatedEntityType = "EquipmentRequest",
                        RelatedEntityId = req.RequestId
                    });
                }

                var pendingTransfers = await _context.TransferRequests
                    .Include(t => t.Equipment)
                    .Where(t => t.Status == "Pending" && (t.FromRoomId == id || t.ToRoomId == id))
                    .ToListAsync();

                foreach (var tr in pendingTransfers)
                {
                    tr.Status = "Rejected";
                    tr.ApprovedBy = userId;
                    tr.DecidedAt = now;
                    tr.AdminNote = $"Phòng {room.RoomCode} đã tạm ngưng hoạt động.";

                    _context.Notifications.Add(new Notification
                    {
                        RecipientId = tr.ProposedBy,
                        Title = "Đề xuất luân chuyển bị từ chối tự động",
                        Message = $"Đề xuất luân chuyển thiết bị {tr.Equipment?.AssetCode ?? $"#{tr.EquipmentId}"} liên quan phòng {room.RoomCode} đã bị từ chối do phòng tạm ngưng hoạt động.",
                        Type = "TransferRejected",
                        IsRead = false,
                        SentAt = now,
                        RelatedEntityType = "TransferRequest",
                        RelatedEntityId = tr.RequestId
                    });
                }

                // 4. Cập nhật trạng thái phòng & ghi RoomStatusLog
                room.IsActive = false;
                _context.RoomStatusLogs.Add(new RoomStatusLog
                {
                    RoomId = room.RoomId,
                    ChangedBy = userId,
                    OldStatus = oldStatus,
                    NewStatus = false,
                    ChangeReason = "Tạm ngưng phòng học",
                    ChangedAt = now
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                await NotifyDataChangedAsync();

                TempData["SuccessMessage"] = roomEquipments.Any()
                    ? $"Đã tạm ngưng phòng {room.RoomCode} và thu hồi {roomEquipments.Count} thiết bị về kho."
                    : $"Đã tạm ngưng phòng {room.RoomCode}.";
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Dữ liệu phòng hoặc thiết bị vừa thay đổi bởi thao tác khác. Giao dịch đã hoàn tác, vui lòng thử lại.";
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Không thể tạm ngưng phòng do xung đột dữ liệu. Vui lòng thử lại.";
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi tạm ngưng phòng học. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Equipments(int id)
        {
            var room = await _context.Rooms.FindAsync(id);
            if (room == null)
            {
                return NotFound();
            }

            var equipments = await _context.Equipments
                .Include(e => e.Category)
                .Where(e => e.CurrentRoomId == id)
                .OrderBy(e => e.Category.CategoryName)
                .ThenBy(e => e.EquipmentName)
                .ToListAsync();

            var availableStorageEquipments = room.IsActive
                ? await _context.Equipments
                    .Include(e => e.Category)
                    .Where(e => e.CurrentRoomId == null
                                && e.IsActive
                                && e.Status == "InUse"
                                && !_context.IncidentReports.Any(i => i.EquipmentId == e.EquipmentId && (i.Status == "Pending" || i.Status == "InProgress")))
                    .OrderBy(e => e.Category.CategoryName)
                    .ThenBy(e => e.AssetCode)
                    .ToListAsync()
                : new System.Collections.Generic.List<Equipment>();

            var model = new RoomEquipmentsViewModel
            {
                Room = room,
                Equipments = equipments,
                AvailableStorageEquipments = availableStorageEquipments
            };

            return View(model);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignEquipmentsFromStorage(int roomId, System.Collections.Generic.List<int> equipmentIds, string? reason)
        {
            var room = await _context.Rooms.FindAsync(roomId);
            if (room == null)
            {
                return NotFound();
            }

            if (!room.IsActive)
            {
                TempData["ErrorMessage"] = "Không thể thêm thiết bị vào phòng đang tạm ngưng hoạt động.";
                return RedirectToAction(nameof(Equipments), new { id = roomId });
            }

            equipmentIds = equipmentIds?.Distinct().ToList() ?? new List<int>();
            if (!equipmentIds.Any())
            {
                TempData["ErrorMessage"] = "Vui lòng chọn ít nhất một thiết bị từ kho.";
                return RedirectToAction(nameof(Equipments), new { id = roomId });
            }

            var userId = GetCurrentUserId();
            var now = DateTime.Now;
            var cleanReason = string.IsNullOrWhiteSpace(reason)
                ? $"Cấp phát thiết bị từ kho vào phòng {room.RoomCode}."
                : reason.Trim();

            if (cleanReason.Length > 450)
            {
                cleanReason = cleanReason.Substring(0, 450) + "...";
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var eligibleEquipments = await _context.Equipments
                    .Where(e => equipmentIds.Contains(e.EquipmentId)
                                && e.CurrentRoomId == null
                                && e.IsActive
                                && e.Status == "InUse"
                                && !_context.IncidentReports.Any(i => i.EquipmentId == e.EquipmentId && (i.Status == "Pending" || i.Status == "InProgress")))
                    .ToListAsync();

                if (eligibleEquipments.Count != equipmentIds.Count)
                {
                    await transaction.RollbackAsync();
                    TempData["ErrorMessage"] = "Một hoặc nhiều thiết bị được chọn vừa được cấp phát hoặc không còn khả dụng trong kho. Giao dịch đã được hoàn tác.";
                    return RedirectToAction(nameof(Equipments), new { id = roomId });
                }

                foreach (var equipment in eligibleEquipments)
                {
                    equipment.CurrentRoomId = roomId;
                    equipment.UpdatedBy = userId;
                    equipment.UpdatedAt = now;

                    _context.TransferHistories.Add(new TransferHistory
                    {
                        EquipmentId = equipment.EquipmentId,
                        FromRoomId = null,
                        ToRoomId = roomId,
                        TransferredBy = userId,
                        TransferDate = now,
                        Reason = cleanReason
                    });
                }

                var selectedIds = eligibleEquipments.Select(e => e.EquipmentId).ToList();
                var pendingTransfers = await _context.TransferRequests
                    .Where(t => selectedIds.Contains(t.EquipmentId) && t.Status == "Pending")
                    .ToListAsync();

                foreach (var tr in pendingTransfers)
                {
                    tr.Status = "Rejected";
                    tr.ApprovedBy = userId;
                    tr.DecidedAt = now;
                    tr.AdminNote = $"Thiết bị đã được Admin cấp phát trực tiếp vào phòng {room.RoomCode}.";

                    _context.Notifications.Add(new Notification
                    {
                        RecipientId = tr.ProposedBy,
                        Title = "Đề xuất luân chuyển bị từ chối tự động",
                        Message = $"Đề xuất luân chuyển #TR-{tr.RequestId} đã bị từ chối vì thiết bị đã được Admin cấp phát trực tiếp vào phòng {room.RoomCode}.",
                        Type = "TransferRejected",
                        IsRead = false,
                        SentAt = now,
                        RelatedEntityType = "TransferRequest",
                        RelatedEntityId = tr.RequestId
                    });
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                await NotifyDataChangedAsync();

                TempData["SuccessMessage"] = $"Đã thêm {eligibleEquipments.Count} thiết bị từ kho vào phòng {room.RoomCode}.";
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Một hoặc nhiều thiết bị vừa bị cập nhật đồng thời. Giao dịch đã hoàn tác, vui lòng thử lại.";
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Không thể thêm thiết bị vào phòng do xung đột dữ liệu. Vui lòng thử lại.";
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi thêm thiết bị vào phòng. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Equipments), new { id = roomId });
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ActivityHistory(string? sortBy = null, string? sortDir = null, int page = 1)
        {
            var query = _context.RoomStatusLogs
                .Include(l => l.Room)
                .Include(l => l.ChangedByNavigation)
                .AsQueryable();

            var normalizedSortBy = sortBy?.Trim().ToLowerInvariant();
            var normalizedSortDir = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";
            bool isAsc = normalizedSortDir == "asc";

            query = normalizedSortBy switch
            {
                "roomcode" => isAsc ? query.OrderBy(l => l.Room.RoomCode).ThenByDescending(l => l.ChangedAt) : query.OrderByDescending(l => l.Room.RoomCode).ThenByDescending(l => l.ChangedAt),
                "changedby" => isAsc ? query.OrderBy(l => l.ChangedByNavigation.FullName).ThenByDescending(l => l.ChangedAt) : query.OrderByDescending(l => l.ChangedByNavigation.FullName).ThenByDescending(l => l.ChangedAt),
                "newstatus" => isAsc ? query.OrderBy(l => l.NewStatus).ThenByDescending(l => l.ChangedAt) : query.OrderByDescending(l => l.NewStatus).ThenByDescending(l => l.ChangedAt),
                _ => isAsc ? query.OrderBy(l => l.ChangedAt) : query.OrderByDescending(l => l.ChangedAt)
            };

            int pageSize = 10;
            var totalItems = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
            page = Math.Max(1, Math.Min(page, totalPages > 0 ? totalPages : 1));

            var logs = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.SortBy = sortBy;
            ViewBag.SortDir = sortDir;

            var viewModel = new RoomHistoryViewModel
            {
                Logs = logs,
                SortBy = sortBy,
                SortDir = sortDir,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalItems = totalItems
            };

            return View(viewModel);
        }

        private int GetCurrentUserId()
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(userIdValue, out var userId) ? userId : 0;
        }
    }
}
