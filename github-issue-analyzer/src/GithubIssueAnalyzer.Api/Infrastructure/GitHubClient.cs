using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using System.Net;
using GithubIssueAnalyzer.Api.Config;

namespace GithubIssueAnalyzer.Api.Infrastructure
{
    public interface IGitHubClient
    {
        Task<IEnumerable<GitHubIssueDto>> FetchOpenIssuesAsync(string repo);
    }

    public sealed class GitHubClient(IHttpClientFactory httpFactory, IOptions<GitHubOptions> options, ILogger<GitHubClient> logger) : IGitHubClient
    {
        private readonly IHttpClientFactory _httpFactory = httpFactory;
        private readonly string? _token = options?.Value?.Token ?? Environment.GetEnvironmentVariable("GITHUB_TOKEN");
        private readonly ILogger<GitHubClient> _logger = logger;

        public async Task<IEnumerable<GitHubIssueDto>> FetchOpenIssuesAsync(string repo)
        {
            repo = repo?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(repo) || !repo.Contains('/'))
                throw new ArgumentException("Invalid repo format; expected 'owner/repo'");

            var client = _httpFactory.CreateClient();
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github.v3+json"));
            if (!string.IsNullOrWhiteSpace(_token))
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);

            var page = 1;
            var perPage = 100;
            var results = new List<GitHubIssueDto>();
            while (true)
            {
                var url = $"https://api.github.com/repos/{repo}/issues?state=open&per_page={perPage}&page={page}";
                var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Add("User-Agent", "GithubIssueAnalyzer/1.0");

                _logger.LogDebug("Fetching GitHub issues from {Url}", url);
                var resp = await client.SendAsync(req);
                var status = resp.StatusCode;

                if (!resp.IsSuccessStatusCode)
                {
                    var errorBody = await resp.Content.ReadAsStringAsync();
                    _logger.LogWarning("GitHub API request to {Url} failed with {Status}: {Body}", url, status, Truncate(errorBody, 1000));

                    if (status == HttpStatusCode.NotFound)
                        throw new ArgumentException($"Repository '{repo}' not found or not accessible (GitHub returned 404). Check the repo name and token.");

                    if (status == HttpStatusCode.Unauthorized || status == HttpStatusCode.Forbidden)
                        throw new InvalidOperationException($"GitHub authentication/authorization failed ({status}). Check your token and scopes.");

                    throw new InvalidOperationException($"GitHub API returned {status}: {Truncate(errorBody, 200)}");
                }

                var content = await resp.Content.ReadAsStringAsync();
                var issues = JsonSerializer.Deserialize<List<GitHubIssueDto>>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<GitHubIssueDto>();

                // Exclude pull requests
                issues = issues.Where(i => i.PullRequest == null).ToList();
                if (issues.Count == 0) break;

                results.AddRange(issues);

                if (issues.Count < perPage) break; // last page
                page++;
            }

            _logger.LogInformation("Fetched {Count} open issues for {Repo}", results.Count, repo);
            return results;
        }

        private static string Truncate(string? s, int max)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Length <= max ? s : string.Concat(s.AsSpan(0, max), "...");
        }
    }
}