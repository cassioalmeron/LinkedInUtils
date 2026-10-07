namespace LinkedInUtils.Core.Models;

public record CommentGeneration : EntityBase
{
    public string Model { get; set; } = string.Empty;
    public string? Tone { get; set; }
    public string Text { get; set; } = string.Empty;
    public string? Observations { get; set; }
    public string? Comment { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    public decimal? Cost { get; set; }
    public int DurationMs { get; set; }
    public bool Succeeded { get; set; }
    public string? ErrorMessage { get; set; }
}
