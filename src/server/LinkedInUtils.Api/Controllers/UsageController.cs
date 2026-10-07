using LinkedInUtils.Core;
using LinkedInUtils.Core.Dtos;
using LinkedInUtils.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace LinkedInUtils.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsageController : ControllerBase
{
    private readonly ILogger<UsageController> _logger;
    private readonly IUsageService _usageService;

    public UsageController(ILogger<UsageController> logger, IUsageService usageService)
    {
        _logger = logger;
        _usageService = usageService;
    }

    [HttpGet]
    public async Task<ActionResult<UsageDto>> GetUsageAsync([FromQuery] int days = 30)
    {
        try
        {
            return Ok(await _usageService.GetUsageAsync(days));
        }
        catch (LinkedInUtilsException ex)
        {
            _logger.LogWarning(ex, "Invalid usage period of {Days} days", days);
            return BadRequest(new { detail = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving usage for {Days} days", days);
            return StatusCode(500, new { detail = ex.Message });
        }
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<CommentGenerationDetailDto>> GetByIdAsync(int id)
    {
        try
        {
            var generation = await _usageService.GetByIdAsync(id);
            if (generation == null)
                return NotFound(new { detail = $"Comment generation with ID {id} not found" });

            return Ok(generation);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving comment generation {CommentGenerationId}", id);
            return StatusCode(500, new { detail = ex.Message });
        }
    }
}
