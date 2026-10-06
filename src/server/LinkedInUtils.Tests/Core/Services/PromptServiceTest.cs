using LinkedInUtils.Core;
using LinkedInUtils.Core.Dtos;
using LinkedInUtils.Core.Models;
using LinkedInUtils.Core.Prompts;
using LinkedInUtils.Core.Services;
using LinkedInUtils.Tests.Mocks;
using Microsoft.EntityFrameworkCore;

namespace LinkedInUtils.Tests.Core.Services;

[TestClass]
public class PromptServiceTest
{
    [TestMethod]
    public async Task PromptServiceTest_Update_persists_name_and_content()
    {
        var (context, service) = await CreateSeededAsync();
        await using var _ = context;
        var dto = await GetByCodeAsync(service, PromptCodes.CommentSystem);
        dto.Name = "New name";
        dto.Content = "New content";

        var saved = await service.UpdateAsync(dto);

        Assert.IsNotNull(saved);
        Assert.AreEqual("New content", saved.Content);
        var reloaded = await service.GetByIdAsync(dto.Id);
        Assert.AreEqual("New name", reloaded!.Name);
        Assert.AreEqual("New content", reloaded.Content);
    }

    [TestMethod]
    public async Task PromptServiceTest_Update_with_empty_content_throws()
    {
        var (context, service) = await CreateSeededAsync();
        await using var _ = context;
        var dto = await GetByCodeAsync(service, PromptCodes.CommentSystem);
        dto.Content = "   ";

        var exception = await Assert.ThrowsExactlyAsync<LinkedInUtilsException>(() => service.UpdateAsync(dto));

        StringAssert.Contains(exception.Message, "Content is required");
    }

    [TestMethod]
    public async Task PromptServiceTest_Update_with_empty_name_throws()
    {
        var (context, service) = await CreateSeededAsync();
        await using var _ = context;
        var dto = await GetByCodeAsync(service, PromptCodes.CommentSystem);
        dto.Name = "";

        var exception = await Assert.ThrowsExactlyAsync<LinkedInUtilsException>(() => service.UpdateAsync(dto));

        StringAssert.Contains(exception.Message, "Name is required");
    }

    [TestMethod]
    public async Task PromptServiceTest_Update_of_comment_user_without_text_placeholder_throws_and_keeps_the_old_content()
    {
        var (context, service) = await CreateSeededAsync();
        await using var _ = context;
        var dto = await GetByCodeAsync(service, PromptCodes.CommentUser);
        var originalContent = dto.Content;
        dto.Content = "No placeholder here {tone}";

        var exception = await Assert.ThrowsExactlyAsync<LinkedInUtilsException>(() => service.UpdateAsync(dto));

        StringAssert.Contains(exception.Message, "{text}");
        Assert.AreEqual(originalContent, (await service.GetByIdAsync(dto.Id))!.Content);
    }

    [TestMethod]
    public async Task PromptServiceTest_Update_of_comment_system_does_not_require_the_text_placeholder()
    {
        var (context, service) = await CreateSeededAsync();
        await using var _ = context;
        var dto = await GetByCodeAsync(service, PromptCodes.CommentSystem);
        dto.Content = "Plain system prompt";

        var saved = await service.UpdateAsync(dto);

        Assert.AreEqual("Plain system prompt", saved!.Content);
    }

    [TestMethod]
    public async Task PromptServiceTest_Update_ignores_the_code_sent_in_the_dto()
    {
        var (context, service) = await CreateSeededAsync();
        await using var _ = context;
        var dto = await GetByCodeAsync(service, PromptCodes.CommentSystem);
        dto.Code = PromptCodes.CommentUser;
        dto.Content = "Changed";

        var saved = await service.UpdateAsync(dto);

        Assert.AreEqual(PromptCodes.CommentSystem, saved!.Code);
        Assert.AreEqual(PromptCodes.CommentSystem, (await service.GetByIdAsync(dto.Id))!.Code);
        Assert.AreEqual(2, await context.Prompts.Select(p => p.Code).Distinct().CountAsync());
    }

    [TestMethod]
    public async Task PromptServiceTest_Update_of_a_missing_id_returns_null()
    {
        var (context, service) = await CreateSeededAsync();
        await using var _ = context;

        var saved = await service.UpdateAsync(new PromptDto { Id = 9999, Name = "x", Content = "{text}" });

        Assert.IsNull(saved);
    }

    [TestMethod]
    public async Task PromptServiceTest_GetAll_returns_the_two_seeded_prompts()
    {
        var (context, service) = await CreateSeededAsync();
        await using var _ = context;

        var prompts = await service.GetAllAsync();

        Assert.HasCount(2, prompts);
        CollectionAssert.AreEquivalent(
            new[] { PromptCodes.CommentSystem, PromptCodes.CommentUser },
            prompts.Select(p => p.Code).ToList());
        Assert.IsTrue(prompts.All(p => p.Id > 0 && p.Name != "" && p.Content != ""));
    }

    [TestMethod]
    public async Task PromptServiceTest_GetById_of_a_missing_id_returns_null()
    {
        var (context, service) = await CreateSeededAsync();
        await using var _ = context;

        Assert.IsNull(await service.GetByIdAsync(9999));
    }

    [TestMethod]
    public async Task PromptServiceTest_A_new_entity_gets_both_timestamps_set_to_the_save_time()
    {
        var (context, _) = await CreateSeededAsync();
        await using var _ = context;
        var before = DateTime.UtcNow;

        var prompt = new Prompt { Code = "extra", Name = "Extra", Content = "Extra content" };
        context.Prompts.Add(prompt);
        await context.SaveChangesAsync();

        var after = DateTime.UtcNow;
        Assert.AreEqual(prompt.CreatedAt, prompt.UpdatedAt);
        Assert.IsTrue(prompt.CreatedAt >= before && prompt.CreatedAt <= after);
        Assert.AreEqual(DateTimeKind.Utc, prompt.CreatedAt.Kind);
    }

    [TestMethod]
    public async Task PromptServiceTest_Update_changes_UpdatedAt_and_keeps_CreatedAt()
    {
        var (context, service) = await CreateSeededAsync();
        await using var _ = context;
        var original = await GetByCodeAsync(service, PromptCodes.CommentSystem);
        await Task.Delay(20);
        original.Content = "New content";

        var saved = await service.UpdateAsync(original);

        Assert.IsNotNull(saved);
        Assert.AreEqual(original.CreatedAt, saved.CreatedAt);
        Assert.IsTrue(saved.UpdatedAt > original.UpdatedAt);
        var reloaded = await service.GetByIdAsync(original.Id);
        Assert.AreEqual(saved.CreatedAt, reloaded!.CreatedAt);
        Assert.AreEqual(saved.UpdatedAt, reloaded.UpdatedAt);
    }

    private static async Task<(TestDbContext Context, PromptService Service)> CreateSeededAsync()
    {
        var context = new TestDbContext();
        await new PromptSeedService(context).SeedAsync();
        return (context, new PromptService(context));
    }

    private static async Task<PromptDto> GetByCodeAsync(PromptService service, string code) =>
        (await service.GetAllAsync()).Single(p => p.Code == code);
}
