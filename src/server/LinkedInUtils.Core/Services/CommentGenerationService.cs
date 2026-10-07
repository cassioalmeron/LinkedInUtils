using LinkedInUtils.Core.Models;
using LinkedInUtils.Core.Usage;

namespace LinkedInUtils.Core.Services;

public class CommentGenerationService(LinkedInUtilsDbContext dbContext) : ICommentGenerationService
{
    public async Task RecordAsync(
        string model,
        string text,
        string? tone,
        string? observations,
        string? comment,
        int? inputTokens,
        int? outputTokens,
        int durationMs,
        bool succeeded,
        string? errorMessage)
    {
        var cost = inputTokens is not null && outputTokens is not null
            ? ModelPricing.CalculateCost(model, inputTokens.Value, outputTokens.Value)
            : null;

        dbContext.CommentGenerations.Add(new CommentGeneration
        {
            Model = model,
            Tone = tone,
            Text = text,
            Observations = observations,
            Comment = comment,
            InputTokens = inputTokens,
            OutputTokens = outputTokens,
            Cost = cost,
            DurationMs = durationMs,
            Succeeded = succeeded,
            ErrorMessage = errorMessage
        });

        await dbContext.SaveChangesAsync();
    }
}
