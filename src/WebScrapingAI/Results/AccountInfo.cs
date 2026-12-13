using System;
using System.Text.Json.Serialization;

namespace WebScrapingAI;

/// <summary>Response from <c>GET /account</c>.</summary>
public sealed class AccountInfo
{
    [JsonPropertyName("email")]
    public string? Email { get; init; }

    /// <summary>
    /// Deprecated: alias of <see cref="RemainingMonthlyCredits"/>, kept for backward
    /// compatibility. Use <see cref="RemainingMonthlyCredits"/> or <see cref="RemainingTotalCredits"/>.
    /// </summary>
    [Obsolete("Alias of RemainingMonthlyCredits")]
    [JsonPropertyName("remaining_api_calls")]
    public int RemainingApiCalls { get; init; }

    /// <summary>Remaining monthly API credits on the subscription plan (excludes pay-as-you-go credits).</summary>
    [JsonPropertyName("remaining_monthly_credits")]
    public long? RemainingMonthlyCredits { get; init; }

    /// <summary>Remaining pay-as-you-go credits, consumed after the monthly quota is exhausted.</summary>
    [JsonPropertyName("remaining_payg_credits")]
    public long? RemainingPaygCredits { get; init; }

    /// <summary>Total remaining API credits (monthly + pay-as-you-go).</summary>
    [JsonPropertyName("remaining_total_credits")]
    public long? RemainingTotalCredits { get; init; }

    /// <summary>UNIX timestamp of the next billing cycle start.</summary>
    [JsonPropertyName("resets_at")]
    public long ResetsAt { get; init; }

    [JsonPropertyName("remaining_concurrency")]
    public int RemainingConcurrency { get; init; }
}
