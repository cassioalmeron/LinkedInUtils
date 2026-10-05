using LinkedInUtils.Core.Services;

namespace LinkedInUtils.Tests.Core.Services;

[TestClass]
public class CommentServiceTest
{
    [TestMethod]
    public void CommentServiceTest_The_user_prompt_wraps_text_tone_and_observations_in_their_tags()
    {
        var prompt = CommentService.BuildUserPrompt("Great post about AI", "Friendly", "Mention my book");

        Assert.Contains("<Content>\n  Great post about AI\n</Content>", prompt);
        Assert.Contains("<Tone>\n  Friendly\n</Tone>", prompt);
        Assert.Contains("<Observations>\n  Mention my book\n</Observations>", prompt);
    }

    [TestMethod]
    public void CommentServiceTest_The_user_prompt_matches_the_legacy_python_prompt_exactly()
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

        var prompt = CommentService.BuildUserPrompt("Some text", "Formal", "Be brief");

        Assert.AreEqual(expected, prompt);
    }

    [TestMethod]
    public void CommentServiceTest_A_missing_tone_and_observations_leave_their_tags_empty()
    {
        var prompt = CommentService.BuildUserPrompt("Some text", null, null);

        Assert.Contains("<Tone>\n  \n</Tone>", prompt);
        Assert.Contains("<Observations>\n  \n</Observations>", prompt);
    }
}
