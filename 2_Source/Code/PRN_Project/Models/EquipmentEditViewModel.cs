using System.ComponentModel.DataAnnotations;

namespace PRN_Project.Models
{
    public class EquipmentEditViewModel
    {
        [Required]
        public int EquipmentId { get; set; }

        // Các thông tin cố định — chỉ hiển thị, không cho sửa tay từ form Edit
        [Display(Name = "Mã tài sản")]
        public string AssetCode { get; set; } = string.Empty;

        [Display(Name = "Loại thiết bị")]
        public string CategoryName { get; set; } = string.Empty;

        [Display(Name = "Trạng thái")]
        public string Status { get; set; } = string.Empty;

        public string StatusDisplayText => Status switch
        {
            "InUse" => "Đang sử dụng",
            "PendingRepair" => "Chờ sửa chữa",
            "UnderMaintenance" => "Đang bảo trì ngoài",
            "ProposedDisposal" => "Đề xuất thanh lý",
            "Disposed" => "Đã thanh lý",
            _ => Status
        };

        // Các thông tin được phép chỉnh sửa
        [Required(ErrorMessage = "Vui lòng nhập tên thiết bị.")]
        [StringLength(150, ErrorMessage = "Tên thiết bị không được vượt quá 150 ký tự.")]
        [Display(Name = "Tên thiết bị")]
        public string EquipmentName { get; set; } = null!;

        [StringLength(100, ErrorMessage = "Số Serial không được vượt quá 100 ký tự.")]
        [Display(Name = "Số Serial (S/N)")]
        public string? SerialNumber { get; set; }

        [StringLength(150, ErrorMessage = "Hãng sản xuất không được vượt quá 150 ký tự.")]
        [Display(Name = "Hãng sản xuất")]
        public string? Manufacturer { get; set; }

        [Display(Name = "Ghi chú")]
        public string? Notes { get; set; }
    }
}
