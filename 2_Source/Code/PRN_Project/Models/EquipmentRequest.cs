using System;
using System.ComponentModel.DataAnnotations;

namespace PRN_Project.Models;

public partial class EquipmentRequest
{
    public int RequestId { get; set; }

    public int RoomId { get; set; }

    public int CategoryId { get; set; }

    public int RequestedBy { get; set; }

    public int? ApprovedBy { get; set; }

    public int? AssignedTo { get; set; }

    public int Quantity { get; set; } = 1;

    public string Reason { get; set; } = null!;

    public string Status { get; set; } = "Pending";

    public DateTime RequestedAt { get; set; }

    public DateTime? DecidedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public string? AdminNote { get; set; }

    public string? HandoverNote { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public virtual Room Room { get; set; } = null!;

    public virtual EquipmentCategory Category { get; set; } = null!;

    public virtual User RequestedByNavigation { get; set; } = null!;

    public virtual User? ApprovedByNavigation { get; set; }

    public virtual User? AssignedToNavigation { get; set; }
}
