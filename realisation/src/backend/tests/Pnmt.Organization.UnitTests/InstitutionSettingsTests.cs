using Pnmt.Organization.Domain.Settings;
using Pnmt.SharedKernel;
using Shouldly;

namespace Pnmt.Organization.UnitTests;

public sealed class InstitutionSettingsTests
{
    private static readonly Guid Institution = Guid.CreateVersion7();
    private static readonly Guid Unit = Guid.CreateVersion7();
    private static readonly HashSet<Guid> Units = [Institution, Unit];

    [Fact]
    public void Default_settings_have_one_validator_and_an_authenticated_policy()
    {
        var settings = InstitutionSettings.CreateDefault(Institution, ["@UAO.ci", "uao.ci"], Samples.Now).Value;

        settings.Id.ShouldBe(Institution);
        settings.ValidationLevels.ShouldBe([new ValidationLevel(1, ValidationLevelKind.Validator)]);
        settings.DefaultAccessPolicy.ShouldBe(
            new DefaultAccessPolicy(AccessLevel.Authenticated, AccessLevel.Authenticated, RecordVisibility.Public));
        settings.EmailDomains.ShouldHaveSingleItem().Domain.ShouldBe("uao.ci");
    }

    [Fact]
    public void Opinion_then_validators_on_units_of_the_institution_are_accepted()
    {
        var result = Replace(Definition(
        [
            new ValidationLevel(3, ValidationLevelKind.Validator),
            new ValidationLevel(1, ValidationLevelKind.SupervisorOpinion),
            new ValidationLevel(2, ValidationLevelKind.Validator, Unit),
        ]), out var settings);

        result.IsSuccess.ShouldBeTrue();
        settings.ValidationLevels.Select(level => level.Order).ShouldBe([1, 2, 3]);
    }

    public static TheoryData<string> InvalidLevels() =>
        ["empty", "no-validator", "gap", "starts-at-2", "duplicate-order", "opinion-second", "two-opinions", "foreign-unit"];

    [Theory]
    [MemberData(nameof(InvalidLevels))]
    public void Invalid_validation_levels_are_refused(string scenario)
    {
        const ValidationLevelKind Opinion = ValidationLevelKind.SupervisorOpinion;
        const ValidationLevelKind Validator = ValidationLevelKind.Validator;
        ValidationLevel[] levels = scenario switch
        {
            "empty" => [],
            "no-validator" => [new(1, Opinion)],
            "gap" => [new(1, Validator), new(3, Validator)],
            "starts-at-2" => [new(2, Validator)],
            "duplicate-order" => [new(1, Validator), new(1, Validator)],
            "opinion-second" => [new(1, Validator), new(2, Opinion)],
            "two-opinions" => [new(1, Opinion), new(2, Opinion), new(3, Validator)],
            "foreign-unit" => [new(1, Validator, Guid.CreateVersion7())],
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };

        var result = Replace(Definition(levels), out var settings);

        result.Error.Code.ShouldBe("validation.failed");
        result.Error.Details!.Keys.ShouldBe(["validationLevels"]);
        settings.UpdatedAt.ShouldBe(Samples.Now);
    }

    public static TheoryData<AccessLevel, AccessLevel> Levels()
    {
        var levels = new TheoryData<AccessLevel, AccessLevel>();
        foreach (var view in Enum.GetValues<AccessLevel>())
        {
            foreach (var download in Enum.GetValues<AccessLevel>())
            {
                levels.Add(view, download);
            }
        }

        return levels;
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void Download_is_at_least_as_restrictive_as_view(AccessLevel view, AccessLevel download)
    {
        var result = Replace(Definition() with { DefaultAccessPolicy = new(view, download, RecordVisibility.Hidden) }, out _);

        result.IsSuccess.ShouldBe((int)download >= (int)view);
        if (result.IsFailure)
        {
            result.Error.Code.ShouldBe("rights.download-less-restrictive");
            result.Error.Category.ShouldBe(ErrorCategory.Validation);
        }
    }

    [Fact]
    public void Restriction_order_is_that_of_the_security_document() =>
        Enum.GetValues<AccessLevel>().ShouldBe(
            [AccessLevel.Public, AccessLevel.Authenticated, AccessLevel.Institution, AccessLevel.Guests, AccessLevel.None]);

    [Fact]
    public void Embargo_is_refused()
    {
        var result = Replace(Definition() with { HasEmbargo = true }, out _);

        result.Error.Details!.Keys.ShouldBe(["defaultAccessPolicy.embargo"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("uao")]
    [InlineData("user@uao.ci")]
    [InlineData("uao .ci")]
    [InlineData("-uao.ci")]
    public void Invalid_email_domain_is_refused(string domain)
    {
        var result = Replace(Definition() with { EmailDomains = [domain] }, out _);

        result.Error.Details!.Keys.ShouldBe(["emailDomains"]);
    }

    [Fact]
    public void Replacing_domains_keeps_the_unchanged_ones_and_refreshes_the_row()
    {
        var settings = InstitutionSettings.CreateDefault(Institution, ["uao.ci", "old.ci"], Samples.Now).Value;
        var kept = settings.EmailDomains.Single(domain => string.Equals(domain.Domain, "uao.ci", StringComparison.Ordinal));

        settings.Replace(Definition() with { EmailDomains = ["UAO.ci", "new.ci"] }, Units, Samples.Later).IsSuccess.ShouldBeTrue();

        settings.EmailDomains.Select(domain => domain.Domain).ShouldBe(["uao.ci", "new.ci"], ignoreOrder: true);
        settings.EmailDomains.ShouldContain(domain => ReferenceEquals(domain, kept));
        settings.UpdatedAt.ShouldBe(Samples.Later);
    }

    private static SettingsDefinition Definition(IReadOnlyList<ValidationLevel>? levels = null) => new(
        levels ?? [new ValidationLevel(1, ValidationLevelKind.Validator)],
        new DefaultAccessPolicy(AccessLevel.Authenticated, AccessLevel.Authenticated, RecordVisibility.Public),
        [],
        []);

    private static Result Replace(SettingsDefinition definition, out InstitutionSettings settings)
    {
        settings = InstitutionSettings.CreateDefault(Institution, [], Samples.Now).Value;
        return settings.Replace(definition, Units, Samples.Later);
    }
}
