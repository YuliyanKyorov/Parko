namespace Parko.Models;

public class ParkingSpaceStatusViewModel
{
    public int Id { get; set; }

    public bool IsOccupied { get; set; }

    public bool IsVip { get; set; }

    public string? Vehicle { get; set; }

    public string? Model { get; set; }
}
