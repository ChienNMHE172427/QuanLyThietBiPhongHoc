using System;
using System.Collections.Generic;
using System.Linq;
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
    public class TechnicianManagementController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IHubContext<CemsHub>? _hubContext;

        public TechnicianManagementController(AppDbContext context, IHubContext<CemsHub>? hubContext = null)
        {
            _context = context;
            _hubContext = hubContext;
        }

        // [QUẢN LÝ KỸ THUẬT VIÊN - DANH SÁCH] Hiển thị danh sách KTV kèm trạng thái (Đang rảnh / Chờ tiếp nhận / Đang sửa chữa)
        // GET: /TechnicianManagement
        [HttpGet]
        public async Task<IActionResult> Index(string? searchTerm, string? statusFilter)
        {
            // Bước 1: Tự động kiểm tra và thu hồi các sự cố quá hạn tiếp nhận
            var revokedCount = await IncidentAssignmentHelper.CheckAndRevokeOverdueIncidentsAsync(_context, _hubContext);
            if (revokedCount > 0)
            {
                TempData["WarningMessage"] = $"Hệ thống vừa tự động thu hồi {revokedCount} sự cố do kỹ thuật viên không tiếp nhận đúng hạn.";
            }

            // Bước 2: Lấy danh sách tất cả Kỹ thuật viên và sự cố liên quan
            var technicians = await _context.Users
                .AsNoTracking()
                .Where(u => u.Role == "Technician")
                .OrderBy(u => u.FullName)
                .ToListAsync();

            var techIds = technicians.Select(t => t.UserId).ToList();

            var assignedIncidents = await _context.IncidentReports
                .AsNoTracking()
                .Include(i => i.Room)
                .Include(i => i.Equipment)
                .Where(i => i.AssignedTo != null && techIds.Contains(i.AssignedTo.Value))
                .ToListAsync();

            var now = DateTime.Now;
            var allItems = new List<TechnicianStatusItemViewModel>();

            foreach (var tech in technicians)
            {
                var techIncidents = assignedIncidents.Where(i => i.AssignedTo == tech.UserId).ToList();
                var inProgressList = techIncidents.Where(i => i.Status == "InProgress").OrderBy(i => i.ReportedAt).ToList();
                var pendingList = techIncidents.Where(i => i.Status == "Pending").OrderBy(i => i.DueDate ?? i.ReportedAt).ToList();
                var resolvedCount = techIncidents.Count(i => i.Status == "Resolved");

                string workStatus;
                string workStatusText;
                IncidentReport? currentIncident = null;

                if (!tech.IsActive)
                {
                    workStatus = "Inactive";
                    workStatusText = "Đã khóa";
                }
                else if (inProgressList.Any())
                {
                    workStatus = "Busy";
                    workStatusText = "Đang xử lý";
                    currentIncident = inProgressList.First();
                }
                else if (pendingList.Any())
                {
                    workStatus = "PendingAccept";
                    workStatusText = "Chờ tiếp nhận";
                    currentIncident = pendingList.First();
                }
                else
                {
                    workStatus = "Available";
                    workStatusText = "Đang rảnh";
                }

                int? remainingMinutes = null;
                if (workStatus == "PendingAccept" && currentIncident?.DueDate != null)
                {
                    remainingMinutes = (int)Math.Ceiling((currentIncident.DueDate.Value - now).TotalMinutes);
                    if (remainingMinutes < 0) remainingMinutes = 0;
                }

                allItems.Add(new TechnicianStatusItemViewModel
                {
                    UserId = tech.UserId,
                    UserCode = tech.UserCode,
                    FullName = tech.FullName,
                    Email = tech.Email,
                    PhoneNumber = tech.PhoneNumber,
                    IsActive = tech.IsActive,
                    WorkStatus = workStatus,
                    WorkStatusText = workStatusText,
                    CurrentIncidentId = currentIncident?.IncidentId,
                    CurrentRoomCode = currentIncident?.Room?.RoomCode,
                    CurrentEquipmentName = currentIncident?.Equipment?.EquipmentName,
                    CurrentDueDate = currentIncident?.DueDate,
                    RemainingMinutes = remainingMinutes,
                    PendingCount = pendingList.Count,
                    InProgressCount = inProgressList.Count,
                    ResolvedCount = resolvedCount
                });
            }

            // Bước 3: Lọc danh sách hiển thị theo từ khóa và trạng thái
            var filteredItems = allItems.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var keyword = searchTerm.Trim().ToLower();
                filteredItems = filteredItems.Where(t =>
                    t.FullName.ToLower().Contains(keyword) ||
                    t.UserCode.ToLower().Contains(keyword) ||
                    t.Email.ToLower().Contains(keyword));
            }

            if (!string.IsNullOrWhiteSpace(statusFilter))
            {
                filteredItems = filteredItems.Where(t => t.WorkStatus == statusFilter);
            }

            // Bước 4: Đếm số sự cố đang chờ phân công (để hiển thị thông báo & điều hướng sang trang Sự cố & Bảo trì)
            var unassignedQuery = _context.IncidentReports
                .AsNoTracking()
                .Where(i => i.Status == "Pending" && i.AssignedTo == null);

            var unassignedCount = await unassignedQuery.CountAsync();
            var overdueRevokedCount = await unassignedQuery.CountAsync(i => i.IsOverdue);

            var viewModel = new TechnicianManagementIndexViewModel
            {
                SearchTerm = searchTerm,
                StatusFilter = statusFilter,
                TotalTechnicians = allItems.Count,
                AvailableCount = allItems.Count(t => t.WorkStatus == "Available"),
                PendingAcceptCount = allItems.Count(t => t.WorkStatus == "PendingAccept"),
                BusyCount = allItems.Count(t => t.WorkStatus == "Busy"),
                InactiveCount = allItems.Count(t => t.WorkStatus == "Inactive"),
                UnassignedIncidentsCount = unassignedCount,
                OverdueRevokedCount = overdueRevokedCount,
                Technicians = filteredItems.ToList()
            };

            return View(viewModel);
        }

        // [QUẢN LÝ KỸ THUẬT VIÊN - CHI TIẾT] Xem hồ sơ, SĐT, sự cố đang phụ trách và lịch sử hoàn thành của 1 KTV
        // GET: /TechnicianManagement/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            await IncidentAssignmentHelper.CheckAndRevokeOverdueIncidentsAsync(_context, _hubContext);

            var tech = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.UserId == id && u.Role == "Technician");

            if (tech == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy Kỹ thuật viên.";
                return RedirectToAction(nameof(Index));
            }

            var incidents = await _context.IncidentReports
                .AsNoTracking()
                .Include(i => i.Room)
                .Include(i => i.Equipment)
                .Include(i => i.ReportedByNavigation)
                .Where(i => i.AssignedTo == id)
                .OrderByDescending(i => i.ReportedAt)
                .ToListAsync();

            var currentIncidents = incidents
                .Where(i => i.Status == "Pending" || i.Status == "InProgress")
                .ToList();

            var completedIncidents = incidents
                .Where(i => i.Status == "Resolved" || i.Status == "Cancelled")
                .ToList();

            string workStatus;
            string workStatusText;

            if (!tech.IsActive)
            {
                workStatus = "Inactive";
                workStatusText = "Đã khóa";
            }
            else if (currentIncidents.Any(i => i.Status == "InProgress"))
            {
                workStatus = "Busy";
                workStatusText = "Đang xử lý";
            }
            else if (currentIncidents.Any(i => i.Status == "Pending"))
            {
                workStatus = "PendingAccept";
                workStatusText = "Chờ tiếp nhận";
            }
            else
            {
                workStatus = "Available";
                workStatusText = "Đang rảnh";
            }

            var model = new TechnicianDetailsViewModel
            {
                UserId = tech.UserId,
                UserCode = tech.UserCode,
                FullName = tech.FullName,
                Email = tech.Email,
                PhoneNumber = tech.PhoneNumber,
                IsActive = tech.IsActive,
                WorkStatus = workStatus,
                WorkStatusText = workStatusText,
                CurrentIncidents = currentIncidents,
                CompletedIncidents = completedIncidents
            };

            return View(model);
        }

        // [QUẢN LÝ KỸ THUẬT VIÊN - THU HỒI PHÂN CÔNG] Admin thu hồi nhanh sự cố đang giao cho KTV
        // POST: /TechnicianManagement/RevokeAssignment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RevokeAssignment(int incidentId)
        {
            var incident = await _context.IncidentReports
                .Include(i => i.Room)
                .Include(i => i.Equipment)
                .FirstOrDefaultAsync(i => i.IncidentId == incidentId);

            if (incident == null || incident.Status != "Pending" || incident.AssignedTo == null)
            {
                TempData["ErrorMessage"] = "Không thể thu hồi sự cố này (chỉ thu hồi được sự cố đang chờ tiếp nhận).";
                return RedirectToAction(nameof(Index));
            }

            var oldTechId = incident.AssignedTo.Value;
            incident.AssignedTo = null;
            incident.DueDate = null;

            _context.Notifications.Add(new Notification
            {
                RecipientId = oldTechId,
                Title = "Admin đã thu hồi phân công sự cố",
                Message = $"Phân công sự cố INC-#{incident.IncidentId} (phòng {incident.Room.RoomCode}) đã được Admin thu hồi để điều phối lại.",
                Type = "IncidentAssigned",
                IsRead = false,
                SentAt = DateTime.Now,
                RelatedEntityType = "IncidentReport",
                RelatedEntityId = incident.IncidentId
            });

            try
            {
                await _context.SaveChangesAsync();
                if (_hubContext != null)
                {
                    await _hubContext.Clients.All.SendAsync("DataChanged");
                }

                TempData["SuccessMessage"] = $"Đã thu hồi phân công sự cố INC-#{incident.IncidentId}. Bạn có thể phân công lại tại trang Sự cố & Bảo trì.";
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Sự cố vừa được kỹ thuật viên tiếp nhận hoặc cập nhật bởi thao tác khác. Vui lòng kiểm tra lại.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi thu hồi phân công sự cố. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
