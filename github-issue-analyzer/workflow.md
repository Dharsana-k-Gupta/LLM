# Workflow & Module Guide ✅

This document explains the responsibilities and interactions of the main modules and files in the GitHub Issue Analyzer project. It’s meant to help contributors understand the flow, extend the system, and locate relevant code quickly.

---

## Quick overview 💡
- Purpose: Fetch open GitHub issues for a repository, cache them in SQLite, and run analysis using an LLM (OpenAI) or a local heuristic fallback.
- High-level flow: HTTP request → Controllers → Services → (GitHub API + Database + LLM/local fallback)
- Key extension points: `IGitHubClient` (to change provider), `ILlmClient` (swap LLM provider), `IIssueRepository` (change storage engine).

---

## Running & configuration 🔧
- Build/run: `dotnet run --project src/GithubIssueAnalyzer.Api`
- Config sources: `appsettings.json` (optional) + environment variables
  - Important env vars: `OPENAI_API_KEY` (required for LLM), `GITHUB_TOKEN` (optional, avoid rate limits)
- Database: SQLite (file `issues.db`) by default; in-memory SQLite is available via `Features:UseInMemoryDatabase`.

---

## Public endpoints (controllers) 🌐
- POST `/scan` — `ScanController` (body: `{ "repo": "owner/repo" }`)
  - Fetches open issues from GitHub and caches them.
- POST `/analyze` — `AnalyzeController` (body: `{ "repo":"owner/repo","prompt":"..." }`)
  - Uses cached issues + prompt to run LLM analysis (or local fallback).
- GET `/debug/local-analyze` — `DebugController` (query: `repo`, `prompt`)
  - Runs local heuristic analysis on cached issues (for debugging/fallback checks).

---

## Module-by-module and file-by-file explanations 🔎

### Project root
- `README.md` — high-level explanation, examples, and setup notes. Start here for quick usage and environment instructions.

### `src/GithubIssueAnalyzer.Api`
- `Program.cs` 🔧
  - Application bootstrapping: config binding, DI registration, DB setup (auto-create), Swagger, and root endpoint.
  - Registers: `IGitHubClient`, `ILlmClient`, `ILocalAnalyzer`, `IIssueRepository`, `IIssueService`.

#### Config
- `Config/AppSettings.cs` — strongly-typed options:
  - `OpenAiOptions` (API key, model)
  - `GitHubOptions` (token)
  - `DatabaseOptions` (connection string)
- `Config/FeaturesOptions.cs` — feature flags like `UseInMemoryDatabase` and `UseLocalLlmFallback`.

#### Controllers (HTTP layer)
- `Controllers/ScanController.cs` 📥
  - API surface for scanning a repository. Validates input, calls `IIssueService.ScanRepositoryAsync`, and returns a summary.
- `Controllers/AnalyzeController.cs` 🧠
  - Receives a `prompt` and repository name, calls `IIssueService.AnalyzeRepositoryAsync`, and maps errors (rate-limit, quota, provider errors) to HTTP status codes.
- `Controllers/DebugController.cs` 🛠️
  - Exposes `LocalAnalyze` to run the local heuristic analyzer against cached issues for debugging and fallback testing.

#### Services (business logic)
- `Services/IssueService.cs` ⚙️
  - Orchestrates scan and analysis flows:
    - `ScanRepositoryAsync`: calls `IGitHubClient.FetchOpenIssuesAsync`, maps DTOs → `IssueEntity`, and stores via `IIssueRepository.SaveIssuesAsync`.
    - `AnalyzeRepositoryAsync`: loads issues, chunking logic to avoid overlong LLM payloads, calls `ILlmClient.AnalyzeAsync`. On LLM quota/rate-limit exceptions, optionally falls back to `ILocalAnalyzer` if enabled.

#### Repositories (persistence)
- `Data/AppDbContext.cs` — EF Core DbContext; defines `DbSet<IssueEntity>` and creates a unique index on `(Repo, GitHubId)`.
- `Repositories/IssueRepository.cs` — `IIssueRepository` implementation. Contains `SaveIssuesAsync` (upsert logic) and `GetIssuesByRepoAsync`.

#### Models
- `Models/Dtos.cs` — request/response models: `ScanRequest`, `AnalyzeRequest`, `ScanResult`.
- `Models/IssueEntity.cs` — EF entity mapping to `issues` table (columns: Id, GitHubId, Repo, Title, Body, HtmlUrl, CreatedAt).

#### Infrastructure (external integrations & helpers)
- `Infrastructure/GitHubClient.cs` 🌐
  - `IGitHubClient.FetchOpenIssuesAsync(repo)` uses GitHub REST API (paginated) to fetch open issues, excludes pull requests, validates repo format, and maps JSON to `GitHubIssueDto`.
  - Handles HTTP status errors (404 -> ArgumentException, 401/403 -> InvalidOperationException).
- `Infrastructure/GitHubIssueDto.cs` — DTO shape for GitHub API responses.
- `Infrastructure/OpenAiLlmClient.cs` 🤖
  - `ILlmClient.AnalyzeAsync(prompt, contextChunks)` interacts with OpenAI Chat Completions API.
  - Applies per-chunk calls, retry/backoff logic for 429/5xx, aggregates chunk responses and synthesizes a final report.
  - Throws `LlmQuotaExceededException` or `LlmRateLimitException` on appropriate conditions.
- `Infrastructure/LlmExceptions.cs` — exception types used to categorize LLM errors (quota vs rate-limit).
- `Infrastructure/LocalAnalyzer.cs` — `ILocalAnalyzer` fallback that uses a simple heuristic (word counts, recent issues) to produce a lightweight analysis when the LLM is unavailable or rate-limited.

### Tests
- `tests/GithubIssueAnalyzer.Tests/ScanControllerTests.cs` ✅
  - Unit tests covering `ScanController` behavior for missing repo and successful scan summary (uses `Moq` & `FluentAssertions`).

### Tools
- `tools/DbSeeder/Program.cs` — small utility to create a seeded `issues.db` file for manual testing.

---

## Typical request handling flow (detailed) 🔁
1. Client calls `POST /scan` with `{ "repo":"owner/repo" }`.
2. `ScanController` validates input and calls `IIssueService.ScanRepositoryAsync`.
3. `IssueService` calls `IGitHubClient.FetchOpenIssuesAsync` which pages GitHub API and returns a list of `GitHubIssueDto`.
4. `IssueService` maps DTOs to `IssueEntity` and calls `IIssueRepository.SaveIssuesAsync`.
5. Data persists to SQLite via EF Core `AppDbContext`.

For analysis:
1. Client calls `POST /analyze` with `{ "repo","prompt" }`.
2. `AnalyzeController` validates input and calls `IIssueService.AnalyzeRepositoryAsync`.
3. `IssueService` loads cached issues. It chunkifies issues into text chunks to avoid LLM limits.
4. `IIssueService` calls `ILlmClient.AnalyzeAsync`; on success, returns LLM's text.
5. If the LLM fails due to quota or rate limit and `Features.UseLocalLlmFallback` is true, it calls `ILocalAnalyzer.AnalyzeLocallyAsync` to return a heuristic result.

---

## Where to extend / next steps 💡
- Add more unit tests around `IssueService` (especially error-handling and chunking logic).
- Add integration tests that stub the LLM and GitHub endpoints.
- Implement pagination-aware deltas (only fetch new issues since last scan) to optimize bandwidth and costs.
- Add telemetry/tracing around LLM calls to measure token usage and latency.

---

## Quick file map (for reference) 📁
- `src/GithubIssueAnalyzer.Api/Program.cs`
- `src/GithubIssueAnalyzer.Api/Config/*` (options)
- `src/GithubIssueAnalyzer.Api/Controllers/*` (Scan, Analyze, Debug)
- `src/GithubIssueAnalyzer.Api/Services/IssueService.cs`
- `src/GithubIssueAnalyzer.Api/Repositories/IssueRepository.cs`
- `src/GithubIssueAnalyzer.Api/Data/AppDbContext.cs`
- `src/GithubIssueAnalyzer.Api/Infrastructure/*` (GitHub client, LLM client, Local analyzer, DTOs, exceptions)
- `src/GithubIssueAnalyzer.Api/Models/*`
- `tests/GithubIssueAnalyzer.Tests/*`
- `tools/DbSeeder/*`

---

If you'd like, I can:
- Add this `workflow.md` to the repository (I can create the file now). ✅
- Generate a smaller `ARCHITECTURE.md` with diagrams or sequence diagrams.
- Add missing unit tests for `IssueService` chunking and fallback.

Let me know which next step you'd like. ✨