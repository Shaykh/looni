using Shouldly;

namespace Pnmt.SharedKernel.UnitTests;

public sealed class ResultTests
{
    private static readonly Error NotFound = new(ErrorCodes.DocumentNotFound, "Document introuvable.", ErrorCategory.NotFound);

    [Fact]
    public void Success_is_successful_and_has_no_error()
    {
        var result = Result.Success();

        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => result.Error);
    }

    [Fact]
    public void Failure_carries_the_error()
    {
        var result = Result.Failure(NotFound);

        result.IsSuccess.ShouldBeFalse();
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(NotFound);
    }

    [Fact]
    public void Error_converts_implicitly_to_result()
    {
        Result result = NotFound;

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(NotFound);
    }

    [Fact]
    public void Value_converts_implicitly_to_successful_result()
    {
        Result<int> result = 42;

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(42);
    }

    [Fact]
    public void Error_converts_implicitly_to_failed_typed_result_without_value()
    {
        Result<int> result = NotFound;

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(NotFound);
        Should.Throw<InvalidOperationException>(() => result.Value);
    }
}
