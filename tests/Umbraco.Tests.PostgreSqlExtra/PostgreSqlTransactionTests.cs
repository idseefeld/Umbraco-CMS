using System.Diagnostics;
using Npgsql;
using NUnit.Framework;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Infrastructure.Scoping;
using Umbraco.Cms.Tests.Common.Testing;

namespace Umbraco.Tests.PostgreSqlExtra;

[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
internal sealed class PostgreSqlTransactionTests : PostgreSqlIntegrationTest
{
    [Test]
    public void Statement_In_Aborted_Transaction_Fails_Without_Being_Retried()
    {
        using IScope scope = ScopeProvider.CreateScope();
        IUmbracoDatabase database = scope.Database;
        Assert.Throws<PostgresException>(() => database.Execute("SELECT 1/0"));

        var stopwatch = Stopwatch.StartNew();
        PostgresException? exception = Assert.Throws<PostgresException>(() => database.Execute("SELECT 1"));
        stopwatch.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(exception!.SqlState, Is.EqualTo(PostgresErrorCodes.InFailedSqlTransaction));
            Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(3)));
        });
    }
}
