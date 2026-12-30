using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Identity;

/// <summary>Actions demandées au titulaire par courriel.</summary>
public enum IdentityAction
{
    VerifyEmail,
    UpdatePassword,
    ConfigureTotp,
}
