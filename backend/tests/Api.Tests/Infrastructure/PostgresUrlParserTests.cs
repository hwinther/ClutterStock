using ClutterStock.Infrastructure;
using Npgsql;

namespace ClutterStock.Api.Tests.Infrastructure;

/// <summary>
///     <see cref="PostgresUrlParser" /> turns the <c>postgres[ql]://</c> URLs used across docker and
///     Kubernetes into the native Npgsql connection string format. Everything here is a pure string
///     transformation, so the tests assert on the parsed connection string rather than on the exact
///     key order Npgsql happens to emit.
/// </summary>
public sealed class PostgresUrlParserTests
{
    [Theory]
    [InlineData("Host=localhost;Database=clutterstock;Username=postgres")]
    [InlineData("")]
    [InlineData("postgres")]
    [InlineData("postgresX://localhost/clutterstock")]
    [InlineData("mysql://localhost/clutterstock")]
    public void Parse_NotAPostgresUrl_ReturnsTheValueUnchanged(string value)
    {
        Assert.Equal(value, PostgresUrlParser.Parse(value));
    }

    [Theory]
    [InlineData("postgresql://localhost/clutterstock")]
    [InlineData("postgres://localhost/clutterstock")]
    [InlineData("POSTGRESQL://localhost/clutterstock")]
    [InlineData("PostgreSQL://localhost/clutterstock")]
    public void Parse_PostgresUrl_IsSchemeCaseInsensitive(string value)
    {
        var parsed = new NpgsqlConnectionStringBuilder(PostgresUrlParser.Parse(value));

        Assert.Equal("localhost", parsed.Host);
        Assert.Equal("clutterstock", parsed.Database);
    }

    [Fact]
    public void Parse_UrlWithoutPort_UsesTheDefaultPostgresPort()
    {
        var parsed = new NpgsqlConnectionStringBuilder(PostgresUrlParser.Parse("postgresql://db.example.com/clutterstock"));

        Assert.Equal(5432, parsed.Port);
    }

    [Fact]
    public void Parse_UrlWithPort_KeepsIt()
    {
        var parsed = new NpgsqlConnectionStringBuilder(PostgresUrlParser.Parse("postgresql://db.example.com:6543/clutterstock"));

        Assert.Equal(6543, parsed.Port);
    }

    [Fact]
    public void Parse_UrlWithoutDatabase_LeavesTheDatabaseUnset()
    {
        var parsed = new NpgsqlConnectionStringBuilder(PostgresUrlParser.Parse("postgresql://db.example.com"));

        Assert.Equal("db.example.com", parsed.Host);
        Assert.Null(parsed.Database);
    }

    [Fact]
    public void Parse_UrlWithRootPath_LeavesTheDatabaseUnset()
    {
        var parsed = new NpgsqlConnectionStringBuilder(PostgresUrlParser.Parse("postgresql://db.example.com/"));

        Assert.Null(parsed.Database);
    }

    [Fact]
    public void Parse_UrlWithUserOnly_SetsTheUsernameAndNoPassword()
    {
        var parsed = new NpgsqlConnectionStringBuilder(PostgresUrlParser.Parse("postgresql://clutterstock@db.example.com/clutterstock"));

        Assert.Equal("clutterstock", parsed.Username);
        Assert.Null(parsed.Password);
    }

    [Fact]
    public void Parse_UrlWithUserAndPassword_SetsBoth()
    {
        var parsed = new NpgsqlConnectionStringBuilder(PostgresUrlParser.Parse("postgresql://clutterstock:s3cret@db.example.com/clutterstock"));

        Assert.Equal("clutterstock", parsed.Username);
        Assert.Equal("s3cret", parsed.Password);
    }

    [Fact]
    public void Parse_UrlWithEncodedCredentials_UnescapesThem()
    {
        // %40 is '@', %3A is ':' — both are legal inside userinfo and must survive as literals.
        var parsed = new NpgsqlConnectionStringBuilder(
            PostgresUrlParser.Parse("postgresql://user%40example.com:p%40ss%3Aword@db.example.com/clutterstock"));

        Assert.Equal("user@example.com", parsed.Username);
        Assert.Equal("p@ss:word", parsed.Password);
    }

    [Fact]
    public void Parse_UrlWithEncodedDatabase_UnescapesIt()
    {
        var parsed = new NpgsqlConnectionStringBuilder(PostgresUrlParser.Parse("postgresql://db.example.com/my%20database"));

        Assert.Equal("my database", parsed.Database);
    }

    [Fact]
    public void Parse_UrlWithOptions_AppliesThemToTheConnectionString()
    {
        var parsed = new NpgsqlConnectionStringBuilder(
            PostgresUrlParser.Parse("postgresql://db.example.com/clutterstock?SslMode=Require&Pooling=true&MaxPoolSize=5"));

        Assert.Equal(SslMode.Require, parsed.SslMode);
        Assert.True(parsed.Pooling);
        Assert.Equal(5, parsed.MaxPoolSize);
    }

    [Fact]
    public void Parse_UrlWithCredentialsAndOptions_SetsEverything()
    {
        var parsed = new NpgsqlConnectionStringBuilder(
            PostgresUrlParser.Parse("postgresql://clutterstock:s3cret@db.example.com:6543/clutterstock?SslMode=Disable"));

        Assert.Equal("clutterstock", parsed.Username);
        Assert.Equal("s3cret", parsed.Password);
        Assert.Equal("db.example.com", parsed.Host);
        Assert.Equal(6543, parsed.Port);
        Assert.Equal("clutterstock", parsed.Database);
        Assert.Equal(SslMode.Disable, parsed.SslMode);
    }

    [Fact]
    public void Parse_RoundTripsThroughNpgsql()
    {
        // The parser's only consumer is AddInfrastructure, which hands the result to UseNpgsql.
        var parsed = new NpgsqlConnectionStringBuilder(
            PostgresUrlParser.Parse("postgresql://clutterstock:s3cret@db.example.com:6543/clutterstock?SslMode=Require"));

        Assert.Equal("db.example.com", parsed.Host);
        Assert.Equal(6543, parsed.Port);
        Assert.Equal("clutterstock", parsed.Database);
        Assert.Equal(SslMode.Require, parsed.SslMode);
    }
}
