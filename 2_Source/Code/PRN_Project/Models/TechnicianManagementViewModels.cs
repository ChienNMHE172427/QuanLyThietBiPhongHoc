using System;
using System.Collections.Generic;

namespace PRN_Project.Models
{
    public class TechnicianManagementIndexViewModel
    {
        public string? SearchTerm { get; set; }
        public string? StatusFilter { get; set; }

        // Thống kê nhanh
        public int TotalTechnicians { get; set; }
        public int AvailableCount { get; set; }
        public int PendingAcceptCount { get; set; }
        public int BusyCount { get; set; }
        public int InactiveCount { get; set; }
        public int UnassignedIncidentsCount { get; set; }
        public int OverdueRevokedCount { get; set; }

        public List<TechnicianStatusItemViewModel> Technicians { get; set; } = new();
    }

    public class TechnicianStatusItemViewModel
    {
        public int UserId { get; set; }
        public string UserCode { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public bool IsActive { get; set; }

        // Trạng thái làm việc: Available | PendingAccept | Busy | Inactive
        public string WorkStatus { get; set; } = "Available";
        public string WorkStatusText { get; set; } = "Đang rảnh";

        // Thông tin công việc hiện tại (nếu có)
        public int? CurrentIncidentId { get; set; }
        public string? CurrentRoomCode { get; set; }
        public string? CurrentEquipmentName { get; set; }
        public DateTime? CurrentDueDate { get; set; }
        public int? RemainingMinutes { get; set; }

        // Số lượng sự cố
        public int PendingCount { get; set; }
        public int InProgressCount { get; set; }
        public int ResolvedCount { get; set; }
    }

    public class TechnicianDetailsViewModel
    {
        public int UserId { get; set; }
        public string UserCode { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public bool IsActive { get; set; }
        public string WorkStatus { get; set; } = "Available";
        public string WorkStatusText { get; set; } = "Đang rảnh";

        public List<IncidentReport> CurrentIncidents { get; set; } = new();
        public List<IncidentReport> CompletedIncidents { get; set; } = new();
    }
}
