using Asistencia.Application.Security;
using Microsoft.AspNetCore.Identity;

namespace Asistencia.Infrastructure.Security;

internal sealed class IdentityPasswordService : IPasswordService
{
    private static readonly object User = new();
    private readonly PasswordHasher<object> hasher = new();

    public string Hash(string password) => hasher.HashPassword(User, password);

    public PasswordCheck Verify(string password, string hash)
    {
        try
        {
            return hasher.VerifyHashedPassword(User, hash, password) switch
            {
                PasswordVerificationResult.Success => PasswordCheck.Success,
                PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.NeedsRehash,
                _ => PasswordCheck.Failed
            };
        }
        catch (FormatException)
        {
            return PasswordCheck.Failed;
        }
    }
}
