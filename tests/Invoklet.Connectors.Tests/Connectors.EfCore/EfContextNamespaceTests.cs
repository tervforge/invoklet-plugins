using Invoklet.Connectors.EfCore;
using Invoklet.Connectors.SqlServer;
using Invoklet.Contracts.Connections;
using Invoklet.Format.MdRun;
using Moq;
using Xunit;

namespace Invoklet.Connectors.Tests.Connectors.EfCore;

// The context's namespace is the connection's code name, so a row type a script writes out keeps its name when the tables change.
public sealed class EfContextNamespaceTests
{
    private static readonly MdRunConnection Shop = new()
    {
        Name = "shop",
        Driver = new SqlServerConnectionDriver().Id,
        Params = new(StringComparer.Ordinal) { ["connectionString"] = MdRunValue.Of("Server=.;Database=shop;Integrated Security=true") },
    };

    private static EfEntity Table(string name) => new("dbo", name.ToLowerInvariant(), false, name, name + "s", [new("id", "Id", "int", "int", true, true, 1)]);

    private static GeneratedConnections Generate(params EfEntity[] entities)
    {
        var driver = new SqlServerConnectionDriver();
        var schemas = new Mock<IConnectionSchemaSource>();
        schemas.Setup(s => s.Get(Shop, It.IsAny<string?>())).Returns(driver.SchemaOf(entities));
        var drivers = new ConnectionDriverRegistry();
        drivers.Register(driver);
        return GeneratedConnections.For([Shop], MdRunLanguage.CSharp, driver.Packages.Keys, drivers, schemas.Object)!;
    }

    [Fact]
    public void CreateClient_TheTablesChange_KeepsTheNamespaceOfTheConnection()
    {
        // Act
        var before = Generate(Table("Customer"));
        var after = Generate(Table("Customer"), Table("Posting"));

        // Assert
        foreach (var generated in new[] { before, after })
        {
            Assert.Empty(generated.Errors);
            var context = Assert.Single(generated.Files);
            Assert.Equal("Shop.InvokletDatabases.Shop.cs", context.Name);
            Assert.Contains("namespace InvokletDatabases.Shop;", context.Text, StringComparison.Ordinal);
            Assert.Contains("public sealed class ShopClient : global::InvokletDatabases.Shop.Database", generated.Source, StringComparison.Ordinal);
        }
        Assert.Contains("public sealed class Posting", after.Files[0].Text, StringComparison.Ordinal);
    }
}
