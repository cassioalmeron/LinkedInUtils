namespace LinkedInUtils.Core.Services;

public interface IPromptSeedService
{
    /// <summary>
    /// Inserts the prompts whose code is missing; existing rows are never overwritten.
    /// </summary>
    Task SeedAsync();
}
