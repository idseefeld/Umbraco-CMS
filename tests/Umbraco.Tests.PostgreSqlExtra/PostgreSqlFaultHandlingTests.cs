using Npgsql;
using NUnit.Framework;
using Our.Umbraco.PostgreSql.FaultHandling.Strategies;
using Our.Umbraco.PostgreSql.Services;

namespace Umbraco.Tests.PostgreSqlExtra;

[TestFixture]
internal sealed class PostgreSqlFaultHandlingTests
{
    private static PostgresException ServerError(string sqlState) => new("error", "ERROR", "ERROR", sqlState);

    [Test]
    public void Error_In_Aborted_Transaction_Is_Not_Transient() =>
        Assert.That(
            new NetworkConnectivityErrorDetectionStrategy().IsTransient(ServerError(PostgresErrorCodes.InFailedSqlTransaction)),
            Is.False);

    [TestCase(PostgresErrorCodes.DeadlockDetected)]
    [TestCase(PostgresErrorCodes.AdminShutdown)]
    [TestCase(PostgresErrorCodes.ActiveSqlTransaction)]
    [TestCase(PostgresErrorCodes.TransactionRollback)]
    public void Lock_And_Shutdown_Errors_Are_Busy_Or_Locked(string sqlState) =>
        Assert.That(ServerError(sqlState).IsBusyOrLocked(), Is.True);

    [TestCase(PostgresErrorCodes.UniqueViolation)]
    [TestCase(PostgresErrorCodes.UndefinedTable)]
    public void Other_Server_Errors_Are_Not_Busy_Or_Locked(string sqlState) =>
        Assert.That(ServerError(sqlState).IsBusyOrLocked(), Is.False);

    [Test]
    public void Client_Side_Error_Is_Not_Busy_Or_Locked() =>
        Assert.That(new NpgsqlException("connection lost").IsBusyOrLocked(), Is.False);
}
