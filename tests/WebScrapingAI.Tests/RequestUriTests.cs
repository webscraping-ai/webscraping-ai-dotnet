using System;
using FluentAssertions;
using Xunit;

namespace WebScrapingAI.Tests;

public class RequestUriTests
{
    [Theory]
    [InlineData("https://api.webscraping.ai/data", "api_key=k&url=%C3%BC%20%20", "/data?api_key=k&url=%C3%BC%20%20")]
    [InlineData("https://api.webscraping.ai/html", "api_key=k&url=a%2Fb%20&js=false", "/html?api_key=k&url=a%2Fb%20&js=false")]
    [InlineData("HTTP://localhost:8080/text", "api_key=k&url=%23Frag%20", "/text?api_key=k&url=%23Frag%20")]
    public void Query_reaches_the_request_exactly_as_encoded(string baseAndPath, string query, string expectedPathAndQuery)
    {
        var uri = WebScrapingAIClient.CreateRequestUri(baseAndPath, query);

        uri.IsAbsoluteUri.Should().BeTrue();
        uri.PathAndQuery.Should().Be(expectedPathAndQuery);
    }

    [Theory]
    [InlineData("https://proxy.example/\u00fc/data", "/%C3%BC/data?api_key=k&url=%C3%BC%20%20")]
    [InlineData("https://proxy.example/my api/data", "/my%20api/data?api_key=k&url=%C3%BC%20%20")]
    [InlineData("https://proxy.example/a/../b/data", "/b/data?api_key=k&url=%C3%BC%20%20")]
    public void BaseUrl_path_is_still_escaped_and_normalised(string baseAndPath, string expectedPathAndQuery)
    {
        var uri = WebScrapingAIClient.CreateRequestUri(baseAndPath, "api_key=k&url=%C3%BC%20%20");

        uri.PathAndQuery.Should().Be(expectedPathAndQuery);
    }

    [Fact]
    public void Ordinary_query_keeps_a_normally_parsed_uri()
    {
        var uri = WebScrapingAIClient.CreateRequestUri("https://api.webscraping.ai/html", "api_key=k&url=https%3A%2F%2Fexample.com%2F");

        // A Uri created without canonicalisation throws from GetComponents on Path/Query.
        uri.GetComponents(UriComponents.PathAndQuery, UriFormat.UriEscaped)
            .Should().Be("/html?api_key=k&url=https%3A%2F%2Fexample.com%2F");
        uri.Should().Be(new Uri("https://api.webscraping.ai/html?api_key=k&url=https%3A%2F%2Fexample.com%2F"));
    }

    [Fact]
    public void Non_http_url_falls_back_to_default_parsing()
    {
        var uri = WebScrapingAIClient.CreateRequestUri("/data", "api_key=k");

        uri.OriginalString.Should().Be("/data?api_key=k");
    }
}
