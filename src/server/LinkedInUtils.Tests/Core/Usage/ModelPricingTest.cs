using LinkedInUtils.Core.Usage;

namespace LinkedInUtils.Tests.Core.Usage;

[TestClass]
public class ModelPricingTest
{
    [TestMethod]
    public void ModelPricingTest_A_known_model_is_priced_per_million_input_and_output_tokens()
    {
        var cost = ModelPricing.CalculateCost("gpt-3.5-turbo", 1_000_000, 1_000_000);

        Assert.AreEqual(2.00m, cost);
    }

    [TestMethod]
    public void ModelPricingTest_A_small_call_costs_a_fraction_of_a_cent()
    {
        var cost = ModelPricing.CalculateCost("gpt-3.5-turbo", 512, 74);

        Assert.AreEqual(0.000367m, cost);
    }

    [TestMethod]
    public void ModelPricingTest_An_unknown_model_has_no_cost()
    {
        var cost = ModelPricing.CalculateCost("some-future-model", 100, 100);

        Assert.IsNull(cost);
    }

    [TestMethod]
    public void ModelPricingTest_The_model_lookup_ignores_case()
    {
        var cost = ModelPricing.CalculateCost("GPT-3.5-Turbo", 1_000_000, 0);

        Assert.AreEqual(0.50m, cost);
    }

    [TestMethod]
    public void ModelPricingTest_Zero_tokens_cost_zero_for_a_known_model()
    {
        var cost = ModelPricing.CalculateCost("gpt-3.5-turbo", 0, 0);

        Assert.AreEqual(0m, cost);
    }
}
