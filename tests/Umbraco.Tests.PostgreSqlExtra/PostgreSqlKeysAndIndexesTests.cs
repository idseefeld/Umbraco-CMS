using System.Data;
using NPoco;
using NUnit.Framework;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Migrations.Upgrade;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseModelDefinitions;
using Umbraco.Cms.Infrastructure.Persistence.SqlSyntax;
using Umbraco.Cms.Infrastructure.Scoping;
using Umbraco.Cms.Tests.Common.Testing;

namespace Umbraco.Tests.PostgreSqlExtra;

[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
internal sealed class PostgreSqlKeysAndIndexesTests : PostgreSqlIntegrationTest
{
    [Test]
    public void Foreign_Key_Applies_Its_Delete_And_Update_Rules()
    {
        using IScope scope = ScopeProvider.CreateScope();
        IUmbracoDatabase database = scope.Database;
        ISqlSyntaxProvider syntax = database.SqlContext.SqlSyntax;
        syntax.HandleCreateTable(database, DefinitionFactory.GetTableDefinition(typeof(ParentRow), syntax));
        syntax.HandleCreateTable(database, DefinitionFactory.GetTableDefinition(typeof(ChildRow), syntax));
        database.Execute("INSERT INTO \"extraParent\" (\"id\", \"alias\") VALUES (1, 'one'), (2, 'two')");
        database.Execute("INSERT INTO \"extraChild\" (\"id\", \"parentId\") VALUES (10, 1), (20, 2)");

        database.Execute("UPDATE \"extraParent\" SET \"id\" = 3 WHERE \"id\" = 1");
        database.Execute("DELETE FROM \"extraParent\" WHERE \"id\" = 2");

        Assert.That(database.Fetch<int>("SELECT \"parentId\" FROM \"extraChild\""), Is.EqualTo(new[] { 3 }));
    }

    [Test]
    public async Task Keys_And_Indexes_Can_Be_Deleted_And_Created_Again()
    {
        var upgrader = new Upgrader(new MigrationPlan("extra").From(string.Empty).To<RecreateKeysAndIndexes>("done"));

        var result = await upgrader.ExecuteAsync(
            GetRequiredService<IMigrationPlanExecutor>(),
            ScopeProvider,
            GetRequiredService<IKeyValueService>());

        Assert.That(result.Successful, Is.True, () => $"{result.Exception}");

        using IScope scope = ScopeProvider.CreateScope();
        IUmbracoDatabase database = scope.Database;
        ISqlSyntaxProvider syntax = database.SqlContext.SqlSyntax;
        Assert.Multiple(() =>
        {
            Assert.That(
                syntax.GetConstraintsPerTable(database).Where(x => x.Item1.StartsWith("extra")).Select(x => $"{x.Item1}:{x.Item2}"),
                Is.EquivalentTo(new[] { "extraParent:PK_extraParent", "extraChild:PK_extraChild", "extraChild:FK_extraChild_extraParent_id" }));
            Assert.That(
                syntax.GetDefinedIndexes(database).Where(x => x.Item1.StartsWith("extra")).Select(x => $"{x.Item1}.{x.Item3}:{x.Item2}"),
                Is.EquivalentTo(new[] { "extraParent.alias:IX_extraParent_alias" }));
        });
    }

    private sealed class RecreateKeysAndIndexes(IMigrationContext context) : MigrationBase(context)
    {
        protected override void Migrate()
        {
            Create.Table<ParentRow>().Do();
            Create.Table<ChildRow>().Do();
            Create.UniqueConstraint("UQ_extraChild_parentId").OnTable("extraChild").Column("parentId").Do();

            Delete.KeysAndIndexes<ChildRow>().Do();
            Delete.KeysAndIndexes<ParentRow>().Do();

            Create.KeysAndIndexes<ParentRow>().Do();
            Create.KeysAndIndexes<ChildRow>().Do();
        }
    }

    [TableName("extraParent")]
    [PrimaryKey("id", AutoIncrement = false)]
    [ExplicitColumns]
    private sealed class ParentRow
    {
        [Column("id")]
        [PrimaryKeyColumn(AutoIncrement = false)]
        public int Id { get; set; }

        [Column("alias")]
        [Index(IndexTypes.UniqueNonClustered)]
        public string Alias { get; set; } = string.Empty;
    }

    [TableName("extraChild")]
    [PrimaryKey("id", AutoIncrement = false)]
    [ExplicitColumns]
    private sealed class ChildRow
    {
        [Column("id")]
        [PrimaryKeyColumn(AutoIncrement = false)]
        public int Id { get; set; }

        [Column("parentId")]
        [ForeignKey(typeof(ParentRow), OnDelete = Rule.Cascade, OnUpdate = Rule.Cascade)]
        public int ParentId { get; set; }
    }
}
