using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using Umbraco.Cms.Tests.Integration.Testing;

namespace Umbraco.Tests.PostgreSqlExtra;

/// <summary>
///     Base class for fixtures that run against the disposable PostgreSQL test server.
/// </summary>
internal abstract class PostgreSqlIntegrationTest : UmbracoIntegrationTest
{
    /// <summary>
    ///     Skips or fails the running test unless the configured server is confirmed to be disposable.
    /// </summary>
    /// <returns>The test configuration.</returns>
    internal static IConfiguration EnsureDisposableTestServer()
    {
        IConfiguration configuration = SecurityTestConfiguration.Build();
        TestEnvironmentGuardResult guard = TestEnvironmentGuard.Evaluate(configuration);

        if (!guard.IsConfirmed)
        {
            Assert.Ignore("Set PostgreSqlSecurity:ConfirmDisposableTestServer=true to confirm the target is a dedicated test server.");
        }

        if (guard.Violations.Count > 0)
        {
            Assert.Fail("Unsafe test environment: " + string.Join(" ", guard.Violations));
        }

        return configuration;
    }

    [OneTimeSetUp]
    public void ConfirmDisposableTestServer() => EnsureDisposableTestServer();

    protected override void SetUpTestConfiguration(IConfigurationBuilder configBuilder) =>
        configBuilder.AddConfiguration(SecurityTestConfiguration.Build());
}
