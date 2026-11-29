using System.Collections.Generic;

namespace WebScrapingAI;

/// <summary>
/// Response from <c>GET /selected-multiple</c>. The spec documents one inner
/// array per requested selector, in request order; the API currently returns a
/// single inner array with every match in document order (a known server bug).
/// The shape is preserved verbatim; handle both.
/// </summary>
public sealed class SelectedMultipleResult
{
    public IReadOnlyList<IReadOnlyList<string>> Results { get; }

    public SelectedMultipleResult(IReadOnlyList<IReadOnlyList<string>> results)
    {
        Results = results ?? System.Array.Empty<IReadOnlyList<string>>();
    }
}
