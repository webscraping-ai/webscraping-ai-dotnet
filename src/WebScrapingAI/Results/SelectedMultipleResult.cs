using System.Collections.Generic;

namespace WebScrapingAI;

/// <summary>
/// Response from <c>GET /selected-multiple</c>: one inner array per requested
/// selector, in request order, each with the inner HTML of every element that
/// selector matched (empty when nothing matches). The shape is preserved
/// verbatim.
/// </summary>
public sealed class SelectedMultipleResult
{
    public IReadOnlyList<IReadOnlyList<string>> Results { get; }

    public SelectedMultipleResult(IReadOnlyList<IReadOnlyList<string>> results)
    {
        Results = results ?? System.Array.Empty<IReadOnlyList<string>>();
    }
}
