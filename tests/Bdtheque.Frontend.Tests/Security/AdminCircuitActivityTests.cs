using System.Runtime.CompilerServices;
using System.Security.Claims;
using Bdtheque.Frontend.Security;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Bdtheque.Frontend.Tests.Security;

/// <summary>
/// What keeps the session of an interactive circuit alive: the messages the browser sends of itself, on an action of the
/// administrator, never its answers to the server, which come without any action
/// (choix-implementation/socle/transverse/authentification-mise-en-oeuvre.md).
/// </summary>
public sealed class AdminCircuitActivityTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 27, 9, 0, 0, TimeSpan.Zero);

    // The hub of Blazor, whose methods the browser calls: a method renamed by a version of ASP.NET Core fails here, rather
    // than leaving the administrator idle while active, or active while idle.
    private static readonly Type ComponentHub =
        typeof(CircuitHandler).Assembly.GetType("Microsoft.AspNetCore.Components.Server.ComponentHub", throwOnError: true)!;

    [Theory]
    [InlineData("BeginInvokeDotNetFromJS")] // An event of the interface.
    [InlineData("OnLocationChanging")]
    [InlineData("OnLocationChanged")]
    [InlineData("UpdateRootComponents")] // The components of a page reached by enhanced navigation.
    public async Task Message_TheBrowserSendsOfItself_IsActivity(string hubMethod) =>
        Assert.True(await KeepsTheSessionAsync(hubMethod));

    [Theory]
    [InlineData("OnRenderCompleted")]
    [InlineData("EndInvokeJSFromDotNet")] // The result of a call of the server, such as the focus set on arrival.
    [InlineData("ReceiveByteArray")]
    [InlineData("ReceiveJSDataChunk")] // A chunk of a stream the server reads.
    [InlineData("ConnectCircuit")] // A reconnection, after the network was lost.
    public async Task Answer_OfTheBrowserToTheServer_IsNotActivity(string hubMethod) =>
        Assert.False(await KeepsTheSessionAsync(hubMethod));

    [Fact]
    public async Task Activity_OutsideOfAnyMessageOfTheBrowser_IsNotRecorded()
    {
        var clock = new StepClock(Start);
        var (principal, circuit) = SignIn(clock);
        var inbound = InboundActivity(circuit);

        clock.Now = Start + AdminSessions.IdleTimeout;
        await inbound(NewActivityContext());

        clock.Now = Start + AdminSessions.IdleTimeout + TimeSpan.FromSeconds(1);
        Assert.False(circuit.IsCurrent(principal));
    }

    /// <summary>
    /// Whether the message, received at the idle timeout, keeps the circuit in use past it: the hub filter sees the message
    /// first, and the circuit handles it within the invocation, as the hub of Blazor does.
    /// </summary>
    private static async Task<bool> KeepsTheSessionAsync(string hubMethod)
    {
        var clock = new StepClock(Start);
        var (principal, circuit) = SignIn(clock);
        var inbound = InboundActivity(circuit);
        var method = ComponentHub.GetMethod(hubMethod) ?? throw new InvalidOperationException($"The hub of Blazor has no method {hubMethod}.");
        var invocation = new HubInvocationContext(new Caller(), EmptyServiceProvider.Instance, new AnyHub(), method, []);

        clock.Now = Start + AdminSessions.IdleTimeout;
        await new AdminCircuitActionFilter().InvokeMethodAsync(invocation, async _ =>
        {
            await inbound(NewActivityContext());
            return null;
        });

        clock.Now = Start + AdminSessions.IdleTimeout + TimeSpan.FromSeconds(1);
        return circuit.IsCurrent(principal);
    }

    private static (ClaimsPrincipal Principal, AdminCircuitSession Circuit) SignIn(TimeProvider clock)
    {
        var sessions = new AdminSessions(Options.Create(new AdminAccountOptions { Login = "admin", Password = "Tr0ub4dor&3" }), clock);
        return (sessions.SignIn(), new AdminCircuitSession(sessions, clock));
    }

    private static Func<CircuitInboundActivityContext, Task> InboundActivity(AdminCircuitSession circuit) =>
        new AdminCircuitActivityHandler(circuit).CreateInboundActivityHandler(_ => Task.CompletedTask);

    // Its constructor is internal to Blazor, and the handler reads nothing from it.
    private static CircuitInboundActivityContext NewActivityContext() =>
        (CircuitInboundActivityContext)RuntimeHelpers.GetUninitializedObject(typeof(CircuitInboundActivityContext));

    private sealed class StepClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class AnyHub : Hub;

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public static readonly EmptyServiceProvider Instance = new();

        public object? GetService(Type serviceType) => null;
    }

    private sealed class Caller : HubCallerContext
    {
        public override string ConnectionId => "connection";

        public override string? UserIdentifier => null;

        public override ClaimsPrincipal? User => null;

        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();

        public override IFeatureCollection Features { get; } = new FeatureCollection();

        public override CancellationToken ConnectionAborted => CancellationToken.None;

        public override void Abort()
        {
            // Nothing to abort: no connection stands behind this caller.
        }
    }
}
