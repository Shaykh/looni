using Pnmt.Infrastructure.Common.Http;
using Pnmt.SharedKernel;
using Shouldly;

namespace Pnmt.IntegrationTests.Unit;

public sealed class ETagTests
{
    [Fact]
    public void Format_builds_a_weak_etag() => ETag.Format(42).ShouldBe("W/\"42\"");

    [Fact]
    public void ParseRequired_returns_the_version() => ETag.ParseRequired(" W/\"42\" ").Value.ShouldBe(42u);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ParseRequired_requires_the_header(string? ifMatch)
    {
        var result = ETag.ParseRequired(ifMatch);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe(ErrorCodes.ConcurrencyPreconditionRequired);
        result.Error.Category.ShouldBe(ErrorCategory.PreconditionRequired);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("\"42\"")]
    [InlineData("W/\"\"")]
    [InlineData("W/\"abc\"")]
    [InlineData("W/\"-1\"")]
    public void ParseRequired_treats_an_unreadable_value_as_stale(string ifMatch)
    {
        var result = ETag.ParseRequired(ifMatch);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe(ErrorCodes.ConcurrencyStale);
        result.Error.Category.ShouldBe(ErrorCategory.PreconditionFailed);
    }
}
