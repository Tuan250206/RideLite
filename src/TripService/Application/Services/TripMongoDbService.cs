// using MongoDB.Driver;
// using TripService.Domain;

// namespace TripService.Application.Services;

// public class TripMongoDbService
// {
//     private readonly IMongoCollection<Trip> _tripsCollection;

//     public TripMongoDbService(IConfiguration configuration)
//     {
//         var mongoClient = new MongoClient(configuration.GetConnectionString("MongoDb"));
//         var mongoDatabase = mongoClient.GetDatabase("SwiftRideDb");
//         _tripsCollection = mongoDatabase.GetCollection<Trip>("Trips");
//     }

//     public async Task CreateTripAsync(Trip trip) =>
//         await _tripsCollection.InsertOneAsync(trip);

//     public async Task<Trip?> GetTripByIdAsync(Guid id) =>
//         await _tripsCollection.Find(x => x.Id == id).FirstOrDefaultAsync();

//     public async Task UpdateTripAsync(Trip trip) =>
//         await _tripsCollection.ReplaceOneAsync(x => x.Id == trip.Id, trip);
// }