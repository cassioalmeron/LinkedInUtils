namespace LinkedInUtils.Core.Services;

public interface ICommentGenerationService
{
    /// <summary>
    /// Inserts one row for a comment generation call. The cost is computed from the model and the
    /// tokens; it stays null when the call failed or the model has no known price.
    /// </summary>
    Task RecordAsync(
        string model,
        string text,
        string? tone,
        string? observations,
        string? comment,
        int? inputTokens,
        int? outputTokens,
        int durationMs,
        bool succeeded,
        string? errorMessage);
}
