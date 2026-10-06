using LinkedInUtils.Core;
using LinkedInUtils.Core.Dtos;
using LinkedInUtils.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace LinkedInUtils.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PromptsController : ControllerBase
{
    private readonly ILogger<PromptsController> _logger;
    private readonly IPromptService _promptService;

    public PromptsController(ILogger<PromptsController> logger, IPromptService promptService)
    {
        _logger = logger;
        _promptService = promptService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<PromptDto>>> GetAllAsync()
    {
        try
        {
            return Ok(await _promptService.GetAllAsync());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving all prompts");
            return StatusCode(500, new { detail = ex.Message });
        }
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<PromptDto>> GetByIdAsync(int id)
    {
        try
        {
            var prompt = await _promptService.GetByIdAsync(id);
            if (prompt == null)
                return NotFound(new { detail = $"Prompt with ID {id} not found" });

            return Ok(prompt);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving prompt {PromptId}", id);
            return StatusCode(500, new { detail = ex.Message });
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<PromptDto>> UpdateAsync(int id, [FromBody] PromptDto promptDto)
    {
        try
        {
            if (!ModelState.IsValid)
                return BadRequest(new { detail = "Invalid request body." });

            promptDto.Id = id;
            var prompt = await _promptService.UpdateAsync(promptDto);
            if (prompt == null)
                return NotFound(new { detail = $"Prompt with ID {id} not found" });

            return Ok(prompt);
        }
        catch (LinkedInUtilsException ex)
        {
            _logger.LogWarning(ex, "Validation failed while updating prompt {PromptId}", id);
            return BadRequest(new { detail = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating prompt {PromptId}", id);
            return StatusCode(500, new { detail = ex.Message });
        }
    }
}
