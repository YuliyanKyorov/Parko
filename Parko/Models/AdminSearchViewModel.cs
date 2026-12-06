namespace Parko.Models;

public class AdminSearchViewModel
{
    public const int MaximumResultsPerCategory = 100;

    public string Search { get; set; } = "";
    public string Category { get; set; } = "All";

    public List<RegisteredUserViewModel> Users { get; set; } = new();
    public List<Car> Cars { get; set; } = new();
    public List<ParkingSpace> ParkingSpaces { get; set; } = new();
    public List<Client> Clients { get; set; } = new();
    public List<CashRegisterPayment> Payments { get; set; } = new();
    public List<VipCarRecord> VipCarRecords { get; set; } = new();
}
