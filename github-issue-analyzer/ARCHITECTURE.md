# Architecture Overview 🏗️

This document summarizes the high-level architecture of the GitHub Issue Analyzer application, describes component responsibilities, interaction sequences, configuration and deployment notes, and outlines where to extend the system.

---

## High-level components 🔧

- API (ASP.NET Core Web API)
  - `Program.cs` — app bootstrap, DI, DB auto-creation, Swagger
  - Controllers: `ScanController`, `AnalyzeController`, `DebugController`
- Services
  - `IssueService` — orchestrates scanning and analysis flows
- Repositories (Persistence)
  - `AppDbContext` (EF Core / SQLite)
  - `IssueRepository` — upsert and query operations for `IssueEntity`
- Infrastructure / External Clients
  - `GitHubClient` (`IGitHubClient`) — fetches open issues from GitHub REST API (paginated)
  - `OpenAiLlmClient` (`ILlmClient`) — interacts with OpenAI Chat Completions API, chunking + synthesis, retry/backoff logic
  - `LocalAnalyzer` (`ILocalAnalyzer`) — heuristic fallback used on quota or rate-limits
- Models
  - `IssueEntity`, DTOs: `GitHubIssueDto`, `ScanRequest`, `AnalyzeRequest`, `ScanResult`
- Tests / Tools
  - Unit tests: xUnit + Moq + FluentAssertions
  - `tools/DbSeeder` — create a seeded SQLite file for manual testing

---

## Interaction / Sequence Flow 🔁

1. Client → `POST /scan` (`ScanController`) with `{ repo: "owner/repo" }`
   - `ScanController` → `IssueService.ScanRepositoryAsync(repo)`
   - `IssueService` → `IGitHubClient.FetchOpenIssuesAsync(repo)` (pages results, excludes PRs)
   - Map GitHub DTOs → `IssueEntity` and call `IIssueRepository.SaveIssuesAsync` (upsert)
   - Persist via EF Core to SQLite

2. Client → `POST /analyze` (`AnalyzeController`) with `{ repo, prompt }`
   - `AnalyzeController` → `IssueService.AnalyzeRepositoryAsync(repo, prompt)`
   - `IssueService` loads cached issues from `IIssueRepository` and chunks text to respect LLM context
   - For each chunk: `OpenAiLlmClient.AnalyzeAsync` sends a chat request; responses are aggregated
   - If multiple chunk responses → a synthesis request produces final, concise analysis
   - On `LlmQuotaExceededException` or `LlmRateLimitException` and when `Features:UseLocalLlmFallback` is `true`, `IssueService` calls `LocalAnalyzer.AnalyzeLocallyAsync` and returns the heuristic result

---

## Sequence ASCII (simplified)

Client -> API (ScanController): POST /scan
API -> IssueService: ScanRepositoryAsync
IssueService -> GitHubClient: FetchOpenIssuesAsync
GitHubClient -> GitHub API: GET /repos/{owner}/{repo}/issues
GitHub API -> GitHubClient: issues[]
IssueService -> IssueRepository: SaveIssuesAsync
IssueRepository -> SQLite/EF: Upsert issues

Client -> API (AnalyzeController): POST /analyze
API -> IssueService: AnalyzeRepositoryAsync
IssueService -> IssueRepository: GetIssuesByRepoAsync
IssueService -> OpenAiLlmClient: AnalyzeAsync (per-chunk)
OpenAiLlmClient -> OpenAI API: Chat completions
OpenAI API -> OpenAiLlmClient: partial analysis
OpenAiLlmClient -> IssueService: chunk results
IssueService -> OpenAiLlmClient: synthesis request (if multiple chunks)
OpenAiLlmClient -> OpenAI API: synthesis
OpenAI API -> OpenAiLlmClient: final analysis
IssueService -> API: returns final analysis to client

---

## Configuration & Deployment ⚙️

- Config sources: `appsettings.json` (optional) and environment variables. Important keys:
  - `OPENAI_API_KEY` — required for `OpenAiLlmClient`
  - `GITHUB_TOKEN` — optional (avoid rate limits)
  - `ConnectionStrings:Default` — SQLite file (default: `Data Source=issues.db`)
  - `Features:UseInMemoryDatabase` — for tests/dev
  - `Features:UseLocalLlmFallback` — enable local fallback

- Runtime: .NET 10 (project targets `net10.0`) with EF Core 8.x and SQLite provider

- Running locally: `dotnet run --project src/GithubIssueAnalyzer.Api` (Swagger enabled in Development)

- Considerations for production:
  - Run behind TLS-terminating reverse proxy
  - Protect environment variables and API keys (use secrets manager)
  - Add observability: metrics for GitHub fetches and LLM calls, tracing for request paths, and token usage / costs

---

## Extension points & recommendations ✨

- Swap LLM provider: implement `ILlmClient` and register it in `Program.cs`.
- Alternate storage: implement `IIssueRepository` to use another DB and update `AppDbContext` or bypass EF.
- Incremental scans: enhance `IGitHubClient` to fetch only issues changed since the last scan to save bandwidth and cost.
- Add integration tests: mock GitHub & OpenAI endpoints with a lightweight HTTP server and assert end-to-end behavior.

---

## Security & Cost considerations ⚠️

- LLM API calls are billable; chunking reduces the need for huge single requests but still consumes tokens — monitor usage.
- Use a scoped GitHub token with minimum necessary scopes. Consider rate-limit handling and caching strategies.
- Sanitize or redact any sensitive content before sending to third-party LLMs if needed.

---

## File Map (short)
- `Program.cs`, `Config/*`, `Controllers/*`, `Services/*`, `Repositories/*`, `Data/*`, `Infrastructure/*`, `Models/*`, `tests/*`, `tools/*`
