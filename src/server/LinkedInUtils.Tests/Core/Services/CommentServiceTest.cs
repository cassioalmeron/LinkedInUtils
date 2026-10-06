using LinkedInUtils.Core;
using LinkedInUtils.Core.Prompts;
using LinkedInUtils.Core.Services;
using LinkedInUtils.Tests.Mocks;
using Microsoft.EntityFrameworkCore;

namespace LinkedInUtils.Tests.Core.Services;

[TestClass]
public class CommentServiceTest
{
    [TestMethod]
    public async Task CommentServiceTest_The_user_prompt_wraps_text_tone_and_observations_in_their_tags()
    {
        await using var context = new TestDbContext();
        await new PromptSeedService(context).SeedAsync();
        var template = await new PromptService(context).GetContentByCodeAsync(PromptCodes.CommentUser);

        var prompt = CommentService.BuildUserPrompt(template, "Great post about AI", "Friendly", "Mention my book");

        Assert.Contains("<Content>\n  Great post about AI\n</Content>", prompt);
        Assert.Contains("<Tone>\n  Friendly\n</Tone>", prompt);
        Assert.Contains("<Observations>\n  Mention my book\n</Observations>", prompt);
    }

    [TestMethod]
    public async Task CommentServiceTest_The_user_prompt_matches_the_legacy_python_prompt_exactly()
    {
        var expected = "Please generate a professional LinkedIn comment for the following post:\n"
            + "\n"
            + "<Content>\n"
            + "  Some text\n"
            + "</Content>\n"
            + "<Tone>\n"
            + "  Formal\n"
            + "</Tone>\n"
            + "<Observations>\n"
            + "  Be brief\n"
            + "</Observations>\n"
            + "\n"
            + "Please provide a single, well-crafted comment that would be appropriate for LinkedIn.";
        await using var context = new TestDbContext();
        await new PromptSeedService(context).SeedAsync();
        var template = await new PromptService(context).GetContentByCodeAsync(PromptCodes.CommentUser);

        var prompt = CommentService.BuildUserPrompt(template, "Some text", "Formal", "Be brief");

        Assert.AreEqual(expected, prompt);
    }

    [TestMethod]
    public async Task CommentServiceTest_A_missing_tone_and_observations_leave_their_tags_empty()
    {
        await using var context = new TestDbContext();
        await new PromptSeedService(context).SeedAsync();
        var template = await new PromptService(context).GetContentByCodeAsync(PromptCodes.CommentUser);

        var prompt = CommentService.BuildUserPrompt(template, "Some text", null, null);

        Assert.Contains("<Tone>\n  \n</Tone>", prompt);
        Assert.Contains("<Observations>\n  \n</Observations>", prompt);
    }

    [TestMethod]
    public async Task CommentServiceTest_An_edited_template_is_the_one_used_to_build_the_prompt()
    {
        await using var context = new TestDbContext();
        await new PromptSeedService(context).SeedAsync();
        var userPrompt = await context.Prompts.SingleAsync(p => p.Code == PromptCodes.CommentUser);
        userPrompt.Content = "Reply to {text} in a {tone} way. {observations}";
        await context.SaveChangesAsync();
        var template = await new PromptService(context).GetContentByCodeAsync(PromptCodes.CommentUser);

        var prompt = CommentService.BuildUserPrompt(template, "the post", "kind", "be short");

        Assert.AreEqual("Reply to the post in a kind way. be short", prompt);
    }

    [TestMethod]
    public async Task CommentServiceTest_A_missing_prompt_code_throws_with_the_code_in_the_message()
    {
        await using var context = new TestDbContext();
        var promptService = new PromptService(context);

        var exception = await Assert.ThrowsExactlyAsync<LinkedInUtilsException>(
            () => promptService.GetContentByCodeAsync(PromptCodes.CommentSystem));

        Assert.Contains(PromptCodes.CommentSystem, exception.Message);
    }

    [TestMethod]
    public async Task CommentServiceTest_Placeholders_inside_the_post_text_are_inserted_verbatim()
    {
        await using var context = new TestDbContext();
        await new PromptSeedService(context).SeedAsync();
        var template = await new PromptService(context).GetContentByCodeAsync(PromptCodes.CommentUser);

        var prompt = CommentService.BuildUserPrompt(template, "Use {tone} and {observations} here", "Formal", "Be brief");

        Assert.Contains("<Content>\n  Use {tone} and {observations} here\n</Content>", prompt);
        Assert.Contains("<Tone>\n  Formal\n</Tone>", prompt);
        Assert.Contains("<Observations>\n  Be brief\n</Observations>", prompt);
    }
}
