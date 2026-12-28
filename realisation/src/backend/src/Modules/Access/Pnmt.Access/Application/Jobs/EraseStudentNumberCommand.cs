using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Jobs;

/// <summary>Efface le numéro d'étudiant d'une demande décidée ; la demande reste (RG-039).</summary>
[Audited("access.erase-student-number")]
public sealed record EraseStudentNumberCommand(Guid RequestId);
