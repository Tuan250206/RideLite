using MongoDB.Bson;
using MongoDB.Driver;
using NotificationService.Models;

namespace NotificationService.Services;

public interface INotificationStore
{
    Task<bool> SaveAsync(NotificationRecord notification, CancellationToken cancellationToken);
}

public sealed class NotificationStore : INotificationStore
{
    private readonly IMongoClient _mongoClient;
    private readonly IMongoCollection<NotificationRecord> _notifications;

    public NotificationStore(IMongoClient mongoClient, IConfiguration configuration)
    {
        _mongoClient = mongoClient;
        var databaseName = configuration["MongoDB:Database"] ?? "SwiftRideNotifications";
        _notifications = mongoClient.GetDatabase(databaseName)
            .GetCollection<NotificationRecord>("Notifications");
    }

    public Task EnsureIndexesAsync(CancellationToken cancellationToken = default)
    {
        var index = new CreateIndexModel<NotificationRecord>(
            Builders<NotificationRecord>.IndexKeys
                .Ascending(notification => notification.UserId)
                .Descending(notification => notification.CreatedAtUtc));

        return _notifications.Indexes.CreateOneAsync(index, cancellationToken: cancellationToken);
    }

    public async Task<bool> SaveAsync(NotificationRecord notification, CancellationToken cancellationToken)
    {
        var updates = Builders<NotificationRecord>.Update
            .SetOnInsert(item => item.UserId, notification.UserId)
            .SetOnInsert(item => item.Title, notification.Title)
            .SetOnInsert(item => item.Message, notification.Message)
            .SetOnInsert(item => item.CreatedAtUtc, notification.CreatedAtUtc)
            .SetOnInsert(item => item.IsRead, notification.IsRead)
            .SetOnInsert(item => item.CorrelationId, notification.CorrelationId);

        var result = await _notifications.UpdateOneAsync(
            item => item.Id == notification.Id,
            updates,
            new UpdateOptions { IsUpsert = true },
            cancellationToken);

        return result.UpsertedId is not null;
    }

    public Task<List<NotificationRecord>> GetForUserAsync(
        string userId,
        int take,
        CancellationToken cancellationToken) =>
        _notifications.Find(notification => notification.UserId == userId)
            .SortByDescending(notification => notification.CreatedAtUtc)
            .Limit(take)
            .ToListAsync(cancellationToken);

    public async Task<bool> MarkAsReadAsync(
        string userId,
        Guid notificationId,
        CancellationToken cancellationToken)
    {
        var filter = Builders<NotificationRecord>.Filter.And(
            Builders<NotificationRecord>.Filter.Eq(notification => notification.UserId, userId),
            Builders<NotificationRecord>.Filter.Eq(notification => notification.Id, notificationId));
        var update = Builders<NotificationRecord>.Update.Set(notification => notification.IsRead, true);
        var result = await _notifications.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    public Task PingAsync(CancellationToken cancellationToken) =>
        _mongoClient.GetDatabase("admin")
            .RunCommandAsync<BsonDocument>(
                new BsonDocument("ping", 1),
                cancellationToken: cancellationToken);
}
