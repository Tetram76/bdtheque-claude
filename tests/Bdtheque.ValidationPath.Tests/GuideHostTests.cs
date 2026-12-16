using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bdtheque.ValidationGuide;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Bdtheque.ValidationPath.Tests;

/// <summary>The guide serves its pages and its own files, which its routes must not take for a theme.</summary>
public sealed partial class GuideHostTests(WebApplicationFactory<GuideContent> factory) : IClassFixture<WebApplicationFactory<GuideContent>>
{
    [Theory]
    [InlineData("/guide.css", "text/css")]
    [InlineData("/guide.js", "text/javascript")]
    public async Task Get_ServesTheFilesOfTheGuide_NotAThemeOfTheirName(string path, string mediaType)
    {
        using var response = await factory.CreateClient().GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(mediaType, response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Get_ServesTheGuideOfEachOfferedTheme()
    {
        var client = factory.CreateClient();
        foreach (var guide in GuideContent.Load(AppContext.BaseDirectory).Guides)
        {
            using var response = await client.GetAsync(new Uri($"/{guide.Theme.Key}", UriKind.Relative));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task Get_GivesTheScriptOfAStep_ItsDataAsJson_NotEncodedForHtml()
    {
        var page = await factory.CreateClient().GetStringAsync(new Uri("/magazine/1", UriKind.Relative));
        var data = GuideDataPattern().Match(page);

        Assert.True(data.Success);
        using var json = JsonDocument.Parse(data.Groups["data"].Value);
        Assert.Equal("magazine", json.RootElement.GetProperty("theme").GetString());
        Assert.Equal("Le sommaire de magazine", json.RootElement.GetProperty("name").GetString());
    }

    [GeneratedRegex("""<script type="application/json" id="guide-data">(?<data>.*?)</script>""", RegexOptions.Singleline)]
    private static partial Regex GuideDataPattern();
}
