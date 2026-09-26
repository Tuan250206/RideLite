using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MatchingService.Models;

public class Driver
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("DriverId")]
    public string DriverId { get; set; } = string.Empty;

    [BsonElement("Name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("IsAvailable")]
    public bool IsAvailable { get; set; } = true;

    [BsonElement("Latitude")]
    public double Latitude { get; set; }

    [BsonElement("Longitude")]
    public double Longitude { get; set; }
}