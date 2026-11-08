namespace MatchingService.Application.DTOs;

public class CreateDriverRequest
{
    public string DriverId { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string VehicleType { get; set; } = "Car4";

    public string LicensePlate { get; set; } = string.Empty;

    public bool IsAvailable { get; set; } = true;

    public DriverLocationRequest Location { get; set; } = new();

    public double Rating { get; set; } = 5.0;
}

public class DriverLocationRequest
{
    public string Type { get; set; } = "Point";

    public double[] Coordinates { get; set; } = Array.Empty<double>();
}