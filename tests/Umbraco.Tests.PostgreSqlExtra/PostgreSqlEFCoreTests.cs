using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using Umbraco.Cms.Persistence.EFCore.Scoping;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Umbraco.Persistence.EFCore.DbContext;

namespace Umbraco.Tests.PostgreSqlExtra;

[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
internal sealed class PostgreSqlEFCoreTests : PostgreSqlIntegrationTest
{
    private const string Marker = "extraConsoleProbe";
    private const string FailingSql = "SELECT 1/0 AS \"" + Marker + "\"";

    [Test]
    public void Failed_Command_Text_Is_Not_Written_To_The_Console()
    {
        TextWriter original = Console.Out;
        using var captured = new StringWriter();
        Console.SetOut(captured);
        try
        {
            using IEfCoreScope<TestUmbracoDbContext> scope = GetRequiredService<IEFCoreScopeProvider<TestUmbracoDbContext>>().CreateScope();

            Assert.CatchAsync<DbException>(() => scope.ExecuteWithContextAsync<Task>(
                async context => await context.Database.ExecuteSqlRawAsync(FailingSql)));
        }
        finally
        {
            Console.SetOut(original);
        }

        Assert.That(captured.ToString(), Does.Not.Contain(Marker));
    }
}
