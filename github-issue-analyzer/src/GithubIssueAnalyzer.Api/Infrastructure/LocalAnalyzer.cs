using GithubIssueAnalyzer.Api.Models;
using System.Text.RegularExpressions;

namespace GithubIssueAnalyzer.Api.Infrastructure
{
    public interface ILocalAnalyzer
    {
        Task<string> AnalyzeLocallyAsync(string prompt, IEnumerable<IssueEntity> issues);
    }

    public class LocalAnalyzer : ILocalAnalyzer
    {
        public Task<string> AnalyzeLocallyAsync(string prompt, IEnumerable<IssueEntity> issues)
        {
            // Very small heuristic-based analysis: count issues, recent issues, top words in titles
            var total = issues.Count();
            if (total == 0)
                return Task.FromResult("No cached issues available for this repository.");

            var recent = issues.OrderByDescending(i => i.CreatedAt).Take(10).ToList();
            var recentTitles = recent.Select(i => i.Title ?? string.Empty);

            // Simple word frequency
            var wordCounts = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in recentTitles)
            {
                foreach (Match m in Regex.Matches(t, "\\w+"))
                {
                    var w = m.Value.ToLowerInvariant();
                    if (w.Length < 3) continue;
                    wordCounts[w] = wordCounts.GetValueOrDefault(w, 0) + 1;
                }
            }

            var topWords = wordCounts.OrderByDescending(kv => kv.Value).Take(5).Select(kv => kv.Key + $"({kv.Value})");

            var sample = recent.Take(3).Select(i => $"- {i.Title} (created {i.CreatedAt:yyyy-MM-dd})");

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Local fallback analysis (heuristic): Found {total} cached open issues.");
            sb.AppendLine("Top terms in recent issue titles: " + (topWords.Any() ? string.Join(", ", topWords) : "(none)"));
            sb.AppendLine("Recent issues:");
            foreach (var s in sample) sb.AppendLine(s);
            sb.AppendLine();
            sb.AppendLine("Note: This is a fallback local analysis because the external LLM was unavailable or quota-limited. For deeper, NL-style analysis enable the LLM or increase quota.");

            return Task.FromResult(sb.ToString());
        }
    }
}