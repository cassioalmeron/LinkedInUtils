namespace LinkedInUtils.Core.Dtos;

public record CommentGenerationDetailDto(
    int Id,
    DateTime CreatedAt,
    string Model,
    string? Tone,
    int? InputTokens,
    int? OutputTokens,
    decimal? Cost,
    int DurationMs,
    bool Succeeded,
    string? ErrorMessage,
    string Text,
    string? Observations,
    string? Comment);
