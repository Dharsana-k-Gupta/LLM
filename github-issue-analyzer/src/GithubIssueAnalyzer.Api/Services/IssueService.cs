using GithubIssueAnalyzer.Api.Infrastructure;
using GithubIssueAnalyzer.Api.Models;
using GithubIssueAnalyzer.Api.Repositories;
using GithubIssueAnalyzer.Api.Config;

namespace GithubIssueAnalyzer.Api.Services
{
    public interface IIssueService
    {
        Task<ScanResult> ScanRepositoryAsync(string repo);
        Task<string> AnalyzeRepositoryAsync(string repo, string prompt);
    }

    public class IssueService(IGitHubClient gitHubClient, IIssueRepository repo, ILlmClient llmClient, ILogger<IssueService> logger, ILocalAnalyzer localAnalyzer, Microsoft.Extensions.Options.IOptions<FeaturesOptions> features) : IIssueService
    {
        private readonly IGitHubClient _gitHubClient = gitHubClient;
        private readonly IIssueRepository _repo = repo;
        private readonly ILlmClient _llmClient = llmClient;
        private readonly ILogger<IssueService> _logger = logger;
        private readonly ILocalAnalyzer _localAnalyzer = localAnalyzer;
        private readonly FeaturesOptions _features = features?.Value ?? new FeaturesOptions();

        public async Task<ScanResult> ScanRepositoryAsync(string repo)
        {
            var issues = await _gitHubClient.FetchOpenIssuesAsync(repo);
            var entities = issues.Select(i => new Models.IssueEntity
            {
                GitHubId = i.Id,
                Repo = repo,
                Title = i.Title,
                Body = i.Body,
                HtmlUrl = i.Html_Url,
                CreatedAt = i.Created_At
            }).ToList();

            await _repo.SaveIssuesAsync(repo, entities);
            return new ScanResult(entities.Count, true);
        }

        public async Task<string> AnalyzeRepositoryAsync(string repo, string prompt)
        {
            var issues = (await _repo.GetIssuesByRepoAsync(repo)).ToList();
            if (issues.Count == 0)
                throw new ArgumentException("Repository not scanned or no issues cached for this repo.");

            // Build context chunks to respect LLM context size (simple char-based chunking)
            var maxChunkChars = 1200000; // rough heuristic
            var current = new List<string>();
            var chunks = new List<string>();

            foreach (var issue in issues)
            {
                var piece = $"Title: {issue.Title}\nUrl: {issue.HtmlUrl}\nCreatedAt: {issue.CreatedAt:O}\nBody:\n{issue.Body}\n\n";
                if (current.Sum(s => s.Length) + piece.Length > maxChunkChars)
                {
                    chunks.Add(string.Join('\n', current));
                    current.Clear();
                }
                current.Add(piece);
            }
            if (current.Count != 0) chunks.Add(string.Join('\n', current));

            try
            {
                var analysis = await _llmClient.AnalyzeAsync(prompt, chunks);
                return analysis;
            }
            catch (LlmQuotaExceededException qex)
            {
                _logger.LogWarning("LLM quota exceeded: {Message}", qex.Message);
                if (_features.UseLocalLlmFallback)
                {
                    _logger.LogInformation("Using local analyzer fallback due to quota");
                    return await _localAnalyzer.AnalyzeLocallyAsync(prompt, issues);
                }
                throw;
            }
            catch (LlmRateLimitException rex)
            {
                _logger.LogWarning("LLM rate limited: {Message}", rex.Message);
                if (_features.UseLocalLlmFallback)
                {
                    _logger.LogInformation("Using local analyzer fallback due to rate-limit");
                    return await _localAnalyzer.AnalyzeLocallyAsync(prompt, issues);
                }
                throw;
            }
        }
    }
}