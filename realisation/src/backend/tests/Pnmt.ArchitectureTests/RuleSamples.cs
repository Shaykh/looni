// Les violations volontaires sont regroupées dans un seul fichier.
#pragma warning disable MA0048
using ArchUnitNET.Loader;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel.Messaging;
using Wolverine;
using Architecture = ArchUnitNET.Domain.Architecture;

namespace Pnmt.ArchitectureTests
{
    /// <summary>Violations volontaires, propres à ce projet, prouvant que les règles échouent réellement.</summary>
    internal static class RuleSamples
    {
        public static Architecture Architecture { get; } =
            new ArchLoader().LoadAssemblies(typeof(RuleSamples).Assembly).Build();
    }
}

namespace Pnmt.ArchitectureTests.Samples.Infrastructure
{
    internal sealed class SampleStore;
}

namespace Pnmt.ArchitectureTests.Samples.Endpoints
{
    internal sealed class SampleEndpoints;

    internal sealed class BadlyNamedRoutes;
}

namespace Pnmt.ArchitectureTests.Samples.Domain
{
    internal sealed class DomainUsingInfrastructure
    {
        public Infrastructure.SampleStore? Value { get; set; }
    }

    internal sealed class DomainUsingAspNetCore
    {
        public IApplicationBuilder? Value { get; set; }
    }

    internal sealed class DomainUsingEntityFrameworkCore
    {
        public DbContext? Value { get; set; }
    }

    internal sealed class DomainUsingWolverine
    {
        public IMessageBus? Value { get; set; }
    }

    internal sealed class DomainUsingInfrastructureCommon
    {
        public ICurrentUser? Value { get; set; }
    }

    /// <summary>Témoin conforme : BCL, SharedKernel et Domain du même « module ».</summary>
    internal sealed class DomainUsingAllowedTypes
    {
        public IReadOnlyList<string> Names { get; set; } = [];

        public DataClassification Classification { get; set; }

        public DomainUsingAllowedTypes? Parent { get; set; }
    }
}

namespace Pnmt.ArchitectureTests.Samples.Application
{
    internal sealed class ApplicationUsingInfrastructure
    {
        public Infrastructure.SampleStore? Value { get; set; }
    }

    internal sealed class ApplicationUsingEndpoints
    {
        public Endpoints.SampleEndpoints? Value { get; set; }
    }

    internal sealed class ApplicationUsingInfrastructureCommon
    {
        public ICurrentUser? Value { get; set; }
    }
}

namespace Pnmt.ArchitectureTests.Samples.Events
{
    [IntegrationEvent("sample.unversioned.v1", DataClassification.Internal)]
    internal sealed class UnversionedEvent;

    [IntegrationEvent("sample.misplaced.v1", DataClassification.Internal)]
    internal sealed class MisplacedEventV1;
}
