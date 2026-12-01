namespace Parko.Models;

public class CashRegisterPayment
{
    public int Id { get; set; }

    public int CashRegisterShiftId { get; set; }

    public CashRegisterShift CashRegisterShift { get; set; } = null!;

    public string Vehicle { get; set; } = "";

    public string Model { get; set; } = "";

    public string? UserName { get; set; }

    public decimal Amount { get; set; }

    public string PaymentMethod { get; set; } = "CASH";

    public DateTime PaidAt { get; set; }
}
