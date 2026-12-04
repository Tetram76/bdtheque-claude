using Bdtheque.Frontend.Security;
using Microsoft.AspNetCore.Http;

namespace Bdtheque.Frontend.Tests.Security;

/// <summary>
/// The security headers of every response of <c>frontend</c>, the only container Internet reaches
/// (choix-implementation/socle/frontend/en-tetes-de-securite.md): a content security policy that lets the page load and run
/// what the application serves alone, and no sniffing of the type of a response.
/// </summary>
public sealed class SecurityHeadersTests
{
    [Fact]
    public async Task Response_ForbidsTheSniffingOfItsType()
    {
        var request = Request("http", "bd.example.com");

        await request.StartResponseAsync();

        Assert.Equal("nosniff", request.Context.Response.Headers.XContentTypeOptions.ToString());
    }

    [Theory]
    [InlineData("http", "bd.example.com", "ws://bd.example.com")]
    [InlineData("https", "bd.example.com:8443", "wss://bd.example.com:8443")]
    public async Task Policy_AllowsWhatTheApplicationServesAlone(string scheme, string host, string webSocket)
    {
        var request = Request(scheme, host);

        await request.StartResponseAsync();

        var nonce = SecurityHeaders.NonceOf(request.Context);
        Assert.Equal(
            $"default-src 'self'; script-src 'self' 'nonce-{nonce}'; style-src 'self' 'nonce-{nonce}'; style-src-attr 'unsafe-inline'; "
            + $"img-src 'self' data:; connect-src 'self' {webSocket}; object-src 'none'; base-uri 'self'; form-action 'self'; "
            + "frame-ancestors 'none'",
            request.Context.Response.Headers.ContentSecurityPolicy.ToString());
    }

    [Fact]
    public async Task Policy_OfAHostItCouldNotQuote_LeavesOutTheWebSocketOfThePage()
    {
        // A host whose characters would end the directive and start another: its own response only, but never quoted.
        var request = Request("http", "bd.example.com;script-src");

        await request.StartResponseAsync();

        Assert.Contains("; connect-src 'self'; ", request.Context.Response.Headers.ContentSecurityPolicy.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Headers_AreSent_EvenByAResponseClearedOnTheWay()
    {
        // As the exception handler clears the response of a failed request before rendering the error page.
        var request = Request("http", "bd.example.com");
        request.Context.Response.Headers.ContentSecurityPolicy = "default-src *";
        request.Context.Response.Clear();

        await request.StartResponseAsync();

        Assert.StartsWith("default-src 'self'; ", request.Context.Response.Headers.ContentSecurityPolicy.ToString(), StringComparison.Ordinal);
        Assert.Equal("nosniff", request.Context.Response.Headers.XContentTypeOptions.ToString());
    }

    [Fact]
    public void Nonce_IsUnpredictable_AndNewForEachRequest()
    {
        var first = SecurityHeaders.NonceOf(Request("http", "bd.example.com").Context);
        var second = SecurityHeaders.NonceOf(Request("http", "bd.example.com").Context);

        Assert.NotEqual(first, second);
        // At least 128 bits from a cryptographic generator (W3C, Content Security Policy Level 3, § 7.2 Nonce Reuse).
        Assert.Equal(16, Convert.FromBase64String(first).Length);
    }

    [Fact]
    public void Nonce_OfARequestWithoutThePolicy_IsRefused()
    {
        // A page that would print no nonce, or one of its own, would have its scripts and styles refused by the browser.
        var exception = Assert.Throws<InvalidOperationException>(() => SecurityHeaders.NonceOf(new DefaultHttpContext()));

        Assert.False(string.IsNullOrWhiteSpace(exception.Message));
    }

    private static TestRequest Request(string scheme, string host)
    {
        var request = new TestRequest();
        request.Context.Request.Scheme = scheme;
        request.Context.Request.Host = new HostString(host);
        SecurityHeaders.Apply(request.Context);
        return request;
    }
}
