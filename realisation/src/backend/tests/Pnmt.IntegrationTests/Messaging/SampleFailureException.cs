namespace Pnmt.IntegrationTests.Messaging;

public sealed class SampleFailureException() : Exception("Failure raised after publication, on purpose.");
