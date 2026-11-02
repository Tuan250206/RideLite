using MongoDB.Bson.Serialization.Attributes;

namespace MatchingService.Infrastructure.Models;

public sealed class PricingConfigDocument
{
    [BsonId]
    public string Id { get; set; } = string.Empty;

    [BsonElement("cost_per_km")]
    public double CostPerKm { get; set; }

    [BsonElement("cost_per_minute")]
    public double CostPerMinute { get; set; }

    [BsonElement("surge_multiplier")]
    public double SurgeMultiplier { get; set; }

    [BsonElement("toll_fee")]
    public double TollFee { get; set; }

    [BsonElement("promo_discount")]
    public double PromoDiscount { get; set; }

    [BsonElement("tax_rate")]
    public double TaxRate { get; set; }

    [BsonElement("effective_from")]
    public DateTime EffectiveFrom { get; set; }
}
