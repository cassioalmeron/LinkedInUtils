using System.Text.RegularExpressions;
using LinkedInUtils.Core.Prompts;
using OpenAI.Chat;

namespace LinkedInUtils.Core.Services;

public class CommentService
{
    private const string DefaultModel = "gpt-3.5-turbo";

    private static readonly Regex PlaceholderPattern = new(@"\{(text|tone|observations)\}", RegexOptions.Compiled);

    private readonly IPromptService _promptService;
    private readonly ChatClient _chatClient;

    public CommentService(IPromptService promptService)
    {
        _promptService = promptService;

        var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new LinkedInUtilsException("OPENAI_API_KEY is missing. Set it as an environment variable.");

        var model = Environment.GetEnvironmentVariable("OPENAI_MODEL");
        if (string.IsNullOrWhiteSpace(model))
            model = DefaultModel;

        _chatClient = new ChatClient(model, apiKey);
    }

    public static string BuildUserPrompt(string template, string text, string? tone, string? observations) =>
        PlaceholderPattern.Replace(template, match => match.Groups[1].Value switch
        {
            "text" => text ?? string.Empty,
            "tone" => tone ?? string.Empty,
            _ => observations ?? string.Empty
        });

    public async Task<string> GenerateAsync(string text, string? tone, string? observations)
    {
        var systemPrompt = await _promptService.GetContentByCodeAsync(PromptCodes.CommentSystem);
        var userTemplate = await _promptService.GetContentByCodeAsync(PromptCodes.CommentUser);
        var userPrompt = BuildUserPrompt(userTemplate, text, tone, observations);

        var completion = await _chatClient.CompleteChatAsync(
            new SystemChatMessage(systemPrompt),
            new UserChatMessage(userPrompt));

        return completion.Value.Content[0].Text;
    }
}
