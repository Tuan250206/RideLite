namespace MatchingService.Domain.Models;

public sealed class PricingConfigurationException : Exception
{
    public PricingConfigurationException(string message) : base(message) { }
    public PricingConfigurationException(string message, Exception innerException) : base(message, innerException) { }
}
