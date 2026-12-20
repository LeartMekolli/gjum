using System.Reflection;

namespace Gjum.Domain.Tests;

// Gjum.Domain holds the tricky rules (nights across midnight, time zones, insights, sync conflicts)
// and must stay free of frameworks and packages so it can be unit tested in isolation.
public class DomainDependencyTests
{
    [Fact]
    public void Domain_references_only_dotnet_assemblies()
    {
        var domain = Assembly.Load(new AssemblyName("Gjum.Domain"));

        var foreign = domain.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name != "netstandard" && !name.StartsWith("System", StringComparison.Ordinal))
            .ToList();

        Assert.Empty(foreign);
    }
}
