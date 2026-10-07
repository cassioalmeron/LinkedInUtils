namespace LinkedInUtils.Core.Usage;

public static class ModelPricing
{
    private const decimal TokensPerPrice = 1_000_000m;

    // USD per 1M tokens: (input, output). Source: OpenAI pricing, 06/10/2026.
    private static readonly Dictionary<string, (decimal Input, decimal Output)> Prices =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["gpt-3.5-turbo"] = (0.50m, 1.50m),
        };

    /// <summary>
    /// Cost in USD of a call, or null when the model has no known price.
    /// </summary>
    public static decimal? CalculateCost(string model, int inputTokens, int outputTokens)
    {
        if (!Prices.TryGetValue(model, out var price))
            return null;

        return (inputTokens * price.Input + outputTokens * price.Output) / TokensPerPrice;
    }
}
