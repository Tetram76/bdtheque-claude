using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Bdtheque.Frontend.Security;

/// <summary>
/// The security headers of every response of <c>frontend</c>, the only container Internet reaches
/// (choix-implementation/socle/frontend/en-tetes-de-securite.md): a content security policy under which the page loads and
/// runs what the application serves alone, its inline scripts and styles by a nonce of the request, and no sniffing of the
/// type of a response.
/// </summary>
public static partial class SecurityHeaders
{
    private static readonly object NonceKey = new();

    /// <summary>The middleware that gives each request its nonce and its headers, before any other.</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            Apply(context);
            return next(context);
        });

    /// <summary>
    /// Gives the request its nonce, and its response the headers, written as the response starts: a response cleared on the
    /// way (the error page of the exception handler) still sends them, with the policy of the nonce its page prints.
    /// </summary>
    public static void Apply(HttpContext context)
    {
        // 128 bits from a cryptographic generator, new for each request (W3C, Content Security Policy Level 3, § 7.2).
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        context.Items[NonceKey] = nonce;
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = PolicyOf(context.Request, nonce);
            headers.XContentTypeOptions = "nosniff";
            return Task.CompletedTask;
        });
    }

    /// <summary>The nonce of the request, which its inline scripts and styles carry.</summary>
    public static string NonceOf(HttpContext context) =>
        context.Items[NonceKey] as string
        ?? throw new InvalidOperationException(
            "The request has no nonce of the content security policy: its inline scripts and styles would be refused by the browser.");

    private static string PolicyOf(HttpRequest request, string nonce) => string.Join("; ",
        "default-src 'self'",
        $"script-src 'self' 'nonce-{nonce}'",
        $"style-src 'self' 'nonce-{nonce}'",
        // The style attributes of the components, whose values the server computes at each rendering (colours of the day,
        // anchor of a menu, width of a field): no nonce nor hash names them. An attribute runs no script, and loads no image
        // or font but from the sources of their own directives.
        "style-src-attr 'unsafe-inline'",
        // The drawings of a theme, SVG images in data URLs (themes/planche.js).
        "img-src 'self' data:",
        // The circuit of the interactive components, a WebSocket of the page's own origin, which 'self' does not cover in
        // every browser (MDN, connect-src).
        ConnectSourcesOf(request),
        "object-src 'none'",
        "base-uri 'self'",
        "form-action 'self'",
        "frame-ancestors 'none'");

    private static string ConnectSourcesOf(HttpRequest request)
    {
        // The host as the browser asked for it, or as the public address declares it: quoted only if it is a plain host,
        // which could neither end the directive nor add a source.
        var host = request.Host.ToUriComponent();
        if (!PlainHost().IsMatch(host))
            return "connect-src 'self'";

        var scheme = request.IsHttps ? "wss" : "ws";
        return $"connect-src 'self' {scheme}://{host}";
    }

    // A name or an IPv4 address, or an IPv6 address in brackets, and a port.
    [GeneratedRegex(@"^(?:[A-Za-z0-9.-]+|\[[0-9A-Fa-f:.]+\])(?::[0-9]{1,5})?$")]
    private static partial Regex PlainHost();
}
