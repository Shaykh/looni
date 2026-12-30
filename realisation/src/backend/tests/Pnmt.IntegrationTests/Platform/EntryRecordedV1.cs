using Pnmt.SharedKernel.Messaging;

namespace Pnmt.IntegrationTests.Platform;

/// <summary>Événement réservé aux tests : absent du catalogue car jamais publié par l'application.</summary>
[IntegrationEvent("test.entry-recorded.v1", DataClassification.Internal)]
public sealed record EntryRecordedV1(Guid Id);
