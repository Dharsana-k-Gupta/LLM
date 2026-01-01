using GithubIssueAnalyzer.Api.Data;
using GithubIssueAnalyzer.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace GithubIssueAnalyzer.Api.Repositories
{
    public interface IIssueRepository
    {
        Task SaveIssuesAsync(string repo, IEnumerable<IssueEntity> issues);
        Task<IEnumerable<IssueEntity>> GetIssuesByRepoAsync(string repo);
    }

    public class IssueRepository(AppDbContext db) : IIssueRepository
    {
        private readonly AppDbContext _db = db;

        public async Task SaveIssuesAsync(string repo, IEnumerable<IssueEntity> issues)
        {
            foreach (var issue in issues)
            {
                // Upsert: avoid duplicates
                var existing = await _db.Issues.SingleOrDefaultAsync(i => i.Repo == repo && i.GitHubId == issue.GitHubId);
                if (existing == null)
                {
                    _db.Issues.Add(issue);
                }
                else
                {
                    existing.Title = issue.Title;
                    existing.Body = issue.Body;
                    existing.HtmlUrl = issue.HtmlUrl;
                    existing.CreatedAt = issue.CreatedAt;
                }
            }

            await _db.SaveChangesAsync();
        }

        public async Task<IEnumerable<IssueEntity>> GetIssuesByRepoAsync(string repo)
        {
            return await _db.Issues.Where(i => i.Repo == repo).OrderByDescending(i => i.CreatedAt).ToListAsync();
        }
    }
}