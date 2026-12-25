using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Frames;

namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>Ferme le bloc ouvert par <see cref="DiscardOnFailureFrame"/>, après l'envoi de l'Outbox.</summary>
internal sealed class EndOfSuccessBlockFrame : SyncFrame
{
    public override void GenerateCode(GeneratedMethod method, ISourceWriter writer)
    {
        writer.FinishBlock();
        Next?.GenerateCode(method, writer);
    }
}
