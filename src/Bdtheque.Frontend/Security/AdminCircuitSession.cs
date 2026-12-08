using System.Collections.Frozen;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Bdtheque.Frontend.Security;

/// <summary>
/// The session of the administrator inside an interactive circuit (choix-implementation/socle/transverse/authentification-mise-en-oeuvre.md).
/// A circuit keeps the principal it was opened with for as long as it lives, out of reach of the cookie: the same limits
/// apply to it, its own activity (the messages the browser sends of itself, <see cref="AdminCircuitActionFilter"/>)
/// standing for the requests that slide the cookie. One per circuit.
/// </summary>
public sealed class AdminCircuitSession(AdminSessions sessions, TimeProvider clock)
{
    private long _lastActivity = clock.GetUtcNow().ToUnixTimeMilliseconds();

    public void RecordActivity() => Interlocked.Exchange(ref _lastActivity, clock.GetUtcNow().ToUnixTimeMilliseconds());

    /// <summary>
    /// Whether <paramref name="principal"/> is still a session of the account, and the circuit still in use: idle up to the
    /// timeout included, as the cookie, which ASP.NET Core takes for expired only once its expiry is past.
    /// </summary>
    public bool IsCurrent(ClaimsPrincipal principal) =>
        sessions.IsCurrent(principal)
        && clock.GetUtcNow() - DateTimeOffset.FromUnixTimeMilliseconds(Interlocked.Read(ref _lastActivity)) <= AdminSessions.IdleTimeout;
}

/// <summary>How often a circuit checks its session again: an ended session leaves it within that time at most.</summary>
public sealed class AdminCircuitOptions
{
    public TimeSpan RevalidationInterval { get; set; } = TimeSpan.FromMinutes(1);
}

/// <summary>
/// The messages of the browser that are an action of the administrator: an event of the interface, a navigation. Its
/// answers to the server (a render acknowledged, the result of a call of the server, a chunk of a stream the server
/// reads, a reconnection) come without any action, and would keep an idle session alive.
/// </summary>
/// <remarks>
/// The circuit sees every message of the browser alike (<see cref="CircuitInboundActivityContext"/> does not tell them
/// apart); the hub of Blazor, which receives them, does by the name of its method. It hands the message over to the circuit
/// within the invocation, so the circuit finds the mark of this filter in the flow of its execution.
/// </remarks>
public sealed class AdminCircuitActionFilter : IHubFilter
{
    // The methods of the hub of Blazor (ComponentHub) the browser calls of itself, an event of the interface going through
    // BeginInvokeDotNetFromJS; UpdateRootComponents brings the components of a page reached by enhanced navigation.
    private static readonly FrozenSet<string> Actions =
        FrozenSet.Create(StringComparer.Ordinal, "BeginInvokeDotNetFromJS", "OnLocationChanging", "OnLocationChanged", "UpdateRootComponents");

    private static readonly AsyncLocal<bool> ActionUnderway = new();

    /// <summary>Whether the circuit handles an action of the administrator.</summary>
    internal static bool IsActionUnderway => ActionUnderway.Value;

    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocationContext, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        if (!Actions.Contains(invocationContext.HubMethodName))
            return await next(invocationContext);

        // Set within this asynchronous method, the mark flows to what the invocation starts, and never out of it.
        ActionUnderway.Value = true;
        return await next(invocationContext);
    }
}

/// <summary>The activity of the circuit, an action of the administrator, that keeps its session alive.</summary>
public sealed class AdminCircuitActivityHandler(AdminCircuitSession session) : CircuitHandler
{
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(Func<CircuitInboundActivityContext, Task> next) =>
        context =>
        {
            if (AdminCircuitActionFilter.IsActionUnderway)
                session.RecordActivity();
            return next(context);
        };
}

/// <summary>
/// The authentication state of a circuit, checked again at each interval: an ended session makes the circuit anonymous,
/// and the pages of the administration lead back to the login, as a request would without its cookie.
/// </summary>
public sealed class AdminCircuitAuthenticationStateProvider(
    ILoggerFactory loggerFactory,
    AdminCircuitSession session,
    IOptions<AdminCircuitOptions> options)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => options.Value.RevalidationInterval;

    protected override Task<bool> ValidateAuthenticationStateAsync(AuthenticationState authenticationState, CancellationToken cancellationToken) =>
        Task.FromResult(authenticationState.User.Identity?.IsAuthenticated != true || session.IsCurrent(authenticationState.User));
}
