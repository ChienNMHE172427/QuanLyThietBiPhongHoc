using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace PRN_Project.Models;

public class RoomEquipmentViewModel
{
    public int? SelectedRoomId { get; set; }

    public string? SelectedRoomName { get; set; }

    public RoomOptionViewModel? SelectedRoom { get; set; }

    public int PendingEquipmentRequestCount { get; set; }

    public List<RoomOptionViewModel> ActiveRooms { get; set; } = new();

    public List<RoomEquipmentItemViewModel> Equipments { get; set; } = new();

    public List<SelectListItem> Categories { get; set; } = new();
}

public class RoomOptionViewModel
{
    public int RoomId { get; set; }

    public string RoomCode { get; set; } = null!;

    public string RoomName { get; set; } = null!;

    public string? Location { get; set; }

    public string? RoomType { get; set; }

    public int? Capacity { get; set; }

    public int EquipmentCount { get; set; }

    public int BrokenEquipmentCount { get; set; }

    public string DisplayName => string.Equals(RoomCode, RoomName, System.StringComparison.OrdinalIgnoreCase)
        ? RoomCode
        : $"{RoomCode} - {RoomName}";
}

public class RoomEquipmentItemViewModel
{
    public int EquipmentId { get; set; }

    public string AssetCode { get; set; } = null!;

    public string EquipmentName { get; set; } = null!;

    public string CategoryName { get; set; } = null!;

    public string Status { get; set; } = null!;

    public bool HasPendingIncident { get; set; }

    public int? PendingIncidentId { get; set; }

    public bool CanReportIncident => Status == "InUse" && !HasPendingIncident;

    public string StatusText => HasPendingIncident || Status == "PendingRepair"
        ? "Đang chờ xử lý"
        : Status == "InUse"
            ? "Đang sử dụng"
            : Status == "UnderMaintenance"
                ? "Đang bảo trì"
                : Status == "ProposedDisposal"
                    ? "Đề xuất thanh lý"
                    : Status == "Disposed"
                        ? "Đã thanh lý"
                        : Status;

    public string StatusBadgeClass => HasPendingIncident || Status == "PendingRepair"
        ? "bg-warning-subtle text-warning border"
        : Status == "InUse"
            ? "bg-success-subtle text-success border"
            : Status == "UnderMaintenance"
                ? "bg-info-subtle text-info border"
                : "bg-light text-dark border";
}
