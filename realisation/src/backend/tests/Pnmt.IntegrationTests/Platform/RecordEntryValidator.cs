using FluentValidation;

namespace Pnmt.IntegrationTests.Platform;

public sealed class RecordEntryValidator : AbstractValidator<RecordEntry>
{
    public RecordEntryValidator()
    {
        RuleFor(command => command.Code).NotEmpty();
        RuleFor(command => command.OwnerLabel).MaximumLength(20);
    }
}
