using FluentValidation;
using FluentValidation.Results;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.IntegrationTests.Platform;
using Shouldly;

namespace Pnmt.IntegrationTests.Unit;

public sealed class ValidationFailureTests
{
    [Fact]
    public void Validation_exception_carries_the_failures_and_no_value_of_the_command()
    {
        const string Secret = "value-that-must-not-reach-the-logs";
        var command = new RecordEntry(Guid.CreateVersion7(), "code", Secret);
        ValidationFailure[] failures = [new("OwnerLabel", "Trop long.")];

        var exception = Should.Throw<ValidationException>(() => new RedactedFailureAction<RecordEntry>().Throw(command, failures));

        exception.Errors.ShouldBe(failures);
        exception.ToString().ShouldNotContain(Secret);
    }
}
