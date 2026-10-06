using LinkedInUtils.Core.Models;

namespace LinkedInUtils.Core.Prompts;

public static class PromptSeed
{
    public static IReadOnlyList<Prompt> Prompts { get; } =
    [
        new Prompt
        {
            Code = PromptCodes.CommentSystem,
            Name = "Comment - system prompt",
            Content = """
                You are a helpful assistant that generates comments for a given text.
                The comments should be in the same language as the text, even though the observations are in a different language.
                """.ReplaceLineEndings("\n")
        },
        new Prompt
        {
            Code = PromptCodes.CommentUser,
            Name = "Comment - user prompt",
            Content = """
                Please generate a professional LinkedIn comment for the following post:

                <Content>
                  {text}
                </Content>
                <Tone>
                  {tone}
                </Tone>
                <Observations>
                  {observations}
                </Observations>

                Please provide a single, well-crafted comment that would be appropriate for LinkedIn.
                """.ReplaceLineEndings("\n")
        }
    ];
}
