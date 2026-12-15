using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PRN_Project.Models;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace PRN_Project.Controllers
{
    [Authorize(Roles = "Lecturer")]
    public class LecturerRoomsController : Controller
    {
        private readonly AppDbContext _context;

        public LecturerRoomsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int? roomId)
        {
            var currentUserId = GetCurrentUserId();
            if (currentUserId == null) return RedirectToAction("Login", "Auth");

            var activeRooms = await _context.Rooms
                .AsNoTracking()
                .Where(room => room.IsActive && room.LecturerRooms.Any(lr => lr.UserId == currentUserId))
                .OrderBy(room => room.RoomCode)
                .Select(room => new RoomOptionViewModel
                {
                    RoomId = room.RoomId,
                    RoomCode = room.RoomCode,
                    RoomName = room.RoomName,
                    Location = room.Location,
                    RoomType = room.RoomType,
                    Capacity = room.Capacity,
                    EquipmentCount = room.Equipment.Count(e => e.IsActive),
                    BrokenEquipmentCount = room.Equipment.Count(e => e.IsActive && e.Status != "InUse")
                })
                .ToListAsync();

            // Nếu chưa truyền roomId nhưng có phòng phụ trách, tự chọn phòng đầu tiên cho trực quan
            if (!roomId.HasValue && activeRooms.Any())
            {
                roomId = activeRooms.First().RoomId;
            }

            var model = new RoomEquipmentViewModel
            {
                SelectedRoomId = roomId,
                ActiveRooms = activeRooms,
                Categories = await _context.EquipmentCategories
                    .AsNoTracking()
                    .OrderBy(c => c.CategoryName)
                    .Select(c => new SelectListItem { Value = c.CategoryId.ToString(), Text = c.CategoryName })
                    .ToListAsync()
            };

            if (!roomId.HasValue)
            {
                return View(model);
            }

            var selectedRoom = activeRooms.FirstOrDefault(room => room.RoomId == roomId.Value);
            if (selectedRoom == null)
            {
                ModelState.AddModelError(nameof(model.SelectedRoomId), "Phòng học không tồn tại hoặc bạn không được phân công.");
                model.SelectedRoomId = null;
                return View(model);
            }

            model.SelectedRoom = selectedRoom;
            model.SelectedRoomName = selectedRoom.DisplayName;
            model.PendingEquipmentRequestCount = await _context.EquipmentRequests
                .CountAsync(r => r.RoomId == roomId.Value && r.RequestedBy == currentUserId.Value && r.Status == "Pending");

            model.Equipments = await _context.Equipments
                .AsNoTracking()
                .Where(equipment => equipment.IsActive && equipment.CurrentRoomId == roomId.Value)
                .OrderBy(equipment => equipment.AssetCode)
                .Select(equipment => new RoomEquipmentItemViewModel
                {
                    EquipmentId = equipment.EquipmentId,
                    AssetCode = equipment.AssetCode,
                    EquipmentName = equipment.EquipmentName,
                    CategoryName = equipment.Category.CategoryName,
                    Status = equipment.Status,
                    HasPendingIncident = equipment.IncidentReports.Any(incident => incident.Status == "Pending"),
                    PendingIncidentId = equipment.IncidentReports
                        .Where(incident => incident.Status == "Pending" && incident.ReportedBy == currentUserId.Value)
                        .OrderByDescending(incident => incident.ReportedAt)
                        .Select(incident => (int?)incident.IncidentId)
                        .FirstOrDefault()
                })
                .ToListAsync();

            return View(model);
        }

        private int? GetCurrentUserId()
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(userIdValue, out var userId) ? userId : null;
        }
    }
}
