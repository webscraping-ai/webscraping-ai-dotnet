using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using WebScrapingAI;

namespace WebScrapingAI.Samples.Smoke;

/// <summary>
/// Hits the live WebScraping.AI API across all 10 endpoints and uses real credits
/// (see https://webscraping.ai/docs for pricing). Page tools run with js=false and
/// proxy=datacenter to keep the cost down; serp_location (2 pages) is billed per
/// page returned, serp_locations is free, and the data_any_site check isn't charged
/// when it returns a 503, 422 or a 500 timeout.
/// Each step asserts on the result shape, not just the absence of exceptions.
/// Run with: WEBSCRAPING_AI_API_KEY=... dotnet run --project samples/Smoke
/// </summary>
internal static class Program
{
    private const string TargetUrl = "https://example.com";
    private const string SerpQuery = "coffee machines";
    private const string SerpLocation = "Austin, TX";
    private const string DatacenterProxy = "datacenter";
    private const string DataUrl = "https://www.youtube.com/watch?v=dQw4w9WgXcQ";
    private const string AnySiteDataUrl = "https://example.com/";

    private static string? _apiKey;

    private static async Task<int> Main(string[] args)
    {
        var apiKey = Environment.GetEnvironmentVariable("WEBSCRAPING_AI_API_KEY");
        if (string.IsNullOrEmpty(apiKey))
        {
            Console.Error.WriteLine("WEBSCRAPING_AI_API_KEY env var must be set.");
            return 2;
        }

        _apiKey = apiKey;
        using var client = new WebScrapingAIClient(new WebScrapingAIClientOptions { ApiKey = apiKey });

        var failed = 0;

        failed += await Step("account", async () =>
        {
            var info = await client.AccountAsync();
            return $"email={info.Email} remaining_total={info.RemainingTotalCredits}";
        });

        failed += await Step("html", async () =>
        {
            var html = await client.HtmlAsync(new HtmlRequest { Url = TargetUrl, Js = false, Proxy = DatacenterProxy });
            return Preview(RequireNonEmpty(html, "html"));
        });

        failed += await Step("text", async () =>
        {
            var text = await client.TextAsync(new TextRequest { Url = TargetUrl, TextFormat = "plain", Js = false, Proxy = DatacenterProxy });
            return Preview(RequireNonEmpty(text, "text"));
        });

        failed += await Step("selected", async () =>
        {
            var sel = await client.SelectedAsync(new SelectedRequest { Url = TargetUrl, Selector = "title", Js = false, Proxy = DatacenterProxy });
            return Preview(RequireNonEmpty(sel, "selected"));
        });

        failed += await Step("selected_multiple", async () =>
        {
            var result = await client.SelectedMultipleAsync(new SelectedMultipleRequest
            {
                Url = TargetUrl,
                Js = false,
                Proxy = DatacenterProxy,
                Selectors = new[] { "title", "p" },
            });
            // The API returns 200 [[]] for mis-encoded selectors, so require a match.
            if (!result.Results.Any(group => group.Count > 0))
                throw new SmokeAssertionException($"all selector groups empty ({result.Results.Count} group(s))");
            return $"{result.Results.Count} group(s)";
        });

        failed += await Step("question", async () =>
        {
            var answer = await client.QuestionAsync(new QuestionRequest
            {
                Url = TargetUrl,
                Js = false,
                Proxy = DatacenterProxy,
                Question = "What is this page about?",
            });
            return Preview(RequireNonEmpty(answer, "answer"));
        });

        failed += await Step("fields", async () =>
        {
            var fields = await client.FieldsAsync(new FieldsRequest
            {
                Url = TargetUrl,
                Js = false,
                Proxy = DatacenterProxy,
                Fields = new Dictionary<string, string>
                {
                    ["title"] = "Main page title",
                    ["description"] = "Page description",
                },
            });
            if (fields.Result is null) throw new SmokeAssertionException("fields response has no result");
            return string.Join(", ", FormatFields(fields.Result));
        });

        failed += await Step("serp", async () =>
        {
            var serp = await client.SerpAsync(new SerpRequest { Q = SerpQuery });
            if (serp.OrganicResults.Count == 0) throw new SmokeAssertionException("organic_results is empty");
            if (serp.SearchParameters.Q != SerpQuery)
                throw new SmokeAssertionException($"search_parameters.q was '{serp.SearchParameters.Q}', expected '{SerpQuery}'");
            var first = serp.OrganicResults.Count > 0 ? serp.OrganicResults[0].Title : "(none)";
            return $"{serp.OrganicResults.Count} result(s), first={Preview(first)}";
        });

        failed += await Step("serp_location", async () =>
        {
            var serp = await client.SerpAsync(new SerpRequest { Q = SerpQuery, Location = SerpLocation, Pages = 2 });
            if (serp.OrganicResults.Count == 0) throw new SmokeAssertionException("organic_results is empty");
            var used = serp.SearchParameters.LocationUsed;
            if (used is null || !used.Contains("Austin"))
                throw new SmokeAssertionException($"search_parameters.location_used was '{used}', expected it to contain 'Austin'");
            return $"location_used={used} {serp.OrganicResults.Count} result(s) pages_returned={serp.Pagination.PagesReturned}";
        });

        failed += await Step("serp_locations", async () =>
        {
            var locations = await client.SerpLocationsAsync(new SerpLocationsRequest { Q = "austin", Limit = 3 });
            if (locations.Count == 0) throw new SmokeAssertionException("serp_locations returned no locations");
            var first = locations[0].CanonicalName;
            if (!first.Contains("Austin"))
                throw new SmokeAssertionException($"first canonical_name was '{first}', expected it to contain 'Austin'");
            return $"{locations.Count} location(s), first={first}";
        });

        failed += await Step("data", async () =>
        {
            var result = await client.DataAsync(new DataRequest { Url = DataUrl });
            if (result.ParseStatus != "ok")
                throw new SmokeAssertionException($"parse_status was '{result.ParseStatus}', expected 'ok'");
            if (result.RequestParameters.Provider != "youtube")
                throw new SmokeAssertionException($"request_parameters.provider was '{result.RequestParameters.Provider}', expected 'youtube'");
            if (result.Data is not { ValueKind: JsonValueKind.Object } data)
                throw new SmokeAssertionException("data is null or not an object");
            var title = data.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            return $"provider={result.RequestParameters.Provider} type={result.RequestParameters.Type} title={Preview(RequireNonEmpty(title, "data.title"))}";
        });

        failed += await Step("data_any_site", async () =>
        {
            // /data accepts any public page: a success envelope, a 503 when learning the page's
            // structure outlasts the request, a 422 when there is no structured data, or a 500
            // timeout (extracting the data or loading the page ran out of time) or ai_unavailable
            // (the AI model is busy) are all fine.
            DataResult result;
            try
            {
                result = await client.DataAsync(new DataRequest { Url = AnySiteDataUrl });
            }
            catch (ApiException ex) when (ex.Status == 503 || ex.Status == 422 || ex.Status == 500)
            {
                var expected = ex.Status == 503 ? new[] { "structure_processing" }
                    : ex.Status == 422 ? new[] { "structure_unavailable" }
                    : new[] { "timeout", "ai_unavailable" };
                var code = ErrorCode(ex.ResponseBody);
                if (code is null || Array.IndexOf(expected, code) < 0)
                    throw new SmokeAssertionException($"{ex.Status} error_code was '{code}', expected '{string.Join("' or '", expected)}'");
                return $"{ex.Status} {code}";
            }
            if (result.RequestParameters.Url.Length == 0)
                throw new SmokeAssertionException("success envelope lacks request_parameters");
            return $"provider={result.RequestParameters.Provider} type={result.RequestParameters.Type} parse_status={result.ParseStatus}";
        });

        Console.WriteLine();
        Console.WriteLine(failed == 0 ? "All 10 endpoints OK." : $"{failed} endpoint(s) failed.");
        return failed == 0 ? 0 : 1;
    }

    /// <summary>Reads <c>error_code</c> from a JSON error body, or null.</summary>
    private static string? ErrorCode(string? body)
    {
        if (string.IsNullOrEmpty(body))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("error_code", out var code)
                && code.ValueKind == JsonValueKind.String
                ? code.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Returns 0 on success, 1 on failure — caller sums into the failure count.</summary>
    private static async Task<int> Step(string name, Func<Task<string>> action)
    {
        try
        {
            var info = await action();
            Console.WriteLine($"ok   {name,-20} {info}");
            return 0;
        }
        catch (Exception ex)
        {
            // Catch everything (not only SDK errors) so the sweep continues.
            Console.WriteLine($"FAIL {name,-20} {Redact($"{ex.GetType().Name}: {ex.Message}")}");
            return 1;
        }
    }

    private static string RequireNonEmpty(string? value, string what)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new SmokeAssertionException($"{what} is empty");
        return value!;
    }

    /// <summary>Strips the API key (and any api_key=... pair) from anything we print.</summary>
    private static string Redact(string message)
    {
        if (!string.IsNullOrEmpty(_apiKey)) message = message.Replace(_apiKey, "[REDACTED]");
        return Regex.Replace(message, @"(api_key=)[^&\s""']*", "$1[REDACTED]", RegexOptions.IgnoreCase);
    }

    private static string Preview(string s)
    {
        if (string.IsNullOrEmpty(s)) return "(empty)";
        var oneLine = s.Replace('\n', ' ').Replace('\r', ' ');
        return oneLine.Length <= 80 ? oneLine : oneLine.Substring(0, 80) + "…";
    }

    private static IEnumerable<string> FormatFields(IReadOnlyDictionary<string, string?> fields)
    {
        foreach (var kv in fields)
        {
            yield return $"{kv.Key}={Preview(kv.Value ?? "(null)")}";
        }
    }
}

internal sealed class SmokeAssertionException : Exception
{
    public SmokeAssertionException(string message) : base(message) { }
}
