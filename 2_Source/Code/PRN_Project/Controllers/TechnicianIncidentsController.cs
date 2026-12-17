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
    public class TechnicianIncidentsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IHubContext<CemsHub>? _hubContext;

        public TechnicianIncidentsController(AppDbContext context, IHubContext<CemsHub>? hubContext = null)
        {
            _context = context;
            _hubContext = hubContext;
        }

        private Task NotifyDataChangedAsync() =>
            _hubContext != null ? _hubContext.Clients.All.SendAsync("DataChanged") : Task.CompletedTask;

        // [SỰ CỐ & BẢO TRÌ - DANH SÁCH] Admin xem toàn bộ sự cố; Technician chỉ xem sự cố được giao cho mình (tự thu hồi quá hạn)
        // GET: TechnicianIncidents
        [HttpGet]
        public async Task<IActionResult> Index(string? search, string? status, int? roomId, string? sortBy = null, string? sortDir = null, int page = 1)
        {
            await IncidentAssignmentHelper.CheckAndRevokeOverdueIncidentsAsync(_context, _hubContext);

            var query = _context.IncidentReports
                .Include(i => i.Equipment)
                .Include(i => i.Room)
                .Include(i => i.ReportedByNavigation)
                .Include(i => i.AssignedToNavigation)
                .AsQueryable();

            var userId = GetCurrentUserId();
            if (User.IsInRole("Technician") && !User.IsInRole("Admin") && userId.HasValue)
            {
                query = query.Where(i => i.AssignedTo == userId.Value);
            }

            // Apply search
            if (!string.IsNullOrWhiteSpace(search))
            {
                var cleanSearch = search.Trim();
                query = query.Where(i => i.Equipment.EquipmentName.Contains(cleanSearch) || 
                                         i.Equipment.AssetCode.Contains(cleanSearch) || 
                                         i.Room.RoomCode.Contains(cleanSearch) || 
                                         i.Description.Contains(cleanSearch));
            }

            // Apply filters
            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(i => i.Status == status);
            }

            if (roomId.HasValue)
            {
                query = query.Where(i => i.RoomId == roomId.Value);
            }

            var normalizedSortBy = sortBy?.Trim().ToLowerInvariant();
            var normalizedSortDir = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";
            bool isDesc = normalizedSortDir == "desc";

            query = normalizedSortBy switch
            {
                "incidentid" or "id" => isDesc ? query.OrderByDescending(i => i.IncidentId) : query.OrderBy(i => i.IncidentId),
                "room" => isDesc ? query.OrderByDescending(i => i.Room.RoomCode).ThenByDescending(i => i.ReportedAt) : query.OrderBy(i => i.Room.RoomCode).ThenByDescending(i => i.ReportedAt),
                "equipment" => isDesc ? query.OrderByDescending(i => i.Equipment.AssetCode).ThenByDescending(i => i.ReportedAt) : query.OrderBy(i => i.Equipment.AssetCode).ThenByDescending(i => i.ReportedAt),
                "status" => isDesc ? query.OrderByDescending(i => i.Status).ThenByDescending(i => i.ReportedAt) : query.OrderBy(i => i.Status).ThenByDescending(i => i.ReportedAt),
                "reportedat" => isDesc ? query.OrderByDescending(i => i.ReportedAt) : query.OrderBy(i => i.ReportedAt),
                _ => query
                    .OrderBy(i =>
                        i.Status == "Pending" ? 1 :
                        i.Status == "InProgress" ? 2 :
                        i.Status == "Resolved" ? 3 :
                        i.Status == "Cancelled" ? 4 : 5)
                    .ThenByDescending(i => i.ReportedAt)
            };

            int pageSize = 10;
            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
            if (page > totalPages && totalPages > 0) page = totalPages;
            if (page < 1) page = 1;

            var incidents = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var model = new TechnicianIncidentListViewModel
            {
                Search = search,
                Status = status,
                RoomId = roomId,
                SortBy = sortBy,
                SortDir = sortDir,
                CurrentPage = page,
                TotalPages = totalPages,
                PageSize = pageSize,
                Incidents = incidents,
                Rooms = await _context.Rooms
                    .Where(r => r.IsActive)
                    .OrderBy(r => r.RoomCode)
                    .Select(r => new SelectListItem { Value = r.RoomId.ToString(), Text = $"{r.RoomCode} - {r.Location}" })
                    .ToListAsync(),
                Statuses = new List<SelectListItem>
                {
                    new() { Value = "Pending", Text = "Chờ tiếp nhận (Pending)" },
                    new() { Value = "InProgress", Text = "Đang xử lý (InProgress)" },
                    new() { Value = "Resolved", Text = "Đã giải quyết (Resolved)" },
                    new() { Value = "Cancelled", Text = "Đã hủy (Cancelled)" }
                }
            };

            // AJAX request check
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return PartialView("_IncidentListPartial", model);
            }

            return View(model);
        }

        // [SỰ CỐ & BẢO TRÌ - CHI TIẾT] Xem chi tiết phiếu sự cố (Admin phân công/thu hồi; Tech tiếp nhận/hoàn thành)
        // GET: TechnicianIncidents/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            await IncidentAssignmentHelper.CheckAndRevokeOverdueIncidentsAsync(_context, _hubContext);

            var incident = await _context.IncidentReports
                .Include(i => i.Equipment)
                    .ThenInclude(e => e.Category)
                .Include(i => i.Room)
                .Include(i => i.ReportedByNavigation)
                .Include(i => i.AssignedToNavigation)
                .Include(i => i.MaintenanceTicket)
                    .ThenInclude(t => t.CreatedByNavigation)
                .FirstOrDefaultAsync(i => i.IncidentId == id);

            if (incident == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy báo cáo sự cố.";
                return RedirectToAction(nameof(Index));
            }

            var currentUserId = GetCurrentUserId();
            if (User.IsInRole("Technician") && !User.IsInRole("Admin"))
            {
                if (currentUserId == null || incident.AssignedTo != currentUserId.Value)
                {
                    TempData["ErrorMessage"] = "Bạn không có quyền xem hoặc xử lý sự cố này (chỉ kỹ thuật viên được phân công mới được truy cập).";
                    return RedirectToAction(nameof(Index));
                }
            }

            if (User.IsInRole("Admin") && incident.Status == "Pending" && incident.AssignedTo == null)
            {
                // Retrieve busy technicians who currently have a Pending or InProgress incident
                var busyTechnicianIds = await _context.IncidentReports
                    .Where(i => (i.Status == "InProgress" || i.Status == "Pending") && i.AssignedTo != null)
                    .Select(i => i.AssignedTo!.Value)
                    .Distinct()
                    .ToListAsync();

                // Get available technicians
                var availableTechnicians = await _context.Users
                    .Where(u => u.IsActive && u.Role == "Technician" && !busyTechnicianIds.Contains(u.UserId))
                    .OrderBy(u => u.FullName)
                    .Select(u => new SelectListItem
                    {
                        Value = u.UserId.ToString(),
                        Text = u.FullName
                    })
                    .ToListAsync();

                ViewBag.AvailableTechnicians = availableTechnicians;
            }

            return View(incident);
        }

        // POST: TechnicianIncidents/Accept/5
        // [SỰ CỐ & BẢO TRÌ - TIẾP NHẬN] Chỉ Technician bấm nhận sự cố được giao (Pending -> InProgress)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Technician")]
        public async Task<IActionResult> Accept(int id)
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            await IncidentAssignmentHelper.CheckAndRevokeOverdueIncidentsAsync(_context, _hubContext);

            var incident = await _context.IncidentReports
                .Include(i => i.Room)
                .Include(i => i.Equipment)
                .FirstOrDefaultAsync(i => i.IncidentId == id);

            if (incident == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy báo cáo sự cố.";
                return RedirectToAction(nameof(Index));
            }

            if (incident.Status != "Pending")
            {
                TempData["WarningMessage"] = "Sự cố này đã được tiếp nhận từ trước.";
                return RedirectToAction(nameof(Details), new { id = incident.IncidentId });
            }

            if (incident.AssignedTo != userId.Value)
            {
                TempData["ErrorMessage"] = "Sự cố này đã quá hạn tiếp nhận và bị hệ thống thu hồi, hoặc không được phân công cho bạn.";
                return RedirectToAction(nameof(Index));
            }

            incident.Status = "InProgress";
            incident.AssignedTo = userId.Value;
            incident.DueDate = null;
            incident.IsOverdue = false;

            // Lấy thông tin KTV để báo cho Admin
            var technician = await _context.Users.FindAsync(userId.Value);
            var admins = await _context.Users.Where(u => u.Role == "Admin" && u.IsActive).ToListAsync();
            
            foreach (var admin in admins)
            {
                _context.Notifications.Add(new Notification
                {
                    RecipientId = admin.UserId,
                    Title = "Kỹ thuật viên tiếp nhận sự cố",
                    Message = $"KTV {technician?.FullName ?? "vừa"} đã tiếp nhận xử lý sự cố thiết bị {incident.Equipment.AssetCode} tại phòng {incident.Room.RoomCode}.",
                    Type = "IncidentAccepted",
                    IsRead = false,
                    SentAt = DateTime.Now,
                    RelatedEntityType = "IncidentReport",
                    RelatedEntityId = incident.IncidentId
                });
            }

            try
            {
                await _context.SaveChangesAsync();
                await NotifyDataChangedAsync();

                TempData["SuccessMessage"] = "Đã tiếp nhận sự cố. Vui lòng tiến hành kiểm tra thiết bị.";
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Sự cố vừa được thu hồi hoặc cập nhật bởi thao tác khác. Vui lòng kiểm tra lại.";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] = "Không thể tiếp nhận sự cố lúc này. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Details), new { id = incident.IncidentId });
        }

        // POST: TechnicianIncidents/Assign/5
        // [SỰ CỐ & BẢO TRÌ - PHÂN CÔNG] Chỉ Admin giao sự cố cho 1 KTV kèm thời hạn tiếp nhận (AcceptDueAt) + bắn SignalR
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Assign(int id, int technicianId, int timeoutMinutes = IncidentAssignmentHelper.DefaultAcceptMinutes)
        {
            if (timeoutMinutes < 1 || timeoutMinutes > 1440)
            {
                timeoutMinutes = IncidentAssignmentHelper.DefaultAcceptMinutes;
            }

            var incident = await _context.IncidentReports.FindAsync(id);
            if (incident == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy báo cáo sự cố.";
                return RedirectToAction(nameof(Index));
            }

            if (incident.Status != "Pending")
            {
                TempData["WarningMessage"] = "Sự cố này đã được tiếp nhận hoặc đã giải quyết, không thể phân công.";
                return RedirectToAction(nameof(Details), new { id = incident.IncidentId });
            }

            if (incident.AssignedTo != null)
            {
                TempData["WarningMessage"] = "Sự cố này đã được phân công và đang chờ kỹ thuật viên tiếp nhận.";
                return RedirectToAction(nameof(Details), new { id = incident.IncidentId });
            }

            var technician = await _context.Users.FirstOrDefaultAsync(u => u.UserId == technicianId && u.IsActive && u.Role == "Technician");
            if (technician == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy Kỹ thuật viên hợp lệ.";
                return RedirectToAction(nameof(Details), new { id = incident.IncidentId });
            }

            // Assign the technician, keep status Pending and set acceptance deadline
            var dueDate = DateTime.Now.AddMinutes(timeoutMinutes);
            incident.AssignedTo = technicianId;
            incident.DueDate = dueDate;
            incident.IsOverdue = false;

            // Send notification
            _context.Notifications.Add(new Notification
            {
                RecipientId = technicianId,
                Title = "Phân công xử lý sự cố mới",
                Message = $"Bạn đã được phân công xử lý sự cố INC-#{incident.IncidentId}. Vui lòng tiếp nhận trước {dueDate:HH:mm dd/MM/yyyy} ({timeoutMinutes} phút).",
                Type = "IncidentAssigned",
                IsRead = false,
                SentAt = DateTime.Now,
                RelatedEntityType = "IncidentReport",
                RelatedEntityId = incident.IncidentId
            });

            try
            {
                await _context.SaveChangesAsync();
                await NotifyDataChangedAsync();

                TempData["SuccessMessage"] = $"Đã phân công sự cố cho {technician.FullName} thành công (hạn tiếp nhận: {timeoutMinutes} phút).";
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Sự cố vừa được phân công hoặc thay đổi bởi thao tác khác. Vui lòng tải lại trang.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] = "Không thể phân công sự cố lúc này. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Details), new { id = incident.IncidentId });
        }

        // POST: TechnicianIncidents/Revoke/5
        // [SỰ CỐ & BẢO TRÌ - THU HỒI] Chỉ Admin thu hồi thủ công sự cố chưa được KTV tiếp nhận
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Revoke(int id)
        {
            var incident = await _context.IncidentReports
                .Include(i => i.Room)
                .FirstOrDefaultAsync(i => i.IncidentId == id);

            if (incident == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy báo cáo sự cố.";
                return RedirectToAction(nameof(Index));
            }

            if (incident.Status != "Pending" || incident.AssignedTo == null)
            {
                TempData["WarningMessage"] = "Chỉ có thể thu hồi sự cố đang chờ kỹ thuật viên tiếp nhận.";
                return RedirectToAction(nameof(Details), new { id = incident.IncidentId });
            }

            var oldTechId = incident.AssignedTo.Value;
            incident.AssignedTo = null;
            incident.DueDate = null;

            _context.Notifications.Add(new Notification
            {
                RecipientId = oldTechId,
                Title = "Admin đã thu hồi phân công sự cố",
                Message = $"Phân công sự cố INC-#{incident.IncidentId} (phòng {incident.Room.RoomCode}) đã được Admin thu hồi để phân công lại.",
                Type = "IncidentAssigned",
                IsRead = false,
                SentAt = DateTime.Now,
                RelatedEntityType = "IncidentReport",
                RelatedEntityId = incident.IncidentId
            });

            try
            {
                await _context.SaveChangesAsync();
                await NotifyDataChangedAsync();

                TempData["SuccessMessage"] = $"Đã thu hồi phân công sự cố INC-#{incident.IncidentId}. Bạn có thể phân công cho kỹ thuật viên khác.";
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Sự cố vừa được kỹ thuật viên tiếp nhận hoặc cập nhật bởi thao tác khác. Vui lòng tải lại trang.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] = "Không thể thu hồi phân công sự cố lúc này. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Details), new { id = incident.IncidentId });
        }

        // POST: TechnicianIncidents/Resolve/5
        // [SỰ CỐ & BẢO TRÌ - HOÀN THÀNH SỬA CHỮA] Chỉ Technician đánh dấu Resolved -> khôi phục thiết bị về InUse + thông báo
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Technician")]
        public async Task<IActionResult> Resolve(int id, string resolutionNote)
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            if (string.IsNullOrWhiteSpace(resolutionNote))
            {
                TempData["ErrorMessage"] = "Vui lòng nhập mô tả kết quả xử lý sự cố.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var incident = await _context.IncidentReports
                .Include(i => i.Equipment)
                .Include(i => i.Room)
                .FirstOrDefaultAsync(i => i.IncidentId == id);

            if (incident == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy báo cáo sự cố.";
                return RedirectToAction(nameof(Index));
            }

            if (incident.AssignedTo != userId.Value)
            {
                TempData["ErrorMessage"] = "Bạn không có quyền hoàn thành sự cố này vì bạn không phải kỹ thuật viên được phân công.";
                return RedirectToAction(nameof(Index));
            }

            if (incident.Status != "InProgress")
            {
                TempData["WarningMessage"] = "Chỉ có thể giải quyết các sự cố đang trong quá trình xử lý.";
                return RedirectToAction(nameof(Details), new { id = incident.IncidentId });
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var originalStatus = incident.Equipment.Status;

                // Update Incident
                incident.Status = "Resolved";
                incident.ResolvedAt = DateTime.Now;
                incident.ResolutionNote = resolutionNote.Trim();

                // Update Equipment back to InUse
                incident.Equipment.Status = "InUse";
                incident.Equipment.UpdatedBy = userId.Value;
                incident.Equipment.UpdatedAt = DateTime.Now;

                // Add Status log for equipment
                _context.EquipmentStatusLogs.Add(new EquipmentStatusLog
                {
                    EquipmentId = incident.EquipmentId,
                    ChangedBy = userId.Value,
                    OldStatus = originalStatus,
                    NewStatus = "InUse",
                    FieldChanged = "Status",
                    OldValue = originalStatus,
                    NewValue = "InUse",
                    ChangeReason = $"Kỹ thuật viên giải quyết sự cố #{incident.IncidentId}: {resolutionNote.Trim()}",
                    ChangedAt = DateTime.Now
                });

                // Send notification to the Lecturer who reported
                _context.Notifications.Add(new Notification
                {
                    RecipientId = incident.ReportedBy,
                    Title = "Sự cố phòng học đã xử lý xong",
                    Message = $"Báo cáo sự cố cho thiết bị {incident.Equipment.AssetCode} tại phòng {incident.Room.RoomCode} đã hoàn thành: {resolutionNote.Trim()}",
                    Type = "IncidentResolved",
                    IsRead = false,
                    SentAt = DateTime.Now,
                    RelatedEntityType = "IncidentReport",
                    RelatedEntityId = incident.IncidentId
                });

                // Send notification to Admins
                var admins = await _context.Users.Where(u => u.IsActive && u.Role == "Admin").ToListAsync();
                foreach (var admin in admins)
                {
                    _context.Notifications.Add(new Notification
                    {
                        RecipientId = admin.UserId,
                        Title = "Kỹ thuật viên đã xử lý xong sự cố",
                        Message = $"Kỹ thuật viên đã giải quyết xong sự cố cho thiết bị {incident.Equipment.AssetCode} tại phòng {incident.Room.RoomCode}.",
                        Type = "IncidentResolved",
                        IsRead = false,
                        SentAt = DateTime.Now,
                        RelatedEntityType = "IncidentReport",
                        RelatedEntityId = incident.IncidentId
                    });
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                await NotifyDataChangedAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Sự cố hoặc thiết bị vừa thay đổi bởi thao tác khác. Vui lòng tải lại trang và thử lại.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Không thể hoàn thành sự cố do xung đột dữ liệu. Vui lòng thử lại.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi cập nhật kết quả xử lý. Vui lòng thử lại.";
                return RedirectToAction(nameof(Details), new { id });
            }

            TempData["SuccessMessage"] = "Đã hoàn thành xử lý sự cố và bàn giao lại thiết bị.";
            return RedirectToAction(nameof(Details), new { id = incident.IncidentId });
        }


        // [SỰ CỐ & BẢO TRÌ - GOM NHÓM CÙNG PHÒNG] Admin xem các sự cố cùng phòng phát sinh trong 5 phút
        // GET: TechnicianIncidents/GroupedIncidents
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GroupedIncidents()
        {
            var pendingIncidents = await _context.IncidentReports
                .Include(i => i.Equipment)
                .Include(i => i.Room)
                .Where(i => i.Status == "Pending")
                .OrderBy(i => i.RoomId)
                .ThenBy(i => i.ReportedAt)
                .ToListAsync();

            var groupedList = new List<GroupedIncidentViewModel>();

            foreach (var incident in pendingIncidents)
            {
                var existingGroup = groupedList.FirstOrDefault(g => 
                    g.RoomId == incident.RoomId && 
                    (incident.ReportedAt - g.FirstReportedAt).TotalMinutes <= 5);

                if (existingGroup != null)
                {
                    existingGroup.Incidents.Add(incident);
                }
                else
                {
                    groupedList.Add(new GroupedIncidentViewModel
                    {
                        RoomId = incident.RoomId,
                        RoomName = incident.Room.Location != null 
                            ? $"{incident.Room.RoomCode} - {incident.Room.Location}" 
                            : incident.Room.RoomCode,
                        FirstReportedAt = incident.ReportedAt,
                        Incidents = new List<IncidentReport> { incident }
                    });
                }
            }

            // Ưu tiên nhóm có nhiều sự cố lên trước
            groupedList = groupedList.OrderByDescending(g => g.Incidents.Count).ToList();

            var availableTechnicians = await _context.Users
                .Where(u => u.IsActive && u.Role == "Technician")
                .OrderBy(u => u.FullName)
                .ToListAsync();

            var model = new GroupedIncidentsPageViewModel
            {
                GroupedIncidents = groupedList,
                AvailableTechnicians = availableTechnicians
            };

            return View(model);
        }

        // [SỰ CỐ & BẢO TRÌ - PHÂN CÔNG NHÓM] Admin phân công xoay vòng nhiều sự cố cùng phòng cho nhiều KTV
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> AssignGroup(List<int> incidentIds, List<int> technicianIds)
        {
            if (incidentIds == null || !incidentIds.Any() || technicianIds == null || !technicianIds.Any())
            {
                TempData["ErrorMessage"] = "Dữ liệu không hợp lệ. Vui lòng chọn ít nhất 1 sự cố và 1 kỹ thuật viên.";
                return RedirectToAction(nameof(GroupedIncidents));
            }

            var incidents = await _context.IncidentReports
                .Where(i => incidentIds.Contains(i.IncidentId) && i.Status == "Pending")
                .ToListAsync();

            if (!incidents.Any())
            {
                TempData["ErrorMessage"] = "Các sự cố này đã được phân công hoặc không còn tồn tại.";
                return RedirectToAction(nameof(GroupedIncidents));
            }

            var validTechIds = await _context.Users
                .Where(u => technicianIds.Contains(u.UserId) && u.IsActive && u.Role == "Technician")
                .Select(u => u.UserId)
                .ToListAsync();

            if (!validTechIds.Any())
            {
                TempData["ErrorMessage"] = "Kỹ thuật viên không hợp lệ.";
                return RedirectToAction(nameof(GroupedIncidents));
            }

            int techIndex = 0;
            var groupDueDate = DateTime.Now.AddMinutes(IncidentAssignmentHelper.DefaultAcceptMinutes);
            foreach (var incident in incidents)
            {
                var assignedTechId = validTechIds[techIndex];
                incident.AssignedTo = assignedTechId;
                incident.DueDate = groupDueDate;
                incident.IsOverdue = false;
                
                _context.Notifications.Add(new Notification
                {
                    RecipientId = assignedTechId,
                    Title = "Phân công xử lý sự cố (Nhóm)",
                    Message = $"Bạn đã được phân công xử lý sự cố INC-#{incident.IncidentId} (Nằm trong nhóm sự cố cùng phòng). Vui lòng tiếp nhận trước {groupDueDate:HH:mm dd/MM/yyyy}.",
                    Type = "IncidentAssigned",
                    IsRead = false,
                    SentAt = DateTime.Now,
                    RelatedEntityType = "IncidentReport",
                    RelatedEntityId = incident.IncidentId
                });

                // Xoay vòng kỹ thuật viên
                techIndex = (techIndex + 1) % validTechIds.Count;
            }

            try
            {
                await _context.SaveChangesAsync();
                await NotifyDataChangedAsync();

                TempData["SuccessMessage"] = $"Đã phân công thành công {incidents.Count} sự cố cho {validTechIds.Count} kỹ thuật viên.";
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Một hoặc nhiều sự cố trong nhóm vừa được phân công hoặc thay đổi bởi thao tác khác. Vui lòng tải lại trang.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] = "Không thể phân công nhóm sự cố do xung đột dữ liệu. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(GroupedIncidents));
        }

        private int? GetCurrentUserId()
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(userIdValue, out var userId) ? userId : null;
        }
    }
}
