using LinkedInUtils.Core.Dtos;
using LinkedInUtils.Core.Models;
using LinkedInUtils.Core.Prompts;
using Microsoft.EntityFrameworkCore;

namespace LinkedInUtils.Core.Services;

public class PromptService(LinkedInUtilsDbContext dbContext) : IPromptService
{
    private const string TextPlaceholder = "{text}";

    public async Task<string> GetContentByCodeAsync(string code)
    {
        var content = await dbContext.Prompts
            .AsNoTracking()
            .Where(p => p.Code == code)
            .Select(p => p.Content)
            .FirstOrDefaultAsync();

        return content ?? throw new LinkedInUtilsException($"Prompt '{code}' was not found in the database.");
    }

    public async Task<List<PromptDto>> GetAllAsync() =>
        await dbContext.Prompts
            .AsNoTracking()
            .OrderBy(p => p.Id)
            .Select(p => new PromptDto
            {
                Id = p.Id,
                Code = p.Code,
                Name = p.Name,
                Content = p.Content,
                CreatedAt = p.CreatedAt,
                UpdatedAt = p.UpdatedAt
            })
            .ToListAsync();

    public async Task<PromptDto?> GetByIdAsync(int id) =>
        await dbContext.Prompts
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new PromptDto
            {
                Id = p.Id,
                Code = p.Code,
                Name = p.Name,
                Content = p.Content,
                CreatedAt = p.CreatedAt,
                UpdatedAt = p.UpdatedAt
            })
            .FirstOrDefaultAsync();

    public async Task<PromptDto?> UpdateAsync(PromptDto dto)
    {
        var prompt = await dbContext.Prompts.FirstOrDefaultAsync(p => p.Id == dto.Id);
        if (prompt == null)
            return null;

        Validate(prompt.Code, dto);

        prompt.Name = dto.Name;
        prompt.Content = dto.Content;
        await dbContext.SaveChangesAsync();

        return ToDto(prompt);
    }

    private static void Validate(string code, PromptDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new LinkedInUtilsException("Name is required.");

        if (string.IsNullOrWhiteSpace(dto.Content))
            throw new LinkedInUtilsException("Content is required.");

        if (code == PromptCodes.CommentUser && !dto.Content.Contains(TextPlaceholder))
            throw new LinkedInUtilsException($"The content of the '{code}' prompt must contain the {TextPlaceholder} placeholder.");
    }

    private static PromptDto ToDto(Prompt prompt) =>
        new()
        {
            Id = prompt.Id,
            Code = prompt.Code,
            Name = prompt.Name,
            Content = prompt.Content,
            CreatedAt = prompt.CreatedAt,
            UpdatedAt = prompt.UpdatedAt
        };
}
