using Backend.Models;
using Microsoft.AspNetCore.Identity;

namespace Backend.Services.Auth;

// Users imported from Supabase still have bcrypt hashes until they next log in
public class SupabaseCompatiblePasswordHasher : PasswordHasher<AppUser>
{
    public override PasswordVerificationResult VerifyHashedPassword(
        AppUser user,
        string hashedPassword,
        string providedPassword
    )
    {
        if (!hashedPassword.StartsWith("$2"))
            return base.VerifyHashedPassword(user, hashedPassword, providedPassword);

        try
        {
            return BCrypt.Net.BCrypt.Verify(providedPassword, hashedPassword)
                ? PasswordVerificationResult.SuccessRehashNeeded
                : PasswordVerificationResult.Failed;
        }
        catch (Exception ex) when (ex is BCrypt.Net.SaltParseException or ArgumentException)
        {
            return PasswordVerificationResult.Failed;
        }
    }
}
