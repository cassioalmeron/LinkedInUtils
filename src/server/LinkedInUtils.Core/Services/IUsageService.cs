using LinkedInUtils.Core.Dtos;

namespace LinkedInUtils.Core.Services;

public interface IUsageService
{
    Task<UsageDto> GetUsageAsync(int days);
    Task<CommentGenerationDetailDto?> GetByIdAsync(int id);
}
