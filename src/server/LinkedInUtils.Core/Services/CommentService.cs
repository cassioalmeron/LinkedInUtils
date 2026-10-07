using System.Diagnostics;
using System.Text.RegularExpressions;
using LinkedInUtils.Core.Prompts;
using Microsoft.Extensions.Logging;
using OpenAI.Chat;

namespace LinkedInUtils.Core.Services;

public class CommentService
{
    private const string DefaultModel = "gpt-3.5-turbo";
    private const int ErrorMessageMaxLength = 1000;

    private static readonly Regex PlaceholderPattern = new(@"\{(text|tone|observations)\}", RegexOptions.Compiled);

    private readonly IPromptService _promptService;
    private readonly ICommentGenerationService _commentGenerationService;
    private readonly ILogger<CommentService> _logger;
    private readonly ChatClient _chatClient;
    private readonly string _model;

    public CommentService(
        IPromptService promptService,
        ICommentGenerationService commentGenerationService,
        ILogger<CommentService> logger)
    {
        _promptService = promptService;
        _commentGenerationService = commentGenerationService;
        _logger = logger;

        var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new LinkedInUtilsException("OPENAI_API_KEY is missing. Set it as an environment variable.");

        var model = Environment.GetEnvironmentVariable("OPENAI_MODEL");
        if (string.IsNullOrWhiteSpace(model))
            model = DefaultModel;

        _model = model;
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

        var stopwatch = Stopwatch.StartNew();
        ChatCompletion completion;

        try
        {
            completion = (await _chatClient.CompleteChatAsync(
                new SystemChatMessage(systemPrompt),
                new UserChatMessage(userPrompt))).Value;
        }
        catch (Exception ex)
        {
            var errorMessage = ex.Message.Length > ErrorMessageMaxLength
                ? ex.Message[..ErrorMessageMaxLength]
                : ex.Message;

            await TryRecordAsync(text, tone, observations, null, null, null, stopwatch, false, errorMessage);
            throw;
        }

        var comment = completion.Content[0].Text;

        await TryRecordAsync(
            text, tone, observations, comment,
            completion.Usage.InputTokenCount, completion.Usage.OutputTokenCount,
            stopwatch, true, null);

        return comment;
    }

    private async Task TryRecordAsync(
        string text,
        string? tone,
        string? observations,
        string? comment,
        int? inputTokens,
        int? outputTokens,
        Stopwatch stopwatch,
        bool succeeded,
        string? errorMessage)
    {
        try
        {
            await _commentGenerationService.RecordAsync(
                _model, text, tone, observations, comment, inputTokens, outputTokens,
                (int)stopwatch.ElapsedMilliseconds, succeeded, errorMessage);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not record the comment generation usage");
        }
    }
}
