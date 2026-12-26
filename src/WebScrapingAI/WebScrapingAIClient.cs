using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using WebScrapingAI.Internal;

namespace WebScrapingAI;

/// <summary>
/// Official .NET client for the WebScraping.AI API.
/// <para>
/// All methods are async. Non-2xx HTTP responses throw a typed
/// <see cref="ApiException"/> subclass; transport failures throw
/// <see cref="ApiTimeoutException"/> or <see cref="ApiConnectionException"/>.
/// </para>
/// <example>
/// <code>
/// var client = new WebScrapingAIClient(new WebScrapingAIClientOptions {
///     ApiKey = "YOUR_KEY",
/// });
/// string html = await client.HtmlAsync(new HtmlRequest {
///     Url = "https://example.com",
///     Js = true,
/// });
/// </code>
/// </example>
/// </summary>
public sealed class WebScrapingAIClient : IDisposable
{
    private readonly WebScrapingAIClientOptions _options;
    private readonly HttpClient _http;
    private readonly bool _ownsHandler;
    private readonly HttpMessageHandler? _handler;
    private bool _disposed;

    /// <summary>
    /// Builds a client. Reads <c>WEBSCRAPING_AI_API_KEY</c> from the
    /// environment when <see cref="WebScrapingAIClientOptions.ApiKey"/> is
    /// null.
    /// </summary>
    /// <exception cref="ArgumentNullException">When <paramref name="options"/> is null.</exception>
    /// <exception cref="InvalidOperationException">When no API key is configured.</exception>
    public WebScrapingAIClient(WebScrapingAIClientOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));

        var apiKey = options.ApiKey ?? Environment.GetEnvironmentVariable("WEBSCRAPING_AI_API_KEY");
        if (string.IsNullOrEmpty(apiKey))
        {
            throw new InvalidOperationException(
                "API key is required. Pass it via WebScrapingAIClientOptions.ApiKey or set WEBSCRAPING_AI_API_KEY in the environment.");
        }
        ResolvedApiKey = apiKey!;

        _handler = options.HttpHandler;
        _ownsHandler = _handler is null;
        _http = _handler is null ? new HttpClient() : new HttpClient(_handler, disposeHandler: false);
        // HttpClient.Timeout governs the overall request. The infinite
        // timeout below means the per-request CancellationToken we plumb
        // through is the single source of truth — keeps timeout-vs-cancel
        // behavior predictable.
        _http.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
    }

    /// <summary>Constructs a client reading the API key from <c>WEBSCRAPING_AI_API_KEY</c>.</summary>
    public WebScrapingAIClient() : this(new WebScrapingAIClientOptions()) { }

    internal string ResolvedApiKey { get; }

    public WebScrapingAIClientOptions Options => _options;

    // ---------- /html ----------
    public Task<string> HtmlAsync(HtmlRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        Require(request.Url, nameof(request.Url));
        var q = CommonParams(request)
            .Set("url", request.Url);
        if (!string.IsNullOrEmpty(request.Format)) q.Set("format", request.Format);
        if (request.ReturnScriptResult.HasValue) q.Set("return_script_result", request.ReturnScriptResult.Value);
        return RequestStringAsync("/html", q, cancellationToken);
    }

    // ---------- /text ----------
    public Task<string> TextAsync(TextRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        Require(request.Url, nameof(request.Url));
        var q = CommonParams(request)
            .Set("url", request.Url);
        if (!string.IsNullOrEmpty(request.TextFormat)) q.Set("text_format", request.TextFormat);
        if (request.ReturnLinks.HasValue) q.Set("return_links", request.ReturnLinks.Value);
        return RequestStringAsync("/text", q, cancellationToken);
    }

    // ---------- /selected ----------
    public Task<string> SelectedAsync(SelectedRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        Require(request.Url, nameof(request.Url));
        var q = CommonParams(request)
            .Set("url", request.Url);
        // selector isn't checked client-side; the API answers a missing one with a 400 "Element not found".
        if (!string.IsNullOrEmpty(request.Selector)) q.Set("selector", request.Selector);
        if (!string.IsNullOrEmpty(request.Format)) q.Set("format", request.Format);
        return RequestStringAsync("/selected", q, cancellationToken);
    }

    // ---------- /selected-multiple ----------
    public async Task<SelectedMultipleResult> SelectedMultipleAsync(SelectedMultipleRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        Require(request.Url, nameof(request.Url));
        var q = CommonParams(request)
            .Set("url", request.Url);
        // selectors are required by the API; without them it returns [[]] (billed). Not validated client-side.
        if (request.Selectors is { Count: > 0 }) q.Set("selectors", request.Selectors);

        var body = await RequestStringAsync("/selected-multiple", q, cancellationToken).ConfigureAwait(false);
        var parsed = Json.Read<List<List<string>>>(body);
        var wrapped = new List<IReadOnlyList<string>>(parsed.Count);
        foreach (var inner in parsed) wrapped.Add(inner);
        return new SelectedMultipleResult(wrapped);
    }

    // ---------- /ai/question ----------
    public async Task<string> QuestionAsync(QuestionRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        Require(request.Url, nameof(request.Url));
        Require(request.Question, nameof(request.Question));
        var q = CommonParams(request)
            .Set("url", request.Url)
            .Set("question", request.Question);
        if (!string.IsNullOrEmpty(request.Format)) q.Set("format", request.Format);

        var body = await RequestStringAsync("/ai/question", q, cancellationToken).ConfigureAwait(false);
        return UnwrapJsonString(body);
    }

    // ---------- /ai/fields ----------
    public async Task<FieldsResult> FieldsAsync(FieldsRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        Require(request.Url, nameof(request.Url));
        if (request.Fields is null || request.Fields.Count == 0)
        {
            throw new ArgumentException($"{nameof(request.Fields)} must contain at least one field", nameof(request));
        }
        var q = CommonParams(request)
            .Set("url", request.Url)
            .Set("fields", request.Fields);

        var body = await RequestStringAsync("/ai/fields", q, cancellationToken).ConfigureAwait(false);
        return Json.Read<FieldsResult>(body);
    }

    // ---------- /serp ----------
    /// <summary>
    /// Search engine results for a query. Billed per results page returned (see
    /// https://webscraping.ai/docs#serp); failed searches are not charged.
    /// </summary>
    public async Task<SerpResult> SerpAsync(SerpRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        // Whitespace-only queries are rejected too; Q is otherwise sent untrimmed.
        if (string.IsNullOrWhiteSpace(request.Q))
            throw new ArgumentException($"{nameof(request.Q)} is required and must not be blank", nameof(request.Q));
        // The server also rejects invalid pages with a 400 (not billed); checking here saves the round trip.
        if (request.Page.HasValue && request.Page.Value < 1)
            throw new ArgumentOutOfRangeException(nameof(request.Page), request.Page.Value, $"{nameof(request.Page)} must be >= 1");
        // Upper bounds and which location options combine are the server's to check (free 400).
        if (request.Pages.HasValue && request.Pages.Value < 1)
            throw new ArgumentOutOfRangeException(nameof(request.Pages), request.Pages.Value, $"{nameof(request.Pages)} must be >= 1");
        if (request.Radius.HasValue && request.Radius.Value < 1)
            throw new ArgumentOutOfRangeException(nameof(request.Radius), request.Radius.Value, $"{nameof(request.Radius)} must be >= 1");
        RequireFinite(request.Lat, nameof(request.Lat));
        RequireFinite(request.Lon, nameof(request.Lon));
        // Query-shaped endpoint: none of the CommonParams scraping options apply.
        var q = new QueryEncoder()
            .Set("q", request.Q);
        if (!string.IsNullOrEmpty(request.Engine)) q.Set("engine", request.Engine);
        if (!string.IsNullOrEmpty(request.Gl)) q.Set("gl", request.Gl);
        if (!string.IsNullOrEmpty(request.Hl)) q.Set("hl", request.Hl);
        if (request.Page.HasValue) q.Set("page", request.Page.Value);
        if (request.Pages.HasValue) q.Set("pages", request.Pages.Value);
        if (!string.IsNullOrEmpty(request.Location)) q.Set("location", request.Location);
        if (!string.IsNullOrEmpty(request.Uule)) q.Set("uule", request.Uule);
        if (request.Lat.HasValue) q.Set("lat", FormatCoordinate(request.Lat.Value));
        if (request.Lon.HasValue) q.Set("lon", FormatCoordinate(request.Lon.Value));
        if (request.Radius.HasValue) q.Set("radius", request.Radius.Value);

        var body = await RequestStringAsync("/serp", q, cancellationToken).ConfigureAwait(false);
        return Json.Read<SerpResult>(body);
    }

    // ---------- /serp/locations ----------
    /// <summary>
    /// Looks up names for <see cref="SerpRequest.Location"/>: up to 10 matching locations, most
    /// populous first. Pass a result's <see cref="SerpLocation.CanonicalName"/> (or
    /// <see cref="SerpLocation.Id"/>) as the location. Matches English names. Free, and needs no API key
    /// on the server (the client sends its key as usual).
    /// </summary>
    public async Task<IReadOnlyList<SerpLocation>> SerpLocationsAsync(SerpLocationsRequest? request = null, CancellationToken cancellationToken = default)
    {
        request ??= new SerpLocationsRequest();
        // The server rejects a limit above 10 with a 400.
        if (request.Limit.HasValue && request.Limit.Value < 1)
            throw new ArgumentOutOfRangeException(nameof(request.Limit), request.Limit.Value, $"{nameof(request.Limit)} must be >= 1");
        var q = new QueryEncoder();
        if (!string.IsNullOrEmpty(request.Q)) q.Set("q", request.Q);
        if (request.Limit.HasValue) q.Set("limit", request.Limit.Value);

        var body = await RequestStringAsync("/serp/locations", q, cancellationToken).ConfigureAwait(false);
        return Json.Read<List<SerpLocation>>(body);
    }

    // ---------- /data ----------
    private static readonly Dictionary<string, string> DataReservedParams = new(StringComparer.OrdinalIgnoreCase)
    {
        ["api_key"] = "WebScrapingAIClientOptions.ApiKey",
        ["url"] = "DataRequest.Url",
        ["country"] = "DataRequest.Country",
        ["transcript"] = "DataRequest.Transcript",
        ["transcript_language"] = "DataRequest.TranscriptLanguage",
    };

    /// <summary>
    /// Structured JSON for any public web page. Some popular sites have dedicated
    /// parsers with fixed fields. For other sites, the first request for a new kind
    /// of page also has an AI model learn the page's structure, so it can take up to
    /// about 45 seconds (keep <see cref="WebScrapingAIClientOptions.Timeout"/> above
    /// that). When learning takes longer, or another request is already learning that
    /// site, the API returns HTTP 503 (<c>error_code</c> <c>structure_processing</c>,
    /// not charged), thrown as an <see cref="ApiException"/> with <c>Status</c> 503 (the
    /// JSON, including <c>retry_after</c>, is in <c>ResponseBody</c>); retry after
    /// <c>retry_after</c> seconds, which can return data. If no structured data can be found on the page, the API
    /// returns 422 (<c>structure_unavailable</c>, not charged), thrown as an
    /// <see cref="ApiException"/> with <c>Status</c> 422; use <see cref="FieldsAsync"/>
    /// instead. Pricing: see https://webscraping.ai/docs#data.
    /// <para>
    /// The URL is never checked against a site list here: the server works out the
    /// site and the kind of page.
    /// </para>
    /// </summary>
    public async Task<DataResult> DataAsync(DataRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        // Only a non-blank check: the server is the source of truth for what it can parse.
        if (string.IsNullOrWhiteSpace(request.Url))
            throw new ArgumentException($"{nameof(request.Url)} is required and must not be blank", nameof(request.Url));
        if (request.ExtraParams is not null)
        {
            foreach (var key in request.ExtraParams.Keys)
            {
                // Never let extra params override the key, the target URL or a typed option.
                if (DataReservedParams.TryGetValue(key, out var option))
                {
                    throw new ArgumentException(
                        $"{nameof(request.ExtraParams)} must not contain '{key}'; use {option} instead",
                        nameof(request.ExtraParams));
                }
            }
        }
        // None of the CommonParams scraping options apply to /data.
        var q = new QueryEncoder()
            .Set("url", request.Url);
        if (!string.IsNullOrEmpty(request.Country)) q.Set("country", request.Country);
        if (request.Transcript.HasValue) q.Set("transcript", request.Transcript.Value);
        if (!string.IsNullOrEmpty(request.TranscriptLanguage)) q.Set("transcript_language", request.TranscriptLanguage);
        if (request.ExtraParams is not null)
        {
            foreach (var kv in request.ExtraParams)
            {
                if (string.IsNullOrEmpty(kv.Key)) continue;
                q.Set(kv.Key, kv.Value);
            }
        }

        var body = await RequestStringAsync("/data", q, cancellationToken).ConfigureAwait(false);
        return Json.Read<DataResult>(body);
    }

    // ---------- /account ----------
    public async Task<AccountInfo> AccountAsync(CancellationToken cancellationToken = default)
    {
        var body = await RequestStringAsync("/account", new QueryEncoder(), cancellationToken).ConfigureAwait(false);
        return Json.Read<AccountInfo>(body);
    }

    // ---------- internals ----------

    // Every query value is already escaped with Uri.EscapeDataString, so the
    // query must reach the wire exactly as built. On .NET 11, System.Uri's
    // default parsing drops trailing %20 from a query that also holds
    // percent-encoded non-ASCII bytes (e.g. "?url=%C3%BC%20%20" becomes
    // "?url=%C3%BC"). Only when default parsing changed the query is the Uri
    // rebuilt from the normally parsed (escaped) base URL and path plus the
    // encoded query, with path and query canonicalisation turned off. Every
    // other request keeps an ordinary Uri, so handlers that inspect
    // RequestUri see what they always did.
    internal static Uri CreateRequestUri(string baseAndPath, string query)
    {
        var normal = new Uri(baseAndPath + "?" + query, UriKind.RelativeOrAbsolute);
#if NET
        if (normal.IsAbsoluteUri
            && (normal.Scheme == Uri.UriSchemeHttps || normal.Scheme == Uri.UriSchemeHttp)
            && baseAndPath.IndexOfAny(new[] { '?', '#' }) < 0
            && !string.Equals(normal.Query, "?" + query, StringComparison.Ordinal)
            && Uri.TryCreate(normal.GetLeftPart(UriPartial.Path) + "?" + query, new UriCreationOptions { DangerousDisablePathAndQueryCanonicalization = true }, out var exact))
        {
            return exact;
        }
#endif
        return normal;
    }

    private async Task<string> RequestStringAsync(string path, QueryEncoder query, CancellationToken cancellationToken)
    {
        // api_key is prepended by concatenating encoded strings rather than
        // re-setting via QueryEncoder.Set — Set is single-value replace, and
        // would collapse the repeated selectors=... pairs that
        // SelectedMultiple emits. (Same bug we hit in Java; preserved as a
        // test signature.)
        var apiKeySegment = new QueryEncoder().Set("api_key", ResolvedApiKey).Encode();
        var rest = query.Encode();
        var fullQuery = string.IsNullOrEmpty(rest) ? apiKeySegment : apiKeySegment + "&" + rest;

        using var message = new HttpRequestMessage(HttpMethod.Get, CreateRequestUri(_options.BaseUrl + path, fullQuery));
        message.Headers.UserAgent.ParseAdd(_options.UserAgent);
        message.Headers.Accept.ParseAdd("application/json, text/html, */*");

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (_options.Timeout > TimeSpan.Zero) timeoutCts.CancelAfter(_options.Timeout);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(message, HttpCompletionOption.ResponseContentRead, timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiTimeoutException($"Request timed out after {_options.Timeout.TotalSeconds:0.###}s", Scrub(ex));
        }
        catch (HttpRequestException ex)
        {
            // The api_key rides in the URL query; transport messages may embed the URL.
            throw new ApiConnectionException("Connection error: " + Redact(ex.Message), Scrub(ex));
        }

        using (response)
        {
#if NET8_0_OR_GREATER
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
#else
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
#endif

            var status = (int)response.StatusCode;
            if (status >= 200 && status < 300) return body;

            throw ParseApiException(status, body);
        }
    }

    /// <summary>Removes the API key (raw or URL-encoded) and any <c>api_key=…</c> pair from <paramref name="text"/>.</summary>
    private string Redact(string? text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
        var result = text!.Replace(ResolvedApiKey, "[REDACTED]");
        var escaped = Uri.EscapeDataString(ResolvedApiKey);
        if (escaped != ResolvedApiKey) result = result.Replace(escaped, "[REDACTED]");
        return ApiKeyPairPattern.Replace(result, "$1[REDACTED]");
    }

    private static readonly System.Text.RegularExpressions.Regex ApiKeyPairPattern =
        new(@"(api_key=)[^&\s""'<>]*", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// Returns <paramref name="ex"/> unchanged when no message in its cause chain
    /// mentions the key; otherwise rebuilds the chain with redacted messages so the
    /// key can't leak through <see cref="Exception.InnerException"/> or logging.
    /// </summary>
    private Exception Scrub(Exception ex)
    {
        if (!ChainMentionsKey(ex)) return ex;
        var inner = ex.InnerException is null ? null : Scrub(ex.InnerException);
        var message = Redact(ex.Message);
        return ex switch
        {
            HttpRequestException => new HttpRequestException(message, inner),
            TaskCanceledException => new TaskCanceledException(message, inner),
            OperationCanceledException => new OperationCanceledException(message, inner),
            _ => new Exception($"{ex.GetType().FullName}: {message}", inner),
        };
    }

    private bool ChainMentionsKey(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
        {
            if (Redact(e.Message) != e.Message) return true;
        }
        return false;
    }

    private static ApiException ParseApiException(int status, string body)
    {
        var env = Json.TryRead<ErrorEnvelope>(body);
        string? message = env?.Message;
        if (string.IsNullOrEmpty(message))
        {
            message = string.IsNullOrEmpty(body) ? null : body;
        }
        return ApiException.ForStatus(status, message ?? string.Empty, env?.StatusCode, env?.StatusMessage, env?.Body, body);
    }

    private static QueryEncoder CommonParams(CommonRequest c)
    {
        var q = new QueryEncoder();
        if (c.Headers is { Count: > 0 }) q.Set("headers", c.Headers);
        if (c.Timeout.HasValue) q.Set("timeout", c.Timeout.Value);
        if (c.Js.HasValue) q.Set("js", c.Js.Value);
        if (c.JsTimeout.HasValue) q.Set("js_timeout", c.JsTimeout.Value);
        if (!string.IsNullOrEmpty(c.WaitFor)) q.Set("wait_for", c.WaitFor);
        if (!string.IsNullOrEmpty(c.Proxy)) q.Set("proxy", c.Proxy);
        if (!string.IsNullOrEmpty(c.Country)) q.Set("country", c.Country);
        if (!string.IsNullOrEmpty(c.CustomProxy)) q.Set("custom_proxy", c.CustomProxy);
        if (!string.IsNullOrEmpty(c.Device)) q.Set("device", c.Device);
        if (c.ErrorOn404.HasValue) q.Set("error_on_404", c.ErrorOn404.Value);
        if (c.ErrorOnRedirect.HasValue) q.Set("error_on_redirect", c.ErrorOnRedirect.Value);
        if (!string.IsNullOrEmpty(c.JsScript)) q.Set("js_script", c.JsScript);
        return q;
    }

    private static void RequireFinite(double? value, string name)
    {
        if (value.HasValue && (double.IsNaN(value.Value) || double.IsInfinity(value.Value)))
            throw new ArgumentOutOfRangeException(name, value.Value, $"{name} must be a finite number");
    }

    /// <summary>
    /// Formats a coordinate as a plain decimal with at most 7 fractional digits, culture-invariantly.
    /// The server accepts only <c>^-?\d+(\.\d+)?$</c>, which the default double formatting breaks
    /// (<c>1E-07</c>, or <c>30,2672</c> under a comma-decimal culture).
    /// </summary>
    internal static string FormatCoordinate(double value)
    {
        var formatted = Math.Round(value, 7).ToString("0.#######", CultureInfo.InvariantCulture);
        // Tiny negatives round to "-0".
        return formatted == "-0" ? "0" : formatted;
    }

    private static void Require(string value, string name)
    {
        if (string.IsNullOrEmpty(value)) throw new ArgumentException($"{name} is required", name);
    }

    private static string UnwrapJsonString(string body)
    {
        if (string.IsNullOrEmpty(body) || body.Length < 2) return body ?? string.Empty;
        if (body[0] != '"' || body[body.Length - 1] != '"') return body;
        var unwrapped = Json.TryRead<string>(body);
        return unwrapped ?? body;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _http.Dispose();
        if (_ownsHandler && _handler is not null) _handler.Dispose();
    }
}
