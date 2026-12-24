using Pnmt.Workers;
using Shouldly;

namespace Pnmt.ArchitectureTests;

/// <summary>Placé ici car seul projet de tests référençant <c>Pnmt.Workers</c>.</summary>
public sealed class WorkerProfilesTests
{
    [Fact]
    public void Single_profile_is_accepted() => WorkerProfiles.Parse("ocr").ShouldBe(["ocr"]);

    [Fact]
    public void List_is_trimmed_and_deduplicated() =>
        WorkerProfiles.Parse(" ingestion, ocr ,ocr,").ShouldBe(["ingestion", "ocr"]);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" , ")]
    public void Empty_value_is_refused(string? value) =>
        Should.Throw<InvalidOperationException>(() => WorkerProfiles.Parse(value))
            .Message.ShouldContain("WORKER_PROFILE is not set");

    [Fact]
    public void Unknown_profile_is_refused() =>
        Should.Throw<InvalidOperationException>(() => WorkerProfiles.Parse("ocr,OCR"))
            .Message.ShouldContain("unknown profile(s): OCR");
}
