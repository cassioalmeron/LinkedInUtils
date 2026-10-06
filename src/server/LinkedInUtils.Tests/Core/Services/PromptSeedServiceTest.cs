using LinkedInUtils.Core.Prompts;
using LinkedInUtils.Core.Services;
using LinkedInUtils.Tests.Mocks;
using Microsoft.EntityFrameworkCore;

namespace LinkedInUtils.Tests.Core.Services;

[TestClass]
public class PromptSeedServiceTest
{
    [TestMethod]
    public async Task PromptSeedServiceTest_Seed_inserts_both_prompt_codes()
    {
        await using var context = new TestDbContext();
        var seedService = new PromptSeedService(context);

        await seedService.SeedAsync();

        var codes = await context.Prompts.Select(p => p.Code).OrderBy(c => c).ToListAsync();
        CollectionAssert.AreEqual(new[] { PromptCodes.CommentSystem, PromptCodes.CommentUser }, codes);
    }

    [TestMethod]
    public async Task PromptSeedServiceTest_Seeding_twice_keeps_two_rows()
    {
        await using var context = new TestDbContext();
        var seedService = new PromptSeedService(context);

        await seedService.SeedAsync();
        await seedService.SeedAsync();

        Assert.AreEqual(2, await context.Prompts.CountAsync());
    }

    [TestMethod]
    public async Task PromptSeedServiceTest_An_edited_prompt_is_not_overwritten_by_the_seed()
    {
        await using var context = new TestDbContext();
        var seedService = new PromptSeedService(context);
        await seedService.SeedAsync();
        var prompt = await context.Prompts.SingleAsync(p => p.Code == PromptCodes.CommentUser);
        prompt.Content = "Edited {text}";
        await context.SaveChangesAsync();

        await seedService.SeedAsync();

        var reloaded = await context.Prompts.AsNoTracking().SingleAsync(p => p.Code == PromptCodes.CommentUser);
        Assert.AreEqual("Edited {text}", reloaded.Content);
        Assert.AreEqual(2, await context.Prompts.CountAsync());
    }

    [TestMethod]
    public async Task PromptSeedServiceTest_A_deleted_prompt_is_restored_by_the_seed()
    {
        await using var context = new TestDbContext();
        var seedService = new PromptSeedService(context);
        await seedService.SeedAsync();
        var prompt = await context.Prompts.SingleAsync(p => p.Code == PromptCodes.CommentSystem);
        context.Prompts.Remove(prompt);
        await context.SaveChangesAsync();

        await seedService.SeedAsync();

        var restored = await context.Prompts.AsNoTracking().SingleAsync(p => p.Code == PromptCodes.CommentSystem);
        Assert.AreEqual(PromptSeed.Prompts.Single(p => p.Code == PromptCodes.CommentSystem).Content, restored.Content);
    }
}
