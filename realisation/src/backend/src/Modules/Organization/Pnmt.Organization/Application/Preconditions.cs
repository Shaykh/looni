using Pnmt.Infrastructure.Common.Http;
using Pnmt.Organization.Domain;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application;

internal static class Preconditions
{
    /// <summary><c>If-Match</c> absent : 428 ; différent de la version courante : 412 (Guide A6).</summary>
    public static Result IfMatch(string? ifMatch, uint version)
    {
        var expected = ETag.ParseRequired(ifMatch);
        if (expected.IsFailure)
        {
            return expected.Error;
        }

        return expected.Value == version ? Result.Success() : OrganizationErrors.Stale;
    }
}
