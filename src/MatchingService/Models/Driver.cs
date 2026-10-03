using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MatchingService.Models;

public class Driver
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    // Dùng làm DriverId khi publish event / trả về client
    [BsonElement("driverId")]
    public string DriverId { get; set; } = string.Empty;

    [BsonElement("fullName")]
    public string FullName { get; set; } = string.Empty;

    [BsonElement("phone")]
    public string Phone { get; set; } = string.Empty;

    [BsonElement("vehicleType")]
    public string VehicleType { get; set; } = "Car";

    [BsonElement("licensePlate")]
    public string LicensePlate { get; set; } = string.Empty;

    // true = Available, false = Busy
    [BsonElement("isAvailable")]
    public bool IsAvailable { get; set; } = true;

    // GeoJSON Point: [longitude, latitude]
    [BsonElement("location")]
    public GeoJsonPoint<GeoJson2DGeographicCoordinates>? Location { get; set; }

    [BsonElement("rating")]
    public double Rating { get; set; } = 5.0;

    [BsonElement("lastUpdated")]
    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
}