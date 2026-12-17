using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using PRN_Project.Hubs;
using PRN_Project.Models;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PRN_Project.Services;

namespace PRN_Project.Controllers
{
    [Authorize(Roles = "Admin")]
    public class UserController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IEmailService _emailService;
        private readonly IHubContext<CemsHub>? _hubContext;

        public UserController(AppDbContext context, IEmailService emailService, IHubContext<CemsHub>? hubContext = null)
        {
            _context = context;
            _emailService = emailService;
            _hubContext = hubContext;
        }

        private Task NotifyDataChangedAsync() =>
            _hubContext != null ? _hubContext.Clients.All.SendAsync("DataChanged") : Task.CompletedTask;

        // [QUẢN LÝ TÀI KHOẢN - DANH SÁCH] Admin xem, tìm kiếm, lọc theo vai trò/trạng thái và phân trang người dùng
        public async Task<IActionResult> Index(string? searchTerm, string? roleFilter, string? statusFilter, string? sortBy = null, string? sortDir = null, int page = 1)
        {
            var query = _context.Users.AsQueryable();

            if (!string.IsNullOrEmpty(searchTerm))
            {
                query = query.Where(u => u.UserCode.Contains(searchTerm) || u.FullName.Contains(searchTerm) || u.Email.Contains(searchTerm));
            }

            if (!string.IsNullOrEmpty(roleFilter))
            {
                query = query.Where(u => u.Role == roleFilter);
            }

            if (!string.IsNullOrEmpty(statusFilter))
            {
                bool isActive = statusFilter == "Active";
                query = query.Where(u => u.IsActive == isActive);
            }

            var normalizedSortBy = sortBy?.Trim().ToLowerInvariant();
            var normalizedSortDir = string.Equals(sortDir, "desc", System.StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";
            bool isDesc = normalizedSortDir == "desc";

            query = normalizedSortBy switch
            {
                "usercode" => isDesc ? query.OrderByDescending(u => u.UserCode) : query.OrderBy(u => u.UserCode),
                "fullname" => isDesc ? query.OrderByDescending(u => u.FullName) : query.OrderBy(u => u.FullName),
                "email" => isDesc ? query.OrderByDescending(u => u.Email) : query.OrderBy(u => u.Email),
                "role" => isDesc ? query.OrderByDescending(u => u.Role).ThenBy(u => u.FullName) : query.OrderBy(u => u.Role).ThenBy(u => u.FullName),
                "status" or "isactive" => isDesc ? query.OrderByDescending(u => u.IsActive).ThenBy(u => u.FullName) : query.OrderBy(u => u.IsActive).ThenBy(u => u.FullName),
                "createdat" => isDesc ? query.OrderByDescending(u => u.CreatedAt) : query.OrderBy(u => u.CreatedAt),
                _ => query.OrderBy(u => u.Role).ThenByDescending(u => u.CreatedAt)
            };

            int pageSize = 10;
            int totalItems = await query.CountAsync();
            int totalPages = (int)System.Math.Ceiling(totalItems / (double)pageSize);
            
            // Đảm bảo không quá trang cuối
            if (page > totalPages && totalPages > 0) page = totalPages;
            if (page < 1) page = 1;

            var users = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var model = new UserListViewModel
            {
                Users = users,
                SearchTerm = searchTerm,
                RoleFilter = roleFilter,
                StatusFilter = statusFilter,
                SortBy = sortBy,
                SortDir = sortDir,
                CurrentPage = page,
                TotalPages = totalPages,
                PageSize = pageSize
            };

            return View(model);
        }

        // [QUẢN LÝ TÀI KHOẢN - CHI TIẾT] Admin xem thông tin chi tiết, SĐT và phòng được phân công của 1 tài khoản
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var user = await _context.Users
                .Include(u => u.LecturerRooms)
                .ThenInclude(lr => lr.Room)
                .FirstOrDefaultAsync(u => u.UserId == id);
            if (user == null)
            {
                return NotFound();
            }

            var model = new UserDetailsViewModel
            {
                UserId = user.UserId,
                UserCode = user.UserCode,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                Role = user.Role,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt,
                AvatarUrl = user.AvatarUrl,
                AssignedRooms = user.Role == "Lecturer" ? user.LecturerRooms.Select(lr => lr.Room.RoomCode).ToList() : new List<string>()
            };

            return View(model);
        }

        // [QUẢN LÝ TÀI KHOẢN - YÊU CẦU CẬP NHẬT SĐT] Admin gửi thông báo nhắc người dùng bổ sung số điện thoại
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestPhoneUpdate(int id)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.UserId == id);
            if (user == null)
            {
                return NotFound();
            }

            if (!string.IsNullOrWhiteSpace(user.PhoneNumber))
            {
                TempData["WarningMessage"] = $"Tài khoản {user.FullName} đã có số điện thoại.";
                return RedirectToAction(nameof(Details), new { id = user.UserId });
            }

            _context.Notifications.Add(new Notification
            {
                RecipientId = user.UserId,
                Title = "Yêu cầu cập nhật số điện thoại",
                Message = "Quản trị viên yêu cầu bạn cập nhật số điện thoại trong hồ sơ cá nhân.",
                Type = "ProfileUpdateRequested",
                IsRead = false,
                SentAt = DateTime.Now,
                RelatedEntityType = "UserProfile",
                RelatedEntityId = user.UserId
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Đã gửi thông báo yêu cầu cập nhật số điện thoại tới {user.FullName}.";
            return RedirectToAction(nameof(Details), new { id = user.UserId });
        }

        // [QUẢN LÝ TÀI KHOẢN - TẠO MỚI (GET)] Mở form tạo tài khoản mới (Admin / Technician / Lecturer)
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var model = new CreateUserViewModel
            {
                AvailableRooms = await GetAvailableRoomsAsync()
            };
            return View(model);
        }

        // [QUẢN LÝ TÀI KHOẢN - TẠO MỚI (POST)] Validate mã/email, mã hóa mật khẩu mặc định BCrypt, gán phòng & gửi mail
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateUserViewModel model)
        {
            if (ModelState.IsValid)
            {
                // Xử lý khoảng trắng và chữ hoa cho UserCode
                if (!string.IsNullOrEmpty(model.UserCode))
                {
                    model.UserCode = model.UserCode.Replace(" ", "").ToUpper();
                }

                // Xử lý Họ và tên: xóa khoảng trắng đầu cuối, chuẩn hóa khoảng cách giữa các từ
                if (!string.IsNullOrEmpty(model.FullName))
                {
                    model.FullName = model.FullName.Trim();
                    model.FullName = System.Text.RegularExpressions.Regex.Replace(model.FullName, @"\s+", " ");
                }

                // Xử lý Email: xóa khoảng trắng đầu cuối
                if (!string.IsNullOrEmpty(model.Email))
                {
                    model.Email = model.Email.Trim();
                }

                // Validate định danh theo Role
                if (model.Role == "Lecturer" && !System.Text.RegularExpressions.Regex.IsMatch(model.UserCode, @"^LEC\d+$"))
                {
                    ModelState.AddModelError("UserCode", "Mã Giảng viên phải bắt đầu bằng 'LEC' và theo sau là các chữ số (Ví dụ: LEC01).");
                    model.AvailableRooms = await GetAvailableRoomsAsync();
                    return View(model);
                }
                else if (model.Role == "Technician" && !System.Text.RegularExpressions.Regex.IsMatch(model.UserCode, @"^TECH\d+$"))
                {
                    ModelState.AddModelError("UserCode", "Mã Nhân viên phải bắt đầu bằng 'TECH' và theo sau là các chữ số (Ví dụ: TECH01).");
                    model.AvailableRooms = await GetAvailableRoomsAsync();
                    return View(model);
                }
                else if (model.Role == "Admin" && !System.Text.RegularExpressions.Regex.IsMatch(model.UserCode, @"^ADM\d+$"))
                {
                    ModelState.AddModelError("UserCode", "Mã Quản trị viên phải bắt đầu bằng 'ADM' và theo sau là các chữ số (Ví dụ: ADM01).");
                    model.AvailableRooms = await GetAvailableRoomsAsync();
                    return View(model);
                }

                // Kiểm tra trùng lặp
                if (await _context.Users.AnyAsync(u => u.Email == model.Email))
                {
                    ModelState.AddModelError("Email", "Email này đã được sử dụng.");
                    model.AvailableRooms = await GetAvailableRoomsAsync();
                    return View(model);
                }

                if (await _context.Users.AnyAsync(u => u.UserCode == model.UserCode))
                {
                    ModelState.AddModelError("UserCode", "Mã người dùng này đã tồn tại.");
                    model.AvailableRooms = await GetAvailableRoomsAsync();
                    return View(model);
                }

                string defaultPassword = "Cems@123";
                var newUser = new User
                {
                    UserCode = model.UserCode,
                    FullName = model.FullName,
                    Email = model.Email,
                    Role = model.Role,
                    PasswordHash = PRN_Project.Helpers.PasswordHelper.HashPassword(defaultPassword),
                    IsActive = true
                };

                _context.Users.Add(newUser);
                await _context.SaveChangesAsync();

                if (model.Role == "Lecturer" && model.AssignedRoomIds != null && model.AssignedRoomIds.Any())
                {
                    foreach (var roomId in model.AssignedRoomIds)
                    {
                        _context.LecturerRooms.Add(new LecturerRoom
                        {
                            UserId = newUser.UserId,
                            RoomId = roomId,
                            AssignedAt = System.DateTime.Now
                        });
                    }
                    await _context.SaveChangesAsync();
                }

                // Gửi email thông báo
                string subject = "Tài khoản CEMS của bạn đã được tạo";
                string body = $@"
                    <h3>Xin chào {model.FullName},</h3>
                    <p>Tài khoản truy cập hệ thống Quản lý thiết bị phòng học (CEMS) của bạn đã được khởi tạo thành công.</p>
                    <p><strong>Thông tin đăng nhập:</strong></p>
                    <ul>
                        <li>Email: {model.Email}</li>
                        <li>Mật khẩu mặc định: <b>{defaultPassword}</b></li>
                        <li>Vai trò: {model.Role}</li>
                    </ul>
                    <p>Vui lòng đăng nhập và đổi mật khẩu trong lần truy cập đầu tiên để bảo mật tài khoản.</p>
                    <p>Trân trọng,<br>Ban quản trị CEMS.</p>
                ";

                await _emailService.SendEmailAsync(model.Email, subject, body);
                await NotifyDataChangedAsync();

                TempData["SuccessMessage"] = "Đã tạo tài khoản và gửi email thông báo thành công.";
                return RedirectToAction(nameof(Index));
            }

            model.AvailableRooms = await GetAvailableRoomsAsync();
            return View(model);
        }
        // [QUẢN LÝ TÀI KHOẢN - CHỈNH SỬA (GET)] Mở form sửa thông tin tài khoản & phòng phụ trách
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var user = await _context.Users
                .Include(u => u.LecturerRooms)
                .FirstOrDefaultAsync(u => u.UserId == id);
            if (user == null)
            {
                return NotFound();
            }

            var model = new EditUserViewModel
            {
                UserId = user.UserId,
                UserCode = user.UserCode,
                FullName = user.FullName,
                Email = user.Email,
                Role = user.Role,
                AssignedRoomIds = user.LecturerRooms.Select(lr => lr.RoomId).ToList(),
                AvailableRooms = await GetAvailableRoomsAsync()
            };

            return View(model);
        }

        // [QUẢN LÝ TÀI KHOẢN - CHỈNH SỬA (POST)] Cập nhật vai trò, thông tin & danh sách phòng của Giảng viên
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, EditUserViewModel model)
        {
            if (id != model.UserId)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                var user = await _context.Users.Include(u => u.LecturerRooms).FirstOrDefaultAsync(u => u.UserId == id);
                if (user == null)
                {
                    return NotFound();
                }

                // Xử lý khoảng trắng và chữ hoa cho UserCode
                if (!string.IsNullOrEmpty(model.UserCode))
                {
                    model.UserCode = model.UserCode.Replace(" ", "").ToUpper();
                }

                // Xử lý Email: xóa khoảng trắng đầu cuối
                if (!string.IsNullOrEmpty(model.Email))
                {
                    model.Email = model.Email.Trim();
                }

                // Validate định danh theo Role
                if (model.Role == "Lecturer" && !System.Text.RegularExpressions.Regex.IsMatch(model.UserCode, @"^LEC\d+$"))
                {
                    ModelState.AddModelError("UserCode", "Mã Giảng viên phải bắt đầu bằng 'LEC' và theo sau là các chữ số (Ví dụ: LEC01).");
                    model.AvailableRooms = await GetAvailableRoomsAsync();
                    return View(model);
                }
                else if (model.Role == "Technician" && !System.Text.RegularExpressions.Regex.IsMatch(model.UserCode, @"^TECH\d+$"))
                {
                    ModelState.AddModelError("UserCode", "Mã Nhân viên phải bắt đầu bằng 'TECH' và theo sau là các chữ số (Ví dụ: TECH01).");
                    model.AvailableRooms = await GetAvailableRoomsAsync();
                    return View(model);
                }
                else if (model.Role == "Admin" && !System.Text.RegularExpressions.Regex.IsMatch(model.UserCode, @"^ADM\d+$"))
                {
                    ModelState.AddModelError("UserCode", "Mã Quản trị viên phải bắt đầu bằng 'ADM' và theo sau là các chữ số (Ví dụ: ADM01).");
                    model.AvailableRooms = await GetAvailableRoomsAsync();
                    return View(model);
                }

                // Kiểm tra trùng UserCode nếu thay đổi
                if (user.UserCode != model.UserCode && await _context.Users.AnyAsync(u => u.UserCode == model.UserCode))
                {
                    ModelState.AddModelError("UserCode", "Mã người dùng này đã tồn tại.");
                    model.AvailableRooms = await GetAvailableRoomsAsync();
                    return View(model);
                }

                // Xử lý chặn tự đổi Role của chính mình
                var currentUserIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (currentUserIdStr != null && int.TryParse(currentUserIdStr, out int currentUserId))
                {
                    if (currentUserId == id && user.Role != model.Role)
                    {
                        TempData["ErrorMessage"] = "Bạn không thể tự thay đổi vai trò của chính mình.";
                        return RedirectToAction(nameof(Index));
                    }
                }

                // Đổi vai trò của Kỹ thuật viên: kiểm tra sự cố đang giữ
                if (user.Role == "Technician" && model.Role != "Technician")
                {
                    var blockMessage = await ReleaseTechnicianIncidentsAsync(user.UserId);
                    if (blockMessage != null)
                    {
                        TempData["ErrorMessage"] = blockMessage;
                        return RedirectToAction(nameof(Index));
                    }
                }

                user.UserCode = model.UserCode;
                // Không cho phép đổi FullName ở đây nữa (theo yêu cầu)
                user.Role = model.Role;
                user.UpdatedAt = System.DateTime.Now;

                if (model.Role == "Lecturer")
                {
                    var existingRoomIds = user.LecturerRooms.Select(lr => lr.RoomId).ToList();
                    var newRoomIds = model.AssignedRoomIds ?? new List<int>();

                    var toRemove = user.LecturerRooms.Where(lr => !newRoomIds.Contains(lr.RoomId)).ToList();
                    var toAdd = newRoomIds.Where(id => !existingRoomIds.Contains(id)).ToList();

                    _context.LecturerRooms.RemoveRange(toRemove);
                    foreach (var roomId in toAdd)
                    {
                        _context.LecturerRooms.Add(new LecturerRoom
                        {
                            UserId = user.UserId,
                            RoomId = roomId,
                            AssignedAt = System.DateTime.Now
                        });
                    }
                }
                else
                {
                    _context.LecturerRooms.RemoveRange(user.LecturerRooms);
                }

                try
                {
                    _context.Update(user);
                    await _context.SaveChangesAsync();
                    await NotifyDataChangedAsync();

                    TempData["SuccessMessage"] = "Cập nhật tài khoản thành công.";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    ModelState.AddModelError(string.Empty, "Dữ liệu tài khoản vừa bị cập nhật đồng thời. Vui lòng tải lại trang và thử lại.");
                }
                catch (DbUpdateException)
                {
                    ModelState.AddModelError(string.Empty, "Không thể cập nhật tài khoản do trùng dữ liệu hoặc xung đột. Vui lòng kiểm tra lại.");
                }
            }

            model.AvailableRooms = await GetAvailableRoomsAsync();
            return View(model);
        }

        /// <summary>
        /// Dùng khi khóa hoặc đổi vai trò Kỹ thuật viên.
        /// - Nếu KTV đang sửa (InProgress) sự cố nào -> trả về thông báo lỗi để chặn.
        /// - Nếu KTV chỉ có sự cố chờ tiếp nhận (Pending) -> thu hồi về hàng chờ phân công.
        /// Trả về null nếu được phép tiếp tục.
        /// </summary>
        private async Task<string?> ReleaseTechnicianIncidentsAsync(int techId)
        {
            var inProgress = await _context.IncidentReports
                .Where(i => i.AssignedTo == techId && i.Status == "InProgress")
                .Select(i => i.IncidentId)
                .ToListAsync();

            if (inProgress.Any())
            {
                var codes = string.Join(", ", inProgress.Select(x => "INC-#" + x));
                return $"Không thể thực hiện vì kỹ thuật viên đang xử lý sự cố {codes}. Vui lòng đợi hoàn thành sự cố trước.";
            }

            var pending = await _context.IncidentReports
                .Where(i => i.AssignedTo == techId && i.Status == "Pending")
                .ToListAsync();

            foreach (var incident in pending)
            {
                incident.AssignedTo = null;
                incident.DueDate = null;
            }

            return null;
        }

        // [QUẢN LÝ TÀI KHOẢN - KHÓA / MỞ KHÓA] Đảo trạng thái IsActive (chặn Admin tự khóa hoặc khóa Admin khác)
        [HttpPost]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var currentUserIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (currentUserIdStr != null && int.TryParse(currentUserIdStr, out int currentUserId))
            {
                if (currentUserId == id)
                {
                    TempData["ErrorMessage"] = "Bạn không thể tự khóa/mở khóa tài khoản của chính mình.";
                    return RedirectToAction(nameof(Index));
                }
            }

            // Khóa Kỹ thuật viên: kiểm tra sự cố đang giữ
            if (user.IsActive && user.Role == "Technician")
            {
                var blockMessage = await ReleaseTechnicianIncidentsAsync(user.UserId);
                if (blockMessage != null)
                {
                    TempData["ErrorMessage"] = blockMessage;
                    return RedirectToAction(nameof(Index));
                }
            }

            user.IsActive = !user.IsActive;
            user.UpdatedAt = System.DateTime.Now;
            try
            {
                _context.Update(user);
                await _context.SaveChangesAsync();
                await NotifyDataChangedAsync();

                TempData["SuccessMessage"] = user.IsActive ? "Đã mở khóa tài khoản." : "Đã khóa tài khoản.";
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Trạng thái tài khoản vừa bị thay đổi bởi thao tác khác. Vui lòng thử lại.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi cập nhật trạng thái tài khoản.";
            }
            return RedirectToAction(nameof(Index));
        }

        private async Task<IEnumerable<RoomOptionViewModel>> GetAvailableRoomsAsync()
        {
            return await _context.Rooms
                .AsNoTracking()
                .Where(r => r.IsActive)
                .OrderBy(r => r.RoomCode)
                .Select(r => new RoomOptionViewModel
                {
                    RoomId = r.RoomId,
                    RoomCode = r.RoomCode,
                    RoomName = r.RoomName
                }).ToListAsync();
        }
    }
}
