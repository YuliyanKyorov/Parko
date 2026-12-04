using System.ComponentModel.DataAnnotations;

namespace Parko.Models;

public class VipClientEditViewModel
{
    public int Id { get; set; }

    [Required, StringLength(50)]
    public string FirstName { get; set; } = "";

    [Required, StringLength(50)]
    public string LastName { get; set; } = "";

    [Required, StringLength(120)]
    public string Address { get; set; } = "";

    [Required, StringLength(60)]
    public string City { get; set; } = "";

    [Required, StringLength(60)]
    public string Country { get; set; } = "";

    [Required, StringLength(16), RegularExpression(@"^\+?[0-9 ]{7,15}$", ErrorMessage = "Enter a valid phone number.")]
    public string Phone { get; set; } = "";

    [Required, StringLength(254), EmailAddress]
    public string Email { get; set; } = "";

    [EnumDataType(typeof(VipSubscriptionPlan))]
    public VipSubscriptionPlan Plan { get; set; } = VipSubscriptionPlan.Vip40;

    public int CurrentMonthlyPoints { get; set; }

    public int CurrentAddedPoints { get; set; }

    [Range(0, 1_000_000)]
    public int AdditionalPointsToAdd { get; set; }
}
