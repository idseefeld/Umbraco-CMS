using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NUnit.Framework;
using Our.Umbraco.PostgreSql.Services;

namespace Umbraco.Tests.PostgreSqlExtra;

[TestFixture]
internal sealed class PostgreSqlDatabaseCreatorTests
{
    private readonly PostgreSqlDatabaseCreator _creator = new(NullLogger<PostgreSqlDatabaseCreator>.Instance);
    private string _masterConnectionString = null!;
    private string _connectionString = null!;
    private string _databaseName = null!;

    [SetUp]
    public void SetUp()
    {
        IConfiguration configuration = PostgreSqlIntegrationTest.EnsureDisposableTestServer();
        _masterConnectionString = configuration["Tests:Database:SQLServerMasterConnectionString"]!;
        _databaseName = $"{configuration["PostgreSqlSecurity:RequiredDatabasePrefix"]}-creator-{Guid.NewGuid():N}";
        _connectionString = new NpgsqlConnectionStringBuilder(_masterConnectionString) { Database = _databaseName }.ConnectionString;
    }

    [TearDown]
    public void TearDown()
    {
        if (_databaseName is not null)
        {
            Execute(_masterConnectionString, $"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)");
        }
    }

    [Test]
    public void Creates_A_Database_That_Does_Not_Exist()
    {
        _creator.Create(_connectionString);

        Assert.That(Execute(_connectionString, "SELECT current_database()"), Is.EqualTo(_databaseName));
    }

    [Test]
    public void Leaves_An_Existing_Database_In_Place()
    {
        _creator.Create(_connectionString);
        Execute(_connectionString, "CREATE TABLE \"marker\" (\"id\" INTEGER)");

        _creator.Create(_connectionString);

        Assert.That(Execute(_connectionString, "SELECT COUNT(*) FROM information_schema.tables WHERE table_name = 'marker'"), Is.EqualTo(1L));
    }

    [Test]
    public void Accepts_An_Existing_Database_Without_The_Right_To_Create_Databases()
    {
        var role = $"extra_creator_{Guid.NewGuid():N}";
        var password = Guid.NewGuid().ToString("N");
        var connectionString = new NpgsqlConnectionStringBuilder(_connectionString) { Username = role, Password = password }.ConnectionString;
        Assume.That(
            () => Execute(_masterConnectionString, $"CREATE ROLE \"{role}\" LOGIN NOCREATEDB PASSWORD '{password}'"),
            Throws.Nothing,
            "The test server login cannot create roles.");

        try
        {
            Execute(_masterConnectionString, $"CREATE DATABASE \"{_databaseName}\" OWNER \"{role}\"");
            Assume.That(() => Execute(connectionString, "SELECT 1"), Throws.Nothing, "The test server does not let a new role log in.");

            Assert.That(() => _creator.Create(connectionString), Throws.Nothing);
        }
        finally
        {
            // The role owns the database, so the database has to go first.
            Execute(_masterConnectionString, $"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)");
            Execute(_masterConnectionString, $"DROP ROLE IF EXISTS \"{role}\"");
        }
    }

    private static object? Execute(string connectionString, string sql)
    {
        using NpgsqlDataSource dataSource = NpgsqlDataSource.Create(connectionString);
        using NpgsqlCommand command = dataSource.CreateCommand(sql);
        return command.ExecuteScalar();
    }
}
