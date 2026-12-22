using Microsoft.Extensions.Configuration;
using NPoco;
using NUnit.Framework;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;

namespace Umbraco.Tests.PostgreSqlExtra;

[TestFixture]
[UmbracoTest(
    Database = UmbracoTestOptions.Database.NewSchemaPerTest,
    Logger = UmbracoTestOptions.Logger.Console,
    WithApplication = true)]
internal sealed class PostgreSqlBulkInsertTests : UmbracoIntegrationTest
{
    private IConfiguration _settings = null!;

    [OneTimeSetUp]
    public void EnsureDisposableTestServer()
    {
        _settings = SecurityTestConfiguration.Build();
        var guard = TestEnvironmentGuard.Evaluate(_settings);

        if (!guard.IsConfirmed)
        {
            Assert.Ignore("Set PostgreSqlSecurity:ConfirmDisposableTestServer=true to confirm the target is a dedicated test server.");
        }

        if (guard.Violations.Count > 0)
        {
            Assert.Fail("Unsafe test environment: " + string.Join(" ", guard.Violations));
        }
    }

    protected override void SetUpTestConfiguration(IConfigurationBuilder configBuilder) =>
        configBuilder.AddConfiguration(SecurityTestConfiguration.Build());

    [Test]
    public void Can_Complete_Owned_Transaction_When_Bulk_Inserting()
    {
        using IUmbracoDatabase database = GetRequiredService<IUmbracoDatabaseFactory>().CreateDatabase();
        var identity = $"bulk-insert-{Guid.NewGuid():N}";
        var record = new BulkInsertRecord
        {
            Address = "localhost",
            ComputerName = identity,
            RegisteredDate = DateTime.UtcNow,
            IsActive = true,
            IsSchedulingPublisher = false,
            LastNotifiedDate = DateTime.UtcNow,
        };

        Assert.That(database.InTransaction, Is.False);
        Assert.That(database.BulkInsertRecords([record]), Is.EqualTo(1));
        Assert.That(database.InTransaction, Is.False);
        Assert.That(
            database.ExecuteScalar<int>("SELECT COUNT(*) FROM \"umbracoServer\" WHERE \"computerName\" = @0", identity),
            Is.EqualTo(1));
    }

    [TableName("umbracoServer")]
    [PrimaryKey("id", AutoIncrement = true)]
    [ExplicitColumns]
    private sealed class BulkInsertRecord
    {
        [Column("id")]
        public int Id { get; set; }

        [Column("address")]
        public string Address { get; set; } = string.Empty;

        [Column("computerName")]
        public string ComputerName { get; set; } = string.Empty;

        [Column("registeredDate")]
        public DateTime RegisteredDate { get; set; }

        [Column("lastNotifiedDate")]
        public DateTime LastNotifiedDate { get; set; }

        [Column("isActive")]
        public bool IsActive { get; set; }

        [Column("isSchedulingPublisher")]
        public bool IsSchedulingPublisher { get; set; }
    }
}
