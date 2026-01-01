using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;
using System;
using System.Net;
using System.Threading.Tasks;
using System.Threading;
using Microsoft.Extensions.Logging;
using GithubIssueAnalyzer.Api.Config;

namespace GithubIssueAnalyzer.Api.Infrastructure
{
    public interface ILlmClient
    {
        Task<string> AnalyzeAsync(string prompt, IEnumerable<string> contextChunks);
    }

    public sealed class OpenAiLlmClient : ILlmClient
    {
        private readonly IHttpClientFactory _httpFactory;
        private readonly string? _apiKey;
        private readonly string _model;
        private readonly ILogger<OpenAiLlmClient> _logger;

        public OpenAiLlmClient(IHttpClientFactory httpFactory, IOptions<OpenAiOptions> options, ILogger<OpenAiLlmClient> logger)
        {
            _httpFactory = httpFactory;
            _apiKey = options?.Value?.ApiKey ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
            _model = options?.Value?.Model ?? "gpt-3.5-turbo";
            _logger = logger;
            if (string.IsNullOrWhiteSpace(_apiKey))
                throw new InvalidOperationException("OPENAI_API_KEY environment variable is required for LLM operations.");
        }

        private async Task<HttpResponseMessage> SendWithRetriesAsync(HttpClient client, Func<HttpRequestMessage> reqFactory, int maxRetries = 4)
        {
            var attempt = 0;
            while (true)
            {
                attempt++;
                using var req = reqFactory();
                var resp = await client.SendAsync(req);
                if (resp.IsSuccessStatusCode) return resp;

                if ((int)resp.StatusCode == 429 || (int)resp.StatusCode >= 500)
                {
                    // Handle rate limits and server errors with backoff
                    var retryAfter = 0;
                    if (resp.Headers.TryGetValues("Retry-After", out var vals))
                    {
                        var raw = vals.FirstOrDefault();
                        if (int.TryParse(raw, out var seconds)) retryAfter = seconds;
                    }

                    var waitMs = retryAfter > 0 ? retryAfter * 1000 : (int)(Math.Pow(2, attempt) * 100) + Random.Shared.Next(0, 200);
                    _logger.LogWarning("LLM request failed with {Status}. Retrying in {Delay}ms (attempt {Attempt}/{Max})", resp.StatusCode, waitMs, attempt, maxRetries);

                    if (attempt >= maxRetries)
                    {
                        return resp; // give up and let caller handle non-success
                    }

                    await Task.Delay(waitMs);
                    continue; // retry
                }

                return resp; // non-transient error
            }
        }

        public async Task<string> AnalyzeAsync(string prompt, IEnumerable<string> contextChunks)
        {
            var client = _httpFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

            // If multiple chunks, call the model iteratively and aggregate
            var combinedResponses = new List<string>();
            foreach (var chunk in contextChunks)
            {
                var message = new
                {
                    model = _model,
                    messages = new[]
                    {
                        new { role = "system", content = "You are an assistant that analyzes GitHub issues and provides concise recommendations." },
                        new { role = "user", content = prompt + "\n\nContext:\n" + chunk }
                    },
                    temperature = 0.2,
                    max_tokens = 800
                };

                var json = JsonSerializer.Serialize(message);
                HttpRequestMessage reqFactory()
                {
                    var r = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions")
                    {
                        Content = new StringContent(json)
                    };
                    r.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                    return r;
                }

                var resp = await SendWithRetriesAsync(client, reqFactory);
                if (!resp.IsSuccessStatusCode)
                {
                    var body = await resp.Content.ReadAsStringAsync();
                    _logger.LogError("LLM failed for chunk with status {Status}: {Body}", resp.StatusCode, Truncate(body, 1000));

                    if (resp.StatusCode == System.Net.HttpStatusCode.TooManyRequests && IsQuotaExceeded(body))
                    {
                        throw new LlmQuotaExceededException("LLM quota exceeded: " + Truncate(body, 400));
                    }

                    if (resp.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                    {
                        // Try to surface Retry-After if present
                        var retryAfter = GetRetryAfterSeconds(resp);
                        throw new LlmRateLimitException($"LLM rate-limited: {Truncate(body,200)}", retryAfter);
                    }

                    throw new InvalidOperationException($"LLM returned {resp.StatusCode}: {Truncate(body, 200)}");
                }

                var responseText = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(responseText);
                var content = doc.RootElement
                    .GetProperty("choices")[0]
                    .GetProperty("message")
                    .GetProperty("content")
                    .GetString();

                combinedResponses.Add(content ?? string.Empty);

                // short pause to avoid bursting the API
                await Task.Delay(200);
            }

            // Combine chunk-level analyses into a final answer
            if (combinedResponses.Count == 1) return combinedResponses[0];

            // Ask the model to synthesize combinedResponses
            var synthesisPrompt = "Synthesize the following partial analyses into a concise actionable analysis and prioritize recommendations:\n\n" + string.Join("\n---\n", combinedResponses);
            var synthMessage = new
            {
                model = _model,
                messages = new[]
                {
                    new { role = "system", content = "You are an assistant that synthesizes multiple partial analyses into a concise final report." },
                    new { role = "user", content = synthesisPrompt }
                },
                temperature = 0.2,
                max_tokens = 800
            };

            var synthJson = JsonSerializer.Serialize(synthMessage);
            HttpRequestMessage synthReqFactory()
            {
                var r = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions")
                {
                    Content = new StringContent(synthJson)
                };
                r.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                return r;
            }
            var synthResp = await SendWithRetriesAsync(client, synthReqFactory);
            if (!synthResp.IsSuccessStatusCode)
            {
                var body = await synthResp.Content.ReadAsStringAsync();
                _logger.LogError("LLM synthesis failed with status {Status}: {Body}", synthResp.StatusCode, Truncate(body, 1000));

                if (synthResp.StatusCode == System.Net.HttpStatusCode.TooManyRequests && IsQuotaExceeded(body))
                {
                    throw new LlmQuotaExceededException("LLM quota exceeded: " + Truncate(body, 400));
                }

                if (synthResp.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                {
                    var retryAfter = GetRetryAfterSeconds(synthResp);
                    throw new LlmRateLimitException($"LLM rate-limited during synthesis: {Truncate(body,200)}", retryAfter);
                }

                throw new InvalidOperationException($"LLM returned {synthResp.StatusCode} during synthesis: {Truncate(body, 200)}");
            }

            var synthText = await synthResp.Content.ReadAsStringAsync();
            using var synthDoc = JsonDocument.Parse(synthText);
            var final = synthDoc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            return final ?? string.Empty;
        }

        private static string Truncate(string? s, int max)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Length <= max ? s : string.Concat(s.AsSpan(0, max), "...");
        }
        private static bool IsQuotaExceeded(string body)
        {
            if (string.IsNullOrEmpty(body)) return false;
            var lower = body.ToLowerInvariant();
            if (lower.Contains("quota") || lower.Contains("you exceeded your current quota")) return true;

            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("error", out var err))
                {
                    if (err.TryGetProperty("message", out var msg))
                    {
                        var m = msg.GetString() ?? string.Empty;
                        if (m.ToLowerInvariant().Contains("quota")) return true;
                    }
                }
            }
            catch { /* ignore parse errors */ }
            return false;
        }

        private static int? GetRetryAfterSeconds(HttpResponseMessage resp)
        {
            if (resp.Headers.TryGetValues("Retry-After", out var vals))
            {
                var raw = vals.FirstOrDefault();
                if (int.TryParse(raw, out var seconds)) return seconds;
            }
            return null;
        }    }
}