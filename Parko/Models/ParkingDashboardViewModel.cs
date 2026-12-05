namespace Parko.Models;

public class ParkingDashboardViewModel
{
    public List<int> ParkingSpaces { get; set; } = [];

    public List<int> AvailableSpaces { get; set; } = [];

    public List<int> OccupiedSpaces { get; set; } = [];

    public List<int> VipOccupiedSpaces { get; set; } = [];

    public ParkingSpaceMapViewModel SpaceMap { get; set; } = new();

    public ParkCarViewModel CustomerParking { get; set; } = new();

    public CheckInViewModel AdminCheckIn { get; set; } = new();

    public PagedList<Car> MyCars { get; set; } = PagedList<Car>.Create([], 1, 1);

    // All active vehicles of the customer, regardless of search and page.
    public List<Car> ActiveCars { get; set; } = [];

    public bool HasHistory { get; set; }

    public bool IsAdmin { get; set; }
}
