using LinkedInUtils.Api.DTOs;
using LinkedInUtils.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace LinkedInUtils.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CommentsController : ControllerBase
{
    private readonly ILogger<CommentsController> _logger;
    private readonly CommentService _commentService;

    public CommentsController(ILogger<CommentsController> logger, CommentService commentService)
    {
        _logger = logger;
        _commentService = commentService;
    }

    [HttpPost]
    public async Task<ActionResult<CommentResponseDto>> GenerateAsync([FromBody] CommentRequestDto request)
    {
        _logger.LogInformation("Processing comment request - text length: {TextLength}, tone: {Tone}", request.Text.Length, request.Tone);

        try
        {
            var comment = await _commentService.GenerateAsync(request.Text, request.Tone, request.Observations);
            _logger.LogInformation("Comment generated successfully");
            return Ok(new CommentResponseDto(comment));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating comment");
            return StatusCode(500, new { detail = ex.Message });
        }
    }
}
