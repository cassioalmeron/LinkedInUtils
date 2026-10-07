using LinkedInUtils.Core.Dtos;
using Microsoft.EntityFrameworkCore;

namespace LinkedInUtils.Core.Services;

public class UsageService(LinkedInUtilsDbContext dbContext) : IUsageService
{
    private const int MinDays = 1;
    private const int MaxDays = 365;
    private const int RecentLimit = 50;

    public async Task<UsageDto> GetUsageAsync(int days)
    {
        if (days is < MinDays or > MaxDays)
            throw new LinkedInUtilsException($"days must be between {MinDays} and {MaxDays}.");

        var to = DateTime.UtcNow;
        var from = to.AddDays(-days);

        var inPeriod = dbContext.CommentGenerations
            .AsNoTracking()
            .Where(c => c.CreatedAt >= from && c.CreatedAt <= to);

        var totals = await inPeriod
            .GroupBy(_ => 1)
            .Select(g => new UsageTotalsDto(
                g.Count(),
                g.Count(c => !c.Succeeded),
                g.Sum(c => (long)(c.InputTokens ?? 0)),
                g.Sum(c => (long)(c.OutputTokens ?? 0)),
                g.Sum(c => c.Cost ?? 0m)))
            .FirstOrDefaultAsync() ?? new UsageTotalsDto(0, 0, 0, 0, 0m);

        var recent = await inPeriod
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .Take(RecentLimit)
            .Select(c => new CommentGenerationDto(
                c.Id,
                c.CreatedAt,
                c.Model,
                c.Tone,
                c.InputTokens,
                c.OutputTokens,
                c.Cost,
                c.DurationMs,
                c.Succeeded,
                c.ErrorMessage))
            .ToListAsync();

        return new UsageDto(from, to, totals, recent);
    }

    public async Task<CommentGenerationDetailDto?> GetByIdAsync(int id) =>
        await dbContext.CommentGenerations
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CommentGenerationDetailDto(
                c.Id,
                c.CreatedAt,
                c.Model,
                c.Tone,
                c.InputTokens,
                c.OutputTokens,
                c.Cost,
                c.DurationMs,
                c.Succeeded,
                c.ErrorMessage,
                c.Text,
                c.Observations,
                c.Comment))
            .FirstOrDefaultAsync();
}
