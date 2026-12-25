using Pnmt.Access.Infrastructure;
using Shouldly;

namespace Pnmt.Access.UnitTests;

public sealed class SubjectCacheLifetimeTests
{
    [Fact]
    public void Lifetimes_are_those_of_D4_and_never_exceed_sixty_seconds()
    {
        SubjectCache.LocalLifetime.ShouldBe(TimeSpan.FromSeconds(10));
        SubjectCache.SharedLifetime.ShouldBe(TimeSpan.FromSeconds(50));
        (SubjectCache.LocalLifetime + SubjectCache.SharedLifetime).ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(60));
    }
}
