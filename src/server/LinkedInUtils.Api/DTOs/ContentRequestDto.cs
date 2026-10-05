using System.ComponentModel.DataAnnotations;

namespace LinkedInUtils.Api.DTOs;

public record ContentRequestDto
{
    [Required]
    public string Url { get; init; } = string.Empty;
}
