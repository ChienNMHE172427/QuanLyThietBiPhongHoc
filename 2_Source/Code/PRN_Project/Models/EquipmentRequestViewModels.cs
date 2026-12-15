using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace PRN_Project.Models;

public class EquipmentRequestListViewModel
{
    public string? Search { get; set; }
    public int? RoomId { get; set; }
    public int? CategoryId { get; set; }
    public string? Status { get; set; }
    public string? SortBy { get; set; }
    public string? SortDir { get; set; }

    public int CurrentPage { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int TotalItems { get; set; }

    public List<EquipmentRequestItemViewModel> Requests { get; set; } = new();
    public List<SelectListItem> Rooms { get; set; } = new();
    public List<SelectListItem> Categories { get; set; } = new();
    public List<SelectListItem> Statuses { get; set; } = new();
    public List<AvailableEquipmentOptionViewModel> AvailableEquipments { get; set; } = new();
}

public class EquipmentRequestItemViewModel
{
    public int RequestId { get; set; }
    public int RoomId { get; set; }
    public string RoomDisplayName { get; set; } = null!;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = null!;
    public int RequestedBy { get; set; }
    public string RequestedByName { get; set; } = null!;
    public string? ApprovedByName { get; set; }
    public int? AssignedTo { get; set; }
    public string? AssignedToName { get; set; }
    public int Quantity { get; set; }
    public string Reason { get; set; } = null!;
    public string Status { get; set; } = null!;
    public DateTime RequestedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? AdminNote { get; set; }
    public string? HandoverNote { get; set; }
    public int AvailableStockCount { get; set; }
    public int AvailableTransferCount { get; set; }

    public string StatusText => Status switch
    {
        "Pending" => "Chờ duyệt",
        "InProgress" => "Chờ xử lý",
        "Completed" => "Đã cấp phát",
        "Rejected" => "Đã từ chối",
        _ => Status
    };

    public string StatusBadgeClass => Status switch
    {
        "Pending" => "bg-warning-subtle text-warning border border-warning-subtle",
        "InProgress" => "bg-warning-subtle text-warning border border-warning-subtle",
        "Completed" => "bg-success-subtle text-success border border-success-subtle",
        "Rejected" => "bg-danger-subtle text-danger border border-danger-subtle",
        _ => "bg-light text-dark border"
    };
}

public class AvailableEquipmentOptionViewModel
{
    public int EquipmentId { get; set; }
    public int CategoryId { get; set; }
    public string AssetCode { get; set; } = null!;
    public string EquipmentName { get; set; } = null!;
    public string CategoryName { get; set; } = null!;
    public int? CurrentRoomId { get; set; }
    public string CurrentRoomDisplayName { get; set; } = null!;
    public bool IsInStorage => CurrentRoomId == null;
}

public class CreateEquipmentRequestViewModel
{
    [Required(ErrorMessage = "Vui lòng chọn phòng học.")]
    [Display(Name = "Phòng học")]
    public int RoomId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn loại thiết bị.")]
    [Display(Name = "Loại thiết bị")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập số lượng.")]
    [Range(1, 20, ErrorMessage = "Số lượng phải từ 1 đến 20.")]
    [Display(Name = "Số lượng")]
    public int Quantity { get; set; } = 1;

    [Required(ErrorMessage = "Vui lòng nhập lý do / mô tả nhu cầu.")]
    [StringLength(1000, ErrorMessage = "Nội dung không được vượt quá 1000 ký tự.")]
    [Display(Name = "Lý do / Nhu cầu chi tiết")]
    public string Reason { get; set; } = string.Empty;

    public List<SelectListItem> Rooms { get; set; } = new();
    public List<SelectListItem> Categories { get; set; } = new();
}

public class EditEquipmentRequestViewModel : CreateEquipmentRequestViewModel
{
    [Required]
    public int RequestId { get; set; }
}
