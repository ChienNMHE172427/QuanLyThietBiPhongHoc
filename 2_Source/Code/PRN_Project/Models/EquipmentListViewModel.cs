using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace PRN_Project.Models
{
    public class EquipmentListViewModel
    {
        public string? Search { get; set; }
        public int? CategoryId { get; set; }
        public int? RoomId { get; set; }
        public string? Status { get; set; }
        public int? ExpandCategoryId { get; set; }
        public bool IsFiltering { get; set; }
        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int PageSize { get; set; } = 10;

        public List<EquipmentListItemViewModel> Equipments { get; set; } = new();
        public List<CategoryEquipmentGroupViewModel> CategoryGroups { get; set; } = new();

        public List<SelectListItem> Categories { get; set; } = new();
        public List<SelectListItem> Rooms { get; set; } = new();
        public List<SelectListItem> Statuses { get; set; } = new();
    }

    public class CategoryEquipmentGroupViewModel
    {
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = null!;
        public string? Description { get; set; }
        public int TotalActiveCount { get; set; }
        public List<EquipmentListItemViewModel> Equipments { get; set; } = new();
    }

    public class EquipmentListItemViewModel
    {
        public int EquipmentId { get; set; }
        public int CategoryId { get; set; }
        public string AssetCode { get; set; } = null!;
        public string EquipmentName { get; set; } = null!;
        public string CategoryName { get; set; } = null!;
        public string RoomDisplayName { get; set; } = "Chưa gán";
        public string Status { get; set; } = null!;
        public bool IsActive { get; set; } = true;
        public DateOnly? WarrantyExpiry { get; set; }
    }
}
