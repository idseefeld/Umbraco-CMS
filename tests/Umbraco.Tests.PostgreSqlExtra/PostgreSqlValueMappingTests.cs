using System.Data.Common;
using Npgsql;
using NUnit.Framework;
using Our.Umbraco.PostgreSql.Mappers;
using Our.Umbraco.PostgreSql.Services;
using Umbraco.Cms.Infrastructure.Persistence;

namespace Umbraco.Tests.PostgreSqlExtra;

[TestFixture]
internal sealed class PostgreSqlValueMappingTests
{
    private static readonly Guid _key = Guid.Parse("2f0d2a57-6b0a-4f4c-9f43-1d6d3a8b7c11");

    private static IEnumerable<DateTime> UnspecifiedDateTimes() =>
    [
        DateTime.MinValue,
        DateTime.MaxValue,
        new DateTime(2026, 6, 15, 12, 30, 45, DateTimeKind.Unspecified),
    ];

    private static DateTime MapParameter(DateTime value) =>
        (DateTime)new UmbracoPostgreSQLDatabaseType(null!).MapParameterValue(value);

    private static DateTime ConvertParameter(DateTime value)
    {
        using DbCommand command = new NpgsqlCommand("SELECT 1");
        Func<object, object>? converter = new PostgreSqlPocoMapper([]).GetParameterConverter(command, typeof(DateTime));
        return (DateTime)(converter is null ? value : converter(value));
    }

    private static object? ReadColumn(Type destinationType, object value)
    {
        Func<object, object?>? converter = new PostgreSqlPocoMapper([]).GetFromDbConverter(destinationType, value.GetType());
        return converter is null ? value : converter(value);
    }

    private static object? ReadScalar(IScalarMapper mapper, object value) => mapper.Map(value);

    [TestCaseSource(nameof(UnspecifiedDateTimes))]
    public void Unspecified_DateTime_Parameter_Is_Sent_As_The_Same_Utc_Value(DateTime value)
    {
        Assert.Multiple(() =>
        {
            Assert.That(MapParameter(value).Ticks, Is.EqualTo(value.Ticks));
            Assert.That(MapParameter(value).Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(ConvertParameter(value).Ticks, Is.EqualTo(value.Ticks));
            Assert.That(ConvertParameter(value).Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    [Test]
    public void Local_DateTime_Parameter_Is_Sent_As_The_Same_Instant_In_Utc()
    {
        var value = new DateTime(2026, 6, 15, 12, 30, 45, DateTimeKind.Local);

        Assert.Multiple(() =>
        {
            Assert.That(MapParameter(value), Is.EqualTo(value.ToUniversalTime()));
            Assert.That(MapParameter(value).Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(ConvertParameter(value), Is.EqualTo(value.ToUniversalTime()));
            Assert.That(ConvertParameter(value).Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    [Test]
    public void Utc_DateTime_Parameter_Is_Sent_Unchanged()
    {
        var value = new DateTime(2026, 6, 15, 12, 30, 45, DateTimeKind.Utc);

        Assert.Multiple(() =>
        {
            Assert.That(MapParameter(value), Is.EqualTo(value));
            Assert.That(MapParameter(value).Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(ConvertParameter(value), Is.EqualTo(value));
            Assert.That(ConvertParameter(value).Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    [Test]
    public void Guid_Column_Is_Read_From_Native_And_Text_Values()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ReadColumn(typeof(Guid), _key), Is.EqualTo(_key));
            Assert.That(ReadColumn(typeof(Guid), _key.ToString()), Is.EqualTo(_key));
            Assert.That(ReadColumn(typeof(Guid?), _key), Is.EqualTo(_key));
            Assert.That(ReadColumn(typeof(Guid?), _key.ToString()), Is.EqualTo(_key));
            Assert.That(ReadColumn(typeof(Guid?), "not a guid"), Is.Null);
        });
    }

    [Test]
    public void Long_Column_Is_Read_From_Numeric_And_Text_Values()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ReadColumn(typeof(long), -42L), Is.EqualTo(-42L));
            Assert.That(ReadColumn(typeof(long), -42), Is.EqualTo(-42L));
            Assert.That(ReadColumn(typeof(long), (short)-42), Is.EqualTo(-42L));
            Assert.That(ReadColumn(typeof(long), -42m), Is.EqualTo(-42L));
            Assert.That(ReadColumn(typeof(long), "-42"), Is.EqualTo(-42L));
        });
    }

    [Test]
    public void Guid_Scalar_Is_Read_From_Native_And_Text_Values()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ReadScalar(new PostgreSqlGuidScalarMapper(), _key), Is.EqualTo(_key));
            Assert.That(ReadScalar(new PostgreSqlGuidScalarMapper(), _key.ToString()), Is.EqualTo(_key));
            Assert.That(ReadScalar(new PostgreSqlNullableGuidScalarMapper(), _key), Is.EqualTo(_key));
            Assert.That(ReadScalar(new PostgreSqlNullableGuidScalarMapper(), _key.ToString()), Is.EqualTo(_key));
            Assert.That(ReadScalar(new PostgreSqlNullableGuidScalarMapper(), "not a guid"), Is.Null);
            Assert.That(ReadScalar(new PostgreSqlNullableGuidScalarMapper(), DBNull.Value), Is.Null);
        });
    }

    [Test]
    public void Long_Scalar_Is_Read_From_Numeric_And_Text_Values()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ReadScalar(new PostgreSqlLongScalarMapper(), -42L), Is.EqualTo(-42L));
            Assert.That(ReadScalar(new PostgreSqlLongScalarMapper(), -42), Is.EqualTo(-42L));
            Assert.That(ReadScalar(new PostgreSqlLongScalarMapper(), -42m), Is.EqualTo(-42L));
            Assert.That(ReadScalar(new PostgreSqlLongScalarMapper(), "-42"), Is.EqualTo(-42L));
            Assert.That(ReadScalar(new PostgreSqlLongScalarMapper(), DBNull.Value), Is.EqualTo(0L));
            Assert.That(ReadScalar(new PostgreSqlNullableLongScalarMapper(), -42L), Is.EqualTo(-42L));
            Assert.That(ReadScalar(new PostgreSqlNullableLongScalarMapper(), -42), Is.EqualTo(-42L));
            Assert.That(ReadScalar(new PostgreSqlNullableLongScalarMapper(), "not a number"), Is.Null);
            Assert.That(ReadScalar(new PostgreSqlNullableLongScalarMapper(), DBNull.Value), Is.Null);
        });
    }
}
