using GithubIssueAnalyzer.Api.Models;
using GithubIssueAnalyzer.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace GithubIssueAnalyzer.Api.Controllers
{
    [ApiController]
    [Route("scan")]
    public class ScanController(IIssueService issueService) : ControllerBase
    {
        private readonly IIssueService _issueService = issueService;

        [HttpPost]
        /// <summary>
        /// Scans a GitHub repository's issues and caches them.
        /// </summary>
        public async Task<IActionResult> Post([FromBody] ScanRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Repo))
                return BadRequest(new { error = "Missing or invalid 'repo' (owner/repo)" });

            try
            {
                var result = await _issueService.ScanRepositoryAsync(request.Repo);

                return Ok(new
                {
                    repo = request.Repo,
                    issues_fetched = result.IssuesFetched,
                    cached_successfully = result.CachedSuccessfully
                });
            }
            catch (ArgumentException ex)
            {
                return NotFound(new { error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(502, new { error = "GitHub provider error: " + ex.Message });
            }
        }
    }
}