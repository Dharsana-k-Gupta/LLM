# GitHub Issue Analyzer (C#)

A small ASP.NET Core Web API that can:

- Fetch and locally cache open GitHub issues for a repository
- Analyze cached issues using a natural-language prompt and an LLM (OpenAI)

## Design choices ✅
- Storage: **SQLite** (durable, simple, and easy to run locally). This keeps data between restarts and allows inspection via `sqlite3` or GUI tools.
- Architecture: Clean, layered design with interfaces, dependency injection, and Singleton registration for the external clients.
- LLM: Default is **OpenAI** (Chat Completions API `v1/chat/completions`). Provide `OPENAI_API_KEY` as an environment variable. Default model is `gpt-3.5-turbo` (configurable via `OpenAiOptions:Model`). The `OpenAiLlmClient` performs per-chunk requests (to handle large contexts), uses a synthesis step to combine chunk responses, and sets `temperature=0.2`, `max_tokens=800` by default. It implements retry/backoff for 429/5xx errors and surfaces `LlmQuotaExceededException` or `LlmRateLimitException` when appropriate. You may adapt `ILlmClient` to another provider if desired.

## Endpoints

Usage examples:

- Scan a repo:

```bash
curl -X POST https://localhost:5001/scan \
  -H "Content-Type: application/json" \
  -d '{"repo":"owner/repo"}'
```

- Analyze cached issues:

```bash
curl -X POST https://localhost:5001/analyze \
  -H "Content-Type: application/json" \
  -d '{"repo":"owner/repo","prompt":"Find themes across recent issues and recommend what maintainers should fix first"}'
```

Be sure to set environment variables before running the server or use `appsettings.json`:

```bash
# Environment variables (Linux/macOS)
export OPENAI_API_KEY=your_key_here
export GITHUB_TOKEN=your_token_here   # optional but recommended

# Windows PowerShell
$env:OPENAI_API_KEY = 'your_key_here'
$env:GITHUB_TOKEN = 'your_token_here'
```

You can optionally create `appsettings.json` in the project directory with the following content:

```json
{
  "OpenAI": {
    "ApiKey": "your_key_here",
    "Model": "gpt-5 o any version"
  },
  "GitHub": {
    "Token": "your_token_here"
  },
  "ConnectionStrings": {
    "Default": "Data Source=issues.db"
  }
}
```

## Endpoints

1) POST /scan
- Request: `{ "repo": "owner/repo" }`
- Fetches all open issues via GitHub REST API and caches them in SQLite
- Response: `{ "repo": "owner/repo", "issues_fetched": 42, "cached_successfully": true }`

2) POST /analyze
- Request: `{ "repo": "owner/repo", "prompt": "Find themes ..." }`
- Uses cached issues + prompt to request analysis from the LLM
- Response: `{ "analysis": "<LLM text>" }`

## Setup

1. Requirements: .NET 10 SDK (project targets `net10.0`). If you need to run on an older runtime, change the `TargetFramework` in the csproj accordingly.
2. Set env vars:
   - `OPENAI_API_KEY` - required for LLM
   - `GITHUB_TOKEN` - optional but recommended to avoid rate limits
3. Build and run:
   - dotnet build
   - dotnet run --project src/GithubIssueAnalyzer.Api

Server runs on https://localhost:5001 (default). Use Swagger UI at `/swagger` in development.

## Notes & security
- **Secrets are read from environment variables** and are not checked into source control.
- The GitHub client sets `User-Agent` and optionally `Authorization` if `GITHUB_TOKEN` is present.
- LLM calls are done server-side; handle keys carefully.

## Extensibility
- Add other LLM providers by implementing `ILlmClient`.
- Switch storage strategy by replacing `IIssueRepository` implementation.

---

## Solution approach (simple) 💡
**What the app does (for an 8-year-old):**
- Imagine you have a big book of problems (GitHub issues) about a toy. This app reads the book, saves the problems in a small notebook (SQLite), and asks a smart helper (an LLM like OpenAI) to tell us what common problems happen and what to fix first.

**How it works (high level):**
1. You tell the server which toy (repo) to scan.
2. The server asks GitHub for all open issues and stores the important bits (title, body, url, created date).
3. Later, you send a prompt (a question) and the server sends the stored issues + your prompt to the LLM and returns the human-friendly answer.

## Design & patterns used 🔧
- **Clean layered architecture**: controllers → services → repositories → data. This keeps responsibilities separated and code testable.
- **Dependency Injection (DI)**: services and clients are injected via constructors and configured in `Program.cs`.
- **Singleton for external clients**: `IGitHubClient`, `ILlmClient`, and `ILocalAnalyzer` are registered as singletons, since they are stateless wrappers around `HttpClient` usage.
- **EF Core (SQLite)**: Uses Entity Framework Core 8.x with the SQLite provider for durable storage. `AppDbContext` defines an index to ensure `(Repo, GitHubId)` uniqueness.
- **Http clients & resiliency**: Uses `IHttpClientFactory`; `OpenAiLlmClient` constructs fresh `HttpRequestMessage` instances and implements retry/backoff for transient failures.
- **Repository pattern**: `IIssueRepository` abstracts storage (SQLite by default), making it easy to swap storage engines.
- **Testing**: Unit tests use xUnit with `Moq` and `FluentAssertions`.
- **Error handling & resilience**:
  - GitHub client: validates repo strings and converts 404/401/403 to clear exceptions (user-friendly messages).
  - LLM client: retry/backoff on 429/5xx, quota detection (throws `LlmQuotaExceededException`), rate-limit handling (`LlmRateLimitException`), and fresh request creation per retry.

## Architecture diagram (textual) 🏗️
- HTTP requests → Controllers (ScanController, AnalyzeController)
- Controllers → IssueService (business logic)
- IssueService → IGitHubClient (fetch) and IIssueRepository (save/load)
- IssueService → ILlmClient (analysis)
- Storage: SQLite via EF Core (AppDbContext)

## How to run (step-by-step) ▶️
1. Install .NET (the project targets **net10.0**). On Windows you can use `winget install --id Microsoft.DotNet.SDK.10`.
2. Set your secrets (preferred: environment variables):

   PowerShell example:
   ```powershell
   $env:OPENAI_API_KEY = 'your_openai_key'
   $env:GITHUB_TOKEN = 'your_github_token'   # optional but recommended
   $env:ASPNETCORE_ENVIRONMENT = 'Development'  # enables Swagger
   ```

3. Build and run:
   ```powershell
   dotnet build
   dotnet run --project src/GithubIssueAnalyzer.Api
   ```
4. Open Swagger UI: http://localhost:5000/swagger
5. Use `POST /scan` to fetch/cached issues, then `POST /analyze` with a prompt.

## Workflow explained like you're 8 years old 📚
- Step 1: Tell the app which toy (repo) you want checked by saying "scan".
- Step 2: The app reads all the "I broke my toy" notes and writes them in a notebook.
- Step 3: You ask a question (“what's the biggest problem?”) and the app asks the smart helper to read the notebook and answer.
- Step 4: The app gives you a clear answer about what to fix first.

## Troubleshooting tips ⚠️
- If `/scan` returns 404: check the `repo` string (should be `owner/repo`) or make sure your `GITHUB_TOKEN` can access the repo.
- If `/analyze` returns 429 and mentions "quota": your OpenAI plan quota is exceeded. Check your plan and billing on OpenAI dashboard.
- If the LLM returns 429 (rate-limited): wait the indicated `retry_after_seconds` or reduce request frequency.

## Chat prompts used while building this project ✍️

1. "Build a small service with two endpoints: POST /scan to fetch and cache GitHub issues and POST /analyze to analyze cached issues using an LLM. Use C# and follow Singleton, clean code and secure architecture guidelines."
2. "Use SQLite for durable local caching and document the choice in README." 
3. "Add an OpenAI LLM client and implement chunking and synthesis for large contexts."  
4. "Handle errors like repo not scanned, LLM errors, and GitHub 404/401/403 cleanly." 
5. "Add retry/backoff logic for the LLM and detect quota-exceeded responses." 
6. "Fix issues where HttpRequestMessage cannot be sent multiple times by creating a request factory for retries." 
7. "Add README details, examples, and a simple root endpoint for easy testing." 
