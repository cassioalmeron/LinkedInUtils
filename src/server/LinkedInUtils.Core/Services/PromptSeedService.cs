using LinkedInUtils.Core.Prompts;
using Microsoft.EntityFrameworkCore;

namespace LinkedInUtils.Core.Services;

public class PromptSeedService(LinkedInUtilsDbContext dbContext) : IPromptSeedService
{
    public async Task SeedAsync()
    {
        var existingCodes = await dbContext.Prompts.Select(p => p.Code).ToHashSetAsync();

        var missing = PromptSeed.Prompts
            .Where(p => !existingCodes.Contains(p.Code))
            .Select(p => p with { });

        dbContext.Prompts.AddRange(missing);
        await dbContext.SaveChangesAsync();
    }
}
