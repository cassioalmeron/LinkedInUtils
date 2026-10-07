namespace LinkedInUtils.Core.Dtos;

public record CommentGenerationDto(
    int Id,
    DateTime CreatedAt,
    string Model,
    string? Tone,
    int? InputTokens,
    int? OutputTokens,
    decimal? Cost,
    int DurationMs,
    bool Succeeded,
    string? ErrorMessage);
