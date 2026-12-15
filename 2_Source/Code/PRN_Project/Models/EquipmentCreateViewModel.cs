using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace PRN_Project.Models
{
    public class EquipmentCreateViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập mã tài sản.")]
        [StringLength(50, ErrorMessage = "Mã tài sản không được vượt quá 50 ký tự.")]
        [RegularExpression(@"^[a-zA-Z0-9_\-]+$", ErrorMessage = "Mã tài sản chỉ gồm chữ cái, chữ số, dấu gạch ngang (-) và gạch dưới (_).")]
        [Display(Name = "Mã tài sản")]
        public string AssetCode { get; set; } = null!;

        [Required(ErrorMessage = "Vui lòng nhập tên thiết bị.")]
        [StringLength(150, ErrorMessage = "Tên thiết bị không được vượt quá 150 ký tự.")]
        [Display(Name = "Tên thiết bị")]
        public string EquipmentName { get; set; } = null!;

        [Required(ErrorMessage = "Vui lòng chọn loại thiết bị.")]
        [Display(Name = "Loại thiết bị")]
        public int CategoryId { get; set; }

        [Display(Name = "Phòng bàn giao ban đầu")]
        public int? CurrentRoomId { get; set; }

        [StringLength(100, ErrorMessage = "Số Serial không được vượt quá 100 ký tự.")]
        [Display(Name = "Số Serial (S/N)")]
        public string? SerialNumber { get; set; }

        [StringLength(150, ErrorMessage = "Hãng sản xuất không được vượt quá 150 ký tự.")]
        [Display(Name = "Hãng sản xuất")]
        public string? Manufacturer { get; set; }

        [Display(Name = "Ghi chú")]
        public string? Notes { get; set; }

        public List<SelectListItem> Categories { get; set; } = new();
        public List<SelectListItem> Rooms { get; set; } = new();
    }
}
