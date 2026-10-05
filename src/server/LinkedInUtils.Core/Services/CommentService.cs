using OpenAI.Chat;

namespace LinkedInUtils.Core.Services;

public class CommentService
{
    private const string DefaultModel = "gpt-3.5-turbo";

    private static readonly string SystemPrompt = """
        You are a helpful assistant that generates comments for a given text.
        The comments should be in the same language as the text, even though the observations are in a different language.
        """.ReplaceLineEndings("\n");

    private readonly ChatClient _chatClient;

    public CommentService()
    {
        var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new LinkedInUtilsException("OPENAI_API_KEY is missing. Set it as an environment variable.");

        var model = Environment.GetEnvironmentVariable("OPENAI_MODEL");
        if (string.IsNullOrWhiteSpace(model))
            model = DefaultModel;

        _chatClient = new ChatClient(model, apiKey);
    }

    public static string BuildUserPrompt(string text, string? tone, string? observations) =>
        $"""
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
        """.ReplaceLineEndings("\n");

    public async Task<string> Generate(string text, string? tone, string? observations)
    {
        var userPrompt = BuildUserPrompt(text, tone, observations);

        var completion = await _chatClient.CompleteChatAsync(
            new SystemChatMessage(SystemPrompt),
            new UserChatMessage(userPrompt));

        return completion.Value.Content[0].Text;
    }
}
