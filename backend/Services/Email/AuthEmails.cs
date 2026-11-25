using System.Net;

namespace Backend.Services.Email;

public static class AuthEmails
{
    public static EmailMessage ConfirmEmail(string to, string link) =>
        Build(
            to,
            "Confirm your Mod Together account",
            "Thanks for signing up! Confirm your email address to start using Mod Together.",
            "Confirm email",
            link,
            "This link expires in 3 days. If you didn't sign up, you can ignore this email."
        );

    public static EmailMessage ResetPassword(string to, string link) =>
        Build(
            to,
            "Reset your Mod Together password",
            "We received a request to reset your password.",
            "Reset password",
            link,
            "This link expires in 2 hours. If you didn't ask for this, you can ignore this email."
        );

    public static EmailMessage FinishSignUp(string to, string link) =>
        Build(
            to,
            "Finish setting up your Mod Together account",
            "Someone tried to sign up with this email again before it was confirmed. To finish setting up your account, choose a password.",
            "Choose password",
            link,
            "This link expires in 2 hours. If you didn't sign up, you can ignore this email."
        );

    private static EmailMessage Build(
        string to,
        string subject,
        string intro,
        string action,
        string link,
        string footer
    )
    {
        var href = WebUtility.HtmlEncode(link);
        var html = $"""
            <div style="font-family:sans-serif;max-width:480px">
              <p>{intro}</p>
              <p><a href="{href}" style="display:inline-block;padding:10px 16px;background:#4f46e5;color:#fff;border-radius:6px;text-decoration:none">{action}</a></p>
              <p style="font-size:13px;color:#555">Or paste this link into your browser:<br>{href}</p>
              <p style="font-size:13px;color:#555">{footer}</p>
            </div>
            """;
        var text = $"{intro}\n\n{action}: {link}\n\n{footer}";

        return new EmailMessage(to, subject, html, text);
    }
}
