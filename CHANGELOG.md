# Changelog

All notable changes to this project will be documented in this file. The format follows [Keep a Changelog](https://keepachangelog.com/) and the project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]
### Changed

- `SerpSearchInformation.TotalResults` is `[Obsolete]`: the API no longer returns `total_results`, so it is always null. `AccountInfo.RemainingApiCalls` is `[Obsolete]` (alias of `RemainingMonthlyCredits`; deprecated in the API spec). Both are kept for compatibility.
- Docs: `SelectedMultipleRequest.Selectors` is required; without it the API returns `[[]]` (billed), not the whole page. The client still doesn't validate it.
- Docs: `CommonRequest.Timeout` max is 25000 ms (larger values are capped), not 30000. `CommonRequest.Proxy` also accepts `auto` (tries datacenter, then residential, then stealth in one request; bills only the tier that worked; not with `CustomProxy`).
- Docs: `SelectedRequest.Selector` — a missing selector, or one that matches nothing, gets a 400 "Element not found"; the API never returns the whole page.
- Docs: `DataRequest.Country` has no fixed `us` default. Without it, a page on an Indeed country site (e.g. uk.indeed.com) uses that site's country; everything else uses `us`.
- Docs: `/ai/fields`' `result` wrapper is no longer described as drift; values are strings or null. The `/data` example now shows type `book`. `/data` can throw retryable 500s with `error_code` `timeout` or `ai_unavailable`, and `QuestionAsync`/`FieldsAsync` a 500 `ai_unavailable` (not charged). README: `WebScrapingAIException` extends `System.Exception`; the API reference link points to https://webscraping.ai/docs.
- `samples/Smoke` accepts a 500 `ai_unavailable` from `/data` on a page without a dedicated parser.
- `AccountInfo` gains `RemainingMonthlyCredits`, `RemainingPaygCredits` and `RemainingTotalCredits` (`long?`); `RemainingApiCalls` is documented as deprecated (alias of the monthly count). Docs: `samples/Smoke` uses `title`/`p` selectors (example.com no longer has an `<h1>`); `SelectedMultipleResult` docs say the response holds one array per selector, in request order; `CommonRequest.JsScript` is only run by `/html`.
- Docs: `SerpRequest.Page`/`Pages` no longer state numeric limits (the old 1–100 and 1–5 are out of date); the current limits are in the API docs (https://webscraping.ai/docs#serp).
- `SerpPagination.PagesCapped` (`pages_capped`): `true` when the API stopped a `Pages` run at its page limit, null otherwise.
- The `net8.0` target is replaced by `net10.0` (the package now multi-targets `netstandard2.0` and `net10.0`; .NET 8 reached end of support on 2026-11-10). Apps on .NET 8 and 9 still install the package but get the `netstandard2.0` build, which brings in the System.Text.Json 11 package; it prints an "isn't supported on net8.0/net9.0" build warning (set `SuppressTfmSupportBuildWarnings` to silence it).
- Requests keep the query exactly as encoded on .NET 11. There, `System.Uri` drops trailing `%20` from a query that also contains percent-encoded non-ASCII, so a `Url` ending in spaces and containing non-ASCII characters lost the spaces. On .NET builds, when default parsing changes the encoded query, the request URI is rebuilt from the normally parsed base URL and path plus the query exactly as encoded; all other requests keep an ordinary `Uri`.
- CI: the test jobs now run on the runtime they are named for. The runner images ship .NET 8 to 11, so the old ".NET 10.0.x" job actually ran the tests on .NET 8. Each job now pins its SDK and builds the tests for the matching TFM (`TestTargetFramework`; local builds default to net10.0). CI tests on .NET 10 (Linux, macOS, Windows) and .NET 11 (Linux); the .NET 8 job is dropped.

## [4.3.0] — 2026-10-24
### Added

- `SerpRequest` gains `Pages`, `Location`, `Uule`, `Lat`, `Lon` and `Radius`. Every search runs from one fixed location (`Location`, `Lat` + `Lon`, or `Uule`, otherwise the capital of the `Gl` country), so repeats and later pages stay consistent, and `Gl` defaults to the location's country. `Pages` (1–5) fetches consecutive pages as one de-duplicated list, billed per results page returned (see https://webscraping.ai/docs#serp).
- `Lat`/`Lon` are sent as plain decimals with at most 7 fractional digits, culture-invariantly (`1e-7` → `0.0000001`, `48` → `48`, never `1E-07` or `30,2672`), since the server accepts only that form.
- `SerpAsync` throws `ArgumentOutOfRangeException` before any request for `Pages` or `Radius` below 1 and for a NaN or infinite `Lat`/`Lon`. Upper bounds and which location options can be combined stay server-side checks (a 400, not billed).
- `SerpResult` gains `SearchParameters.Pages`, `LocationRequested`, `LocationUsed`, `Lat`, `Lon` and `Radius`, `SerpOrganicResult.Page` and `Pagination.PagesReturned`, all nullable. With `Pages` above 1, `Position` counts through the combined list.
- `SerpLocationsAsync(SerpLocationsRequest?)` for the new `GET /serp/locations` endpoint (free, no API key needed on the server). `SerpLocationsRequest` takes `Q` and `Limit` (`Limit` below 1 throws `ArgumentOutOfRangeException`). Returns `IReadOnlyList<SerpLocation>` with `Id` (string), `GoogleId`, `GoogleParentId` (nullable) and `Reach` as `long`, `Name`, `CanonicalName`, `CountryCode`, `TargetType` (a plain string) and `Gps` (`[longitude, latitude]`). Pass `CanonicalName` or `Id` as `SerpRequest.Location`.
- The smoke sample (`samples/Smoke`) adds a two-page `Location = "Austin, TX"` search, asserting `location_used` contains `Austin`, and a `SerpLocationsAsync` lookup for `austin`.

### Changed

- Docs: stop stating credit prices (they're set server-side and change); link to https://webscraping.ai/docs pricing instead.

## [4.2.0] — 2026-09-25
### Added

- `DataAsync(DataRequest)` for the new `GET /data` endpoint. It returns structured JSON for a page on a supported site, e.g. YouTube, TikTok, X, LinkedIn, Instagram or Reddit. `DataRequest` takes `Url` (required), `Country`, `Transcript` and `TranscriptLanguage`, plus `ExtraParams` for provider-specific options sent as-is. Like `SerpRequest`, it doesn't extend `CommonRequest`. The result is a `DataResult` with `RequestParameters` (`Url`, `Provider`, `Type`), `ParseStatus` and an untyped `Data` (`JsonElement?`, null on `parse_failed`/`not_found`). `Provider`, `Type` and `ParseStatus` are plain strings. Priced per site (see https://webscraping.ai/docs#data).
- `DataAsync` checks only that `Url` isn't blank. It never checks the URL against a site list: sites are added on the server, and an unsupported URL or page type returns a 400 (`BadRequestException`) that is not charged. Its message lists what is supported. An `ExtraParams` key that belongs to a dedicated option (`api_key`, `url`, `country`, `transcript`, `transcript_language`) throws `ArgumentException`, whether or not that option is set. `ExtraParams` entries with a null or empty value are dropped.
- The smoke sample (`samples/Smoke`) now also checks `/data`. It asserts a YouTube video returns `parse_status` `ok`, provider `youtube` and a non-empty `title`, and that the server rejects `https://example.com/` with a 400 whose message contains `Unsupported URL`.

## [4.1.0] — 2026-09-25

### Added

- `SerpAsync(SerpRequest)` for the new `GET /serp` endpoint — parsed search engine (Google) results for a query. `SerpRequest` takes `Q` (required), `Engine`, `Gl`, `Hl` and `Page`; it does not extend `CommonRequest` since the page-scraping options don't apply. Returns a typed `SerpResult` (`SearchParameters`, `SearchInformation`, `OrganicResults`, `RelatedSearches`, `Pagination`), with optional fields nullable. Priced per search (see https://webscraping.ai/docs#serp).
- `SerpAsync` validates input before any request: a null, empty or whitespace-only `Q` throws `ArgumentException` (`Q` is otherwise sent untrimmed), and `Page < 1` throws `ArgumentOutOfRangeException` — the server also rejects it with a 400 (not billed), so checking client-side saves the round trip. Pages are 1–100: the server rejects a `Page` above 100 with a 400.

### Fixed

- Smoke sample (`samples/Smoke`) now asserts on results instead of only catching exceptions: SERP requires non-empty `organic_results` and `search_parameters.q == "coffee machines"`, `selected_multiple` requires at least one non-empty group, text endpoints fail on empty output and `fields` fails without a `result`. Page tools run with `js=false` and `proxy=datacenter` to keep the sweep cheap, and FAIL lines redact the API key.

## [4.0.2] — 2026-07-17

### Changed

- Documentation: expanded README — API docs, signup/dashboard links, badges, and links to the other official clients.

## [4.0.1] — 2026-06-21

### Fixed

- `SelectedAsync` and `SelectedMultipleAsync` no longer require a selector/selectors; omitting them returns whole-page HTML, matching the API. `SelectedRequest.Selector` and `SelectedMultipleRequest.Selectors` are now optional.

## [4.0.0] — 2026-05-17

Initial release of the hand-authored .NET SDK. Version `4.0.0` aligns with the rest of the WebScraping.AI SDK family (Ruby, Python, PHP, JS, Go, Java).

### Added

- `WebScrapingAIClient` with 7 async methods covering the full API surface:
  `AccountAsync`, `HtmlAsync`, `TextAsync`, `SelectedAsync`, `SelectedMultipleAsync`,
  `QuestionAsync`, `FieldsAsync`.
- Per-endpoint request records with `init`-only properties:
  `HtmlRequest`, `TextRequest`, `SelectedRequest`, `SelectedMultipleRequest`,
  `QuestionRequest`, `FieldsRequest`, all extending `CommonRequest`.
- Typed result records: `AccountInfo`, `FieldsResult`, `SelectedMultipleResult`.
- Typed exception hierarchy: `WebScrapingAIException` (base), `ApiException`
  with 6 status-specific subclasses, plus transport-level `ApiTimeoutException`
  and `ApiConnectionException`.
- Multi-targets `netstandard2.0` and `net8.0`. Zero runtime dependencies on
  net8.0; on netstandard2.0 only `System.Text.Json` is pulled in.
- Custom `HttpMessageHandler` injection point for testing or wrapping behavior.
- Configurable per-request timeout, base URL, and user agent.
- Reads `WEBSCRAPING_AI_API_KEY` from the environment when `ApiKey` is omitted.
- ~54 unit tests across query encoding, exception mapping, endpoint wire shape,
  error envelope parsing, transport (timeout/cancellation/connection),
  and required-arg validation.
- Live smoke sample at `samples/Smoke` exercising every endpoint.
- CI matrix: .NET 8 / 10 on Ubuntu, .NET 10 on macOS and Windows.

[4.0.0]: https://github.com/webscraping-ai/webscraping-ai-dotnet/releases/tag/v4.0.0
