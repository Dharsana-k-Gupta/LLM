using GithubIssueAnalyzer.Api.Models;
using GithubIssueAnalyzer.Api.Services;
using GithubIssueAnalyzer.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace GithubIssueAnalyzer.Api.Controllers
{
    [ApiController]
    [Route("analyze")]
    public class AnalyzeController(IIssueService issueService) : ControllerBase
    {
        private readonly IIssueService _issueService = issueService;

        [HttpPost]
        /// <summary>
        /// Analyzes a GitHub repository's issues based on the provided prompt.
        /// </summary>
        public async Task<IActionResult> Post([FromBody] AnalyzeRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Repo) || string.IsNullOrWhiteSpace(request.Prompt))
                return BadRequest(new { error = "Missing or invalid 'repo' or 'prompt'" });

            try
            {
                var analysis = await _issueService.AnalyzeRepositoryAsync(request.Repo, request.Prompt);
                return Ok(new { analysis });
            }
            catch (ArgumentException ex)
            {
                return NotFound(new { error = ex.Message });
            }
            catch (LlmQuotaExceededException ex)
            {
                return StatusCode(429, new { error = "LLM quota exceeded: check your plan/billing.", details = ex.Message });
            }
            catch (LlmRateLimitException ex)
            {
                return StatusCode(429, new { error = "LLM rate-limited; please retry after delay.", retry_after_seconds = ex.RetryAfterSeconds, details = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(502, new { error = "LLM provider error: " + ex.Message });
            }
        }
    }
}