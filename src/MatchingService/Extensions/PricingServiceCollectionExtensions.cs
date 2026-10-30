using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using Pricing.Application.Interfaces;
using Pricing.Application.Services;
using Pricing.Domain.Services;
using Pricing.Domain.Strategies;
using Pricing.Infrastructure.Repositories;

namespace MatchingService.Extensions;

public static class PricingServiceCollectionExtensions
{
    public static IServiceCollection AddPricingModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration["Pricing:Mongo:ConnectionString"]
            ?? configuration["MongoDbSettings:ConnectionString"]
            ?? "mongodb://localhost:27017";
        var databaseName = configuration["Pricing:Mongo:DatabaseName"]
            ?? configuration["MongoDbSettings:DatabaseName"]
            ?? "MatchDB";
        var collectionName = configuration["Pricing:Mongo:CollectionName"] ?? "PricingConfigs";
        var defaultStrategy = configuration["Pricing:DefaultStrategy"] ?? "Standard";
        var roundingScale = configuration.GetValue<int?>("Pricing:Rounding:Scale") ?? 2;
        var roundingModeName = configuration["Pricing:Rounding:Mode"] ?? nameof(MidpointRounding.AwayFromZero);

        if (!Enum.TryParse<MidpointRounding>(roundingModeName, true, out var roundingMode)
            || !Enum.IsDefined(roundingMode))
            throw new InvalidOperationException("Pricing:Rounding:Mode is not a supported MidpointRounding value.");
        if (string.IsNullOrWhiteSpace(databaseName) || string.IsNullOrWhiteSpace(collectionName))
            throw new InvalidOperationException("Pricing Mongo database and collection names are required.");

        services.AddSingleton<IMongoClient>(_ => new MongoClient(connectionString));
        services.AddSingleton(provider => provider.GetRequiredService<IMongoClient>().GetDatabase(databaseName));
        services.AddSingleton<IPricingConfigRepository>(provider => new MongoPricingConfigRepository(
            provider.GetRequiredService<IMongoDatabase>(), collectionName));
        services.AddSingleton<IPricingStrategy, StandardPricingStrategy>();
        services.AddSingleton<IPricingStrategy, SurgePricingStrategy>();
        services.AddSingleton<IPricingStrategy, PromoPricingStrategy>();
        services.AddSingleton<IPricingStrategyResolver, PricingStrategyResolver>();
        services.AddSingleton(_ => new RoundingPolicy(roundingScale, roundingMode));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(provider => new QuotePricingService(
            provider.GetRequiredService<IPricingConfigRepository>(),
            provider.GetRequiredService<IPricingStrategyResolver>(),
            provider.GetRequiredService<RoundingPolicy>(),
            provider.GetRequiredService<TimeProvider>(),
            defaultStrategy));

        return services;
    }
}
