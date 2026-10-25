using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace NotificationService.Models;

public sealed class NotificationRecord
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public Guid Id { get; init; }

    public required string UserId { get; init; }
    public required string Title { get; init; }
    public required string Message { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public bool IsRead { get; init; }
    public string? CorrelationId { get; init; }
}
