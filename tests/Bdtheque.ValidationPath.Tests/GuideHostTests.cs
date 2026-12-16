using System.Net;
using Bdtheque.ValidationGuide;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Bdtheque.ValidationPath.Tests;

/// <summary>The guide serves its pages and its own files, which its routes must not take for a theme.</summary>
public sealed class GuideHostTests(WebApplicationFactory<GuideContent> factory) : IClassFixture<WebApplicationFactory<GuideContent>>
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
}
