using LinkedInUtils.Api.DTOs;
using LinkedInUtils.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace LinkedInUtils.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ContentController : ControllerBase
{
    private readonly ILogger<ContentController> _logger;
    private readonly LinkedInContentService _contentService;

    public ContentController(ILogger<ContentController> logger, LinkedInContentService contentService)
    {
        _logger = logger;
        _contentService = contentService;
    }

    [HttpPost]
    public async Task<ActionResult<ContentResponseDto>> GetAsync([FromBody] ContentRequestDto request)
    {
        _logger.LogInformation("Content endpoint called");

        try
        {
            var content = await _contentService.GetContentAsync(request.Url);
            _logger.LogInformation("Content extracted successfully, length: {Length} characters", content.Length);
            return Ok(new ContentResponseDto(content));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error extracting content");
            return StatusCode(500, new { detail = ex.Message });
        }
    }
}
