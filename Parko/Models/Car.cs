using System.ComponentModel.DataAnnotations;

namespace Parko.Models
{
    public class Car
    {
        public int Id { get; set; }
        [Required]
        [RegularExpression(@"^[A-Z\u0410-\u042F0-9]{4,12}$")]
        public string Vehicle { get; set; } = "";
        [Required]
        public string Model { get; set; } = "";
        public DateTime EntryTime { get; set; }
        public DateTime? ReleaseTime { get; set; }
        public decimal? Price { get; set; }
        public int ParkingSpaceId { get; set; }
        public ParkingSpace? ParkingSpace { get; set; }
        public string? OwnerUserId { get; set; }
        public ApplicationUser? Owner { get; set; }
        public bool IsVip { get; set; }
        public bool UsedPoint { get; set; }
        public DateTime? VipExitRequestedAt { get; set; }
        public DateTime? VipBarrierOpenedAt { get; set; }
        public string? PaymentRequestMethod { get; set; }
        public DateTime? PaymentRequestedAt { get; set; }
        public DateTime? PaymentApprovedAt { get; set; }
        public decimal? PaymentQuote { get; set; }
        public DateTime? PaymentRejectedAt { get; set; }
        public DateTime? PaymentCompletedAt { get; set; }
        public DateTime? PaymentBarrierOpenedAt { get; set; }
        public DateTime? AdminBarrierOpenUntilUtc { get; set; }
        public DateTime? AdminManualBarrierOpenedAtUtc { get; set; }

    }
}
