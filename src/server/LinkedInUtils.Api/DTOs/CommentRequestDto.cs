using System.ComponentModel.DataAnnotations;

namespace LinkedInUtils.Api.DTOs;

public record CommentRequestDto
{
    [Required]
    public string Text { get; init; } = string.Empty;

    public string? Tone { get; init; }

    public string? Observations { get; init; }
}
