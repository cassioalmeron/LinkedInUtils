namespace LinkedInUtils.Core.Dtos;

public record UsageTotalsDto(int Calls, int Failed, long InputTokens, long OutputTokens, decimal Cost);
