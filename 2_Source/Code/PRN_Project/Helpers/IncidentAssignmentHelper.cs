using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using PRN_Project.Hubs;
using PRN_Project.Models;

namespace PRN_Project.Helpers
{
    public static class IncidentAssignmentHelper
    {
        public const int DefaultAcceptMinutes = 30;

        /// <summary>
        /// Kiểm tra các sự cố đã giao cho Kỹ thuật viên nhưng quá hạn tiếp nhận (DueDate < hiện tại).
        /// Phương án A: Tự động thu hồi phân công về hàng chờ và gửi thông báo cho Admin + KTV.
        /// </summary>
        public static async Task<int> CheckAndRevokeOverdueIncidentsAsync(AppDbContext context, IHubContext<CemsHub>? hubContext = null)
        {
            var now = DateTime.Now;

            var overdueIncidents = await context.IncidentReports
                .Include(i => i.AssignedToNavigation)
                .Include(i => i.Equipment)
                .Include(i => i.Room)
                .Where(i => i.Status == "Pending"
                         && i.AssignedTo != null
                         && i.DueDate != null
                         && i.DueDate < now)
                .ToListAsync();

            if (!overdueIncidents.Any())
            {
                return 0;
            }

            var admins = await context.Users
                .Where(u => u.Role == "Admin" && u.IsActive)
                .ToListAsync();

            foreach (var incident in overdueIncidents)
            {
                var oldTechId = incident.AssignedTo!.Value;
                var oldTechName = incident.AssignedToNavigation?.FullName ?? "Kỹ thuật viên";
                var assetCode = incident.Equipment?.AssetCode ?? $"#{incident.EquipmentId}";
                var roomCode = incident.Room?.RoomCode ?? $"#{incident.RoomId}";

                // Thu hồi phân công và đánh dấu quá hạn để ưu tiên giao lại
                incident.AssignedTo = null;
                incident.DueDate = null;
                incident.IsOverdue = true;

                // Thông báo cho Kỹ thuật viên bị thu hồi việc
                context.Notifications.Add(new Notification
                {
                    RecipientId = oldTechId,
                    Title = "Thu hồi sự cố do quá hạn tiếp nhận",
                    Message = $"Sự cố INC-#{incident.IncidentId} (thiết bị {assetCode}, phòng {roomCode}) đã bị thu hồi tự động vì quá thời hạn tiếp nhận.",
                    Type = "IncidentAssigned",
                    IsRead = false,
                    SentAt = now,
                    RelatedEntityType = "IncidentReport",
                    RelatedEntityId = incident.IncidentId
                });

                // Thông báo cho tất cả Admin để giao lại cho KTV khác
                foreach (var admin in admins)
                {
                    context.Notifications.Add(new Notification
                    {
                        RecipientId = admin.UserId,
                        Title = "KTV không tiếp nhận sự cố đúng hạn",
                        Message = $"KTV {oldTechName} không tiếp nhận sự cố INC-#{incident.IncidentId} (phòng {roomCode}) đúng hạn. Hệ thống đã tự động thu hồi về hàng chờ.",
                        Type = "IncidentAssigned",
                        IsRead = false,
                        SentAt = now,
                        RelatedEntityType = "IncidentReport",
                        RelatedEntityId = incident.IncidentId
                    });
                }
            }

            try
            {
                await context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                context.ChangeTracker.Clear();
                return 0;
            }
            catch (DbUpdateException)
            {
                context.ChangeTracker.Clear();
                return 0;
            }

            if (hubContext != null)
            {
                await hubContext.Clients.All.SendAsync("DataChanged");
            }

            return overdueIncidents.Count;
        }
    }
}
