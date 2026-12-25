using System;
using FluentAssertions;
using Xunit;

namespace WebScrapingAI.Tests;

public class RequestUriTests
{
    [Theory]
    [InlineData("https://api.webscraping.ai/data?api_key=k&url=%C3%BC%20%20")]
    [InlineData("https://api.webscraping.ai/html?api_key=k&url=a%2Fb%20&js=false")]
    [InlineData("HTTP://localhost:8080/text?api_key=k&url=%23Frag%20")]
    public void Http_urls_keep_the_path_and_query_exactly_as_built(string url)
    {
        var uri = WebScrapingAIClient.CreateRequestUri(url);

        uri.IsAbsoluteUri.Should().BeTrue();
        uri.PathAndQuery.Should().Be(url.Substring(url.IndexOf('/', url.IndexOf("//", StringComparison.Ordinal) + 2)));
    }

    [Fact]
    public void Relative_url_falls_back_to_default_parsing()
    {
        var uri = WebScrapingAIClient.CreateRequestUri("/data?api_key=k");

        uri.OriginalString.Should().Be("/data?api_key=k");
    }
}
