using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Parko.Models;

public class VipPoint
{
    public const int MaximumMonthlyPoints = 80;

    public int Id { get; set; }
    public int ClientId { get; set; }
    public VipSubscriptionPlan Plan { get; set; } = VipSubscriptionPlan.Vip40;
    [Range(0, MaximumMonthlyPoints)]
    public int Points { get; set; } = (int)VipSubscriptionPlan.Vip40;
    [Range(0, int.MaxValue)]
    public int AddedPoints { get; set; }
    public DateTime LastReset { get; set; } = DateTime.Now;
    public bool LowPointsAlertPending { get; set; }
    public bool LowPointsAlertSent { get; set; }

    [NotMapped]
    public int PlanAllowance => (int)Plan;

    [NotMapped]
    public long TotalAvailablePoints => (long)Points + AddedPoints;

    [NotMapped]
    public int ChargingDays =>
        (int)Math.Ceiling((new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).AddMonths(1) - DateTime.Now).TotalDays);
}

public enum VipSubscriptionPlan
{
    [Display(Name = "VIP 40")]
    Vip40 = 40,
    [Display(Name = "VIP 60")]
    Vip60 = 60,
    [Display(Name = "VIP 80")]
    Vip80 = 80
}
