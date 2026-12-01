namespace Parko.Models;

public class CashRegisterShift
{
    public int Id { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime? ClosedAt { get; set; }

    public decimal Total { get; set; }

    public List<CashRegisterPayment> Payments { get; set; } = new List<CashRegisterPayment>();
}

