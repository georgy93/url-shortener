namespace UrlShortener.UnitTests;

using NetArchTest.Rules;
using System.Reflection;

// The layers are folders of one project rather than projects, so the compiler no longer stops an inner layer
// from using an outer one. These tests do: Web -> Infrastructure -> Application -> Domain, never the other way.
public class ArchitectureTests
{
    private const string Domain = "UrlShortener.Domain";
    private const string Application = "UrlShortener.Application";
    private const string Infrastructure = "UrlShortener.Infrastructure";
    private const string Web = "UrlShortener.Web";

    private static readonly Assembly ApiAssembly = typeof(Program).Assembly;

    [Fact]
    public void Domain_Depends_On_No_Other_Layer_Nor_On_Data_Access()
    {
        AssertNoDependency(Domain, Application, Infrastructure, Web,
            "Microsoft.EntityFrameworkCore", "Npgsql", "Dapper", "StackExchange.Redis", "ZiggyCreatures", "MediatR", "FluentValidation");
    }

    [Fact]
    public void Application_Depends_Only_On_The_Domain_And_On_Abstractions()
    {
        // Reads use Dapper over System.Data's DbDataSource and Microsoft's HybridCache abstraction,
        // so neither Postgres, Redis nor FusionCache leaks into the use cases.
        AssertNoDependency(Application, Infrastructure, Web,
            "Microsoft.EntityFrameworkCore", "Npgsql", "StackExchange.Redis", "ZiggyCreatures");
    }

    [Fact]
    public void Infrastructure_Does_Not_Depend_On_The_Web_Layer()
    {
        AssertNoDependency(Infrastructure, Web);
    }

    [Fact]
    public void Every_Layer_Has_Types()
    {
        // Guards the tests above from passing only because a namespace was renamed.
        Assert.All([Domain, Application, Infrastructure, Web], layer =>
            Assert.NotEmpty(Types.InAssembly(ApiAssembly).That().ResideInNamespaceStartingWith(layer).GetTypes()));
    }

    private static void AssertNoDependency(string layer, params string[] forbidden)
    {
        var result = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespaceStartingWith(layer)
            .ShouldNot().HaveDependencyOnAny(forbidden)
            .GetResult();

        Assert.True(result.IsSuccessful, $"{layer} depends on [{string.Join(", ", forbidden)}] in: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}
