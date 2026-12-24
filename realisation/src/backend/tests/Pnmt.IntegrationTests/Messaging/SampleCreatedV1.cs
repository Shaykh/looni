using Pnmt.SharedKernel.Messaging;

namespace Pnmt.IntegrationTests.Messaging;

/// <summary>Événement réservé aux tests : absent du catalogue car jamais publié par l'application.</summary>
[IntegrationEvent("test.sample-created.v1", DataClassification.Internal)]
public sealed record SampleCreatedV1(Guid Id);
