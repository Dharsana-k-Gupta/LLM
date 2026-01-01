using GithubIssueAnalyzer.Api.Repositories;
using GithubIssueAnalyzer.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace GithubIssueAnalyzer.Api.Controllers
{
    [ApiController]
    [Route("debug")]
    public class DebugController : ControllerBase
    {
        private readonly IIssueRepository _repo;
        private readonly ILocalAnalyzer _local;

        public DebugController(IIssueRepository repo, ILocalAnalyzer local)
        {
            _repo = repo;
            _local = local;
        }

        [HttpGet("local-analyze")]
        public async Task<IActionResult> LocalAnalyze([FromQuery] string repo, [FromQuery] string prompt)
        {
            if (string.IsNullOrWhiteSpace(repo) || string.IsNullOrWhiteSpace(prompt))
                return BadRequest(new { error = "Missing repo or prompt" });

            var issues = (await _repo.GetIssuesByRepoAsync(repo)).ToList();
            var res = await _local.AnalyzeLocallyAsync(prompt, issues);
            return Ok(new { analysis = res });
        }
    }
}
