using System.Collections.Generic;

namespace WebScrapingAI;

/// <summary>Request for <c>GET /selected-multiple</c>.</summary>
public sealed class SelectedMultipleRequest : CommonRequest
{
    /// <summary>One or more CSS selectors. Required; without it the API returns <c>[[]]</c> (billed).</summary>
    public IReadOnlyList<string>? Selectors { get; init; }
}
