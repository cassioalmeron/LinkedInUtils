using LinkedInUtils.Core.Dtos;

namespace LinkedInUtils.Core.Services;

public interface IPromptService
{
    Task<string> GetContentByCodeAsync(string code);

    Task<List<PromptDto>> GetAllAsync();

    Task<PromptDto?> GetByIdAsync(int id);

    Task<PromptDto?> UpdateAsync(PromptDto dto);
}
