namespace LinkedInUtils.Core.Dtos;

public record UsageDto(DateTime From, DateTime To, UsageTotalsDto Totals, List<CommentGenerationDto> Recent);
