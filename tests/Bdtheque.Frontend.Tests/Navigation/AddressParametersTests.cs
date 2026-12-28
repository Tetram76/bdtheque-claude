using System.Reflection;
using Bdtheque.Frontend.Navigation;
using Microsoft.AspNetCore.Components;

namespace Bdtheque.Frontend.Tests.Navigation;

/// <summary>
/// The parameters of an address that Blazor supplies are texts: it throws on a value it cannot convert to another type, and any
/// address written by hand would fail with a technical error. A page that needs a typed one parses the address itself
/// (e.g. <see cref="MergeQuery"/>), and leaves out what it cannot read.
/// </summary>
public sealed class AddressParametersTests
{
    [Fact]
    public void ParametersSuppliedFromTheQuery_AreTexts()
    {
        var parameters = typeof(AppPaths).Assembly.GetTypes()
            .SelectMany(type => type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(property => property.IsDefined(typeof(SupplyParameterFromQueryAttribute)))
            .ToList();

        Assert.NotEmpty(parameters);
        Assert.Empty(parameters.Where(property => property.PropertyType != typeof(string)).Select(property => $"{property.DeclaringType}.{property.Name}"));
    }
}
