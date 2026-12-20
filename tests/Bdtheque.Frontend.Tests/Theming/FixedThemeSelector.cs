using Bdtheque.Frontend.Theming;

namespace Bdtheque.Frontend.Tests.Theming;

/// <summary>A theme chosen by the test, in place of the one a request draws or chooses.</summary>
internal sealed class FixedThemeSelector(Theme theme) : IThemeSelector
{
    public Theme Current => theme;
}
