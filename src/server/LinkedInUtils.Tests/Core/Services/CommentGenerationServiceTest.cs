using LinkedInUtils.Core.Services;
using LinkedInUtils.Tests.Mocks;
using Microsoft.EntityFrameworkCore;

namespace LinkedInUtils.Tests.Core.Services;

[TestClass]
public class CommentGenerationServiceTest
{
    [TestMethod]
    public async Task CommentGenerationServiceTest_A_successful_call_is_stored_with_input_output_tokens_and_cost()
    {
        await using var context = new TestDbContext();
        var service = new CommentGenerationService(context);

        await service.RecordAsync(
            "gpt-3.5-turbo", "The post", "Friendly", "Mention my book", "Nice post!",
            1000, 200, 1830, true, null);

        var row = await context.CommentGenerations.AsNoTracking().SingleAsync();
        Assert.AreEqual("gpt-3.5-turbo", row.Model);
        Assert.AreEqual("The post", row.Text);
        Assert.AreEqual("Friendly", row.Tone);
        Assert.AreEqual("Mention my book", row.Observations);
        Assert.AreEqual("Nice post!", row.Comment);
        Assert.AreEqual(1000, row.InputTokens);
        Assert.AreEqual(200, row.OutputTokens);
        Assert.AreEqual(0.0008m, row.Cost);
        Assert.AreEqual(1830, row.DurationMs);
        Assert.IsTrue(row.Succeeded);
        Assert.IsNull(row.ErrorMessage);
        Assert.AreNotEqual(default, row.CreatedAt);
        Assert.AreNotEqual(default, row.UpdatedAt);
    }

    [TestMethod]
    public async Task CommentGenerationServiceTest_A_failed_call_keeps_the_input_and_leaves_output_tokens_and_cost_empty()
    {
        await using var context = new TestDbContext();
        var service = new CommentGenerationService(context);

        await service.RecordAsync(
            "gpt-3.5-turbo", "The post", null, null, null,
            null, null, 420, false, "Invalid API key");

        var row = await context.CommentGenerations.AsNoTracking().SingleAsync();
        Assert.AreEqual("The post", row.Text);
        Assert.IsNull(row.Comment);
        Assert.IsNull(row.InputTokens);
        Assert.IsNull(row.OutputTokens);
        Assert.IsNull(row.Cost);
        Assert.IsFalse(row.Succeeded);
        Assert.AreEqual("Invalid API key", row.ErrorMessage);
    }

    [TestMethod]
    public async Task CommentGenerationServiceTest_A_model_without_a_price_is_stored_with_tokens_and_no_cost()
    {
        await using var context = new TestDbContext();
        var service = new CommentGenerationService(context);

        await service.RecordAsync(
            "some-future-model", "The post", null, null, "A comment",
            100, 20, 500, true, null);

        var row = await context.CommentGenerations.AsNoTracking().SingleAsync();
        Assert.AreEqual(100, row.InputTokens);
        Assert.IsNull(row.Cost);
    }
}
