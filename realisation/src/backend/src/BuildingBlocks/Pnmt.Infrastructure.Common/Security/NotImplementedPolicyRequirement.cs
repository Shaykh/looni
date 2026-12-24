using Microsoft.AspNetCore.Authorization;

namespace Pnmt.Infrastructure.Common.Security;

/// <summary>Exigence sans gestionnaire : la politique refuse tant qu'une itération ne l'a pas définie.</summary>
public sealed class NotImplementedPolicyRequirement : IAuthorizationRequirement;
