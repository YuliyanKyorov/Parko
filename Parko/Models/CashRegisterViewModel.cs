namespace Parko.Models;

public class CashRegisterViewModel
{
    public CashRegisterShift Shift { get; set; } = new();

    public List<CashRegisterShift> PreviousShifts { get; set; } = [];

    public bool CanReset { get; set; }
}
