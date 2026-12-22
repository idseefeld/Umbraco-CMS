using NPoco;
using NUnit.Framework;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseModelDefinitions;
using Umbraco.Cms.Infrastructure.Persistence.SqlSyntax;
using Umbraco.Cms.Infrastructure.Scoping;
using Umbraco.Cms.Tests.Common.Testing;

namespace Umbraco.Tests.PostgreSqlExtra;

[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
internal sealed class PostgreSqlSyntaxProviderTests : PostgreSqlIntegrationTest
{
    [Test]
    public void Current_Utc_Date_Default_Is_The_Current_Instant_In_Any_Session_Time_Zone()
    {
        using IScope scope = ScopeProvider.CreateScope();
        IUmbracoDatabase database = scope.Database;
        ISqlSyntaxProvider syntax = database.SqlContext.SqlSyntax;
        TableDefinition table = DefinitionFactory.GetTableDefinition(typeof(DefaultedRow), syntax);

        database.Execute("SET LOCAL TIME ZONE 'Asia/Tokyo'");
        database.Execute(syntax.Format(table));
        database.Execute("INSERT INTO \"extraDefaultedRow\" (\"id\") VALUES (1)");
        DateTime created = database.ExecuteScalar<DateTime>("SELECT \"created\" FROM \"extraDefaultedRow\"");

        Assert.That(created, Is.EqualTo(DateTime.UtcNow).Within(TimeSpan.FromMinutes(10)));
    }

    [Test]
    public void Schema_Is_Inspected_In_Every_Schema_On_The_Search_Path()
    {
        using IScope scope = ScopeProvider.CreateScope();
        IUmbracoDatabase database = scope.Database;
        ISqlSyntaxProvider syntax = database.SqlContext.SqlSyntax;

        database.Execute("CREATE TABLE \"extraHidden\" (\"id\" INTEGER NOT NULL CONSTRAINT \"PK_extraHidden\" PRIMARY KEY)");
        database.Execute("CREATE SCHEMA \"extraFirst\"");
        database.Execute("CREATE SCHEMA \"extraSecond\"");
        database.Execute("CREATE TABLE \"extraFirst\".\"extraOne\" (\"id\" INTEGER NOT NULL CONSTRAINT \"PK_extraOne\" PRIMARY KEY, \"name\" TEXT NULL DEFAULT 'none')");
        database.Execute("CREATE INDEX \"IX_extraOne_name\" ON \"extraFirst\".\"extraOne\" (\"name\")");
        database.Execute("CREATE TABLE \"extraSecond\".\"extraTwo\" (\"id\" INTEGER NOT NULL CONSTRAINT \"PK_extraTwo\" PRIMARY KEY)");
        database.Execute("SET LOCAL search_path TO \"extraFirst\", \"extraSecond\"");

        Assert.Multiple(() =>
        {
            Assert.That(syntax.GetTablesInSchema(database), Is.EquivalentTo(new[] { "extraOne", "extraTwo" }));
            Assert.That(syntax.DoesTableExist(database, "extraOne"), Is.True);
            Assert.That(syntax.DoesTableExist(database, "extraTwo"), Is.True);
            Assert.That(syntax.DoesTableExist(database, "extraHidden"), Is.False);
            Assert.That(syntax.GetColumnsInSchema(database).Select(x => $"{x.TableName}.{x.ColumnName}"), Is.EquivalentTo(new[] { "extraOne.id", "extraOne.name", "extraTwo.id" }));
            Assert.That(syntax.GetConstraintsPerTable(database).Select(x => x.Item1).Distinct(), Is.EquivalentTo(new[] { "extraOne", "extraTwo" }));
            Assert.That(syntax.GetConstraintsPerColumn(database).Select(x => $"{x.Item1}.{x.Item2}:{x.Item3}"), Is.EquivalentTo(new[] { "extraOne.id:PK_extraOne", "extraTwo.id:PK_extraTwo" }));
            Assert.That(syntax.GetDefinedIndexes(database).Select(x => $"{x.Item1}.{x.Item3}:{x.Item2}"), Is.EquivalentTo(new[] { "extraOne.name:IX_extraOne_name" }));
            Assert.That(syntax.DoesPrimaryKeyExist(database, "extraTwo", "PK_extraTwo"), Is.True);
            Assert.That(syntax.DoesPrimaryKeyExist(database, "extraHidden", "PK_extraHidden"), Is.False);
            Assert.That(syntax.TryGetDefaultConstraint(database, "extraOne", "name", out _), Is.True);
        });
    }

    [Test]
    public void Constraints_Per_Table_Are_The_Keys_And_Unique_Constraints_With_Their_Names()
    {
        using IScope scope = ScopeProvider.CreateScope();
        IUmbracoDatabase database = scope.Database;
        ISqlSyntaxProvider syntax = database.SqlContext.SqlSyntax;

        database.Execute("CREATE TABLE \"extraOne\" (\"id\" INTEGER NOT NULL CONSTRAINT \"PK_extraOne\" PRIMARY KEY, \"code\" INTEGER NOT NULL CONSTRAINT \"UQ_extraOne_code\" UNIQUE)");
        database.Execute("CREATE TABLE \"extraTwo\" (\"id\" INTEGER NOT NULL CONSTRAINT \"PK_extraTwo\" PRIMARY KEY, \"oneId\" INTEGER NOT NULL CONSTRAINT \"FK_extraTwo_extraOne_id\" REFERENCES \"extraOne\" (\"id\"))");

        Assert.That(
            syntax.GetConstraintsPerTable(database).Where(x => x.Item1.StartsWith("extra")).Select(x => $"{x.Item1}:{x.Item2}"),
            Is.EquivalentTo(new[] { "extraOne:PK_extraOne", "extraOne:UQ_extraOne_code", "extraTwo:PK_extraTwo", "extraTwo:FK_extraTwo_extraOne_id" }));
    }

    [Test]
    public void Orderable_Strings_Sort_Like_The_Values_They_Represent()
    {
        using IScope scope = ScopeProvider.CreateScope();
        IUmbracoDatabase database = scope.Database;
        ISqlSyntaxProvider syntax = database.SqlContext.SqlSyntax;
        database.Execute("SET LOCAL TIME ZONE 'Europe/Berlin'");

        Assert.Multiple(() =>
        {
            AssertSortsAscending(
                database,
                syntax.ConvertIntegerToOrderableString,
                "INTEGER",
                ["-2147483648", "-40", "-6", "-5", "0", "3", "123456780", "123456789", "2147483647"]);

            // Neighbours differ in the last digit a decimal column of the provider or a .NET decimal can hold.
            AssertSortsAscending(
                database,
                syntax.ConvertDecimalToOrderableString,
                "NUMERIC",
                [
                    "-99999999999999999999999999999999.999999", "-79228162514264337593543950335", "-12345.678", "-1.5", "-1.25",
                    "-0.000000002", "-0.000000001", "-0.0000000000000000000000000001", "0", "0.0000000000000000000000000001",
                    "0.000000001", "0.000000002", "1.25", "1.5", "7", "10.1", "79228162514264337593543950335",
                    "99999999999999999999999999999999.999999",
                ]);

            // The second value falls in the hour that local time repeats when daylight saving time ends.
            AssertSortsAscending(
                database,
                syntax.ConvertDateToOrderableString,
                "TIMESTAMPTZ",
                ["'2026-10-25T00:30:00Z'", "'2026-10-25T01:15:00Z'", "'2026-10-25T02:00:00Z'"]);
        });
    }

    private static void AssertSortsAscending(IUmbracoDatabase database, string orderableStringFormat, string type, string[] ascendingValues)
    {
        var rows = string.Join(", ", ascendingValues.Select((value, position) => $"({position}, CAST({value} AS {type}))"));
        var source = $"FROM (VALUES {rows}) AS source (\"position\", \"value\")";
        var orderableString = string.Format(orderableStringFormat, "\"value\"");

        Assert.That(
            database.Fetch<int>($"SELECT \"position\" {source} ORDER BY {orderableString}"),
            Is.EqualTo(Enumerable.Range(0, ascendingValues.Length)));
        Assert.That(
            database.ExecuteScalar<int>($"SELECT COUNT(DISTINCT {orderableString}) {source}"),
            Is.EqualTo(ascendingValues.Length));
    }

    [TableName("extraDefaultedRow")]
    [PrimaryKey("id", AutoIncrement = false)]
    [ExplicitColumns]
    private sealed class DefaultedRow
    {
        [Column("id")]
        [PrimaryKeyColumn(AutoIncrement = false)]
        public int Id { get; set; }

        [Column("created")]
        [Constraint(Default = SystemMethods.CurrentUTCDateTime)]
        public DateTime Created { get; set; }
    }
}
