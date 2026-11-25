namespace Backend.Services.Email;

public record EmailMessage(string To, string Subject, string Html, string Text);
