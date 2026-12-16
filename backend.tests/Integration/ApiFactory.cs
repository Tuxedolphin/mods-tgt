using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Backend.Controllers;
using Backend.Data;
using Backend.DTOs;
using Backend.Services.Email;
using Backend.Services.Maintenance;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Backend.Tests.Integration;

public class ApiFactory : WebApplicationFactory<Program>
{
    public const string ApiUrl = "http://api.test";
    public const string FrontendUrl = "http://frontend.test";

    public string DataDirectory { get; } =
        Path.Combine(Path.GetTempPath(), $"mod-together-tests-{Guid.NewGuid():N}");

    public CapturingEmailService Emails { get; } = new();

    protected virtual int EmailCooldownSeconds => 0;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("App:DataDirectory", DataDirectory);
        builder.UseSetting("App:PublicApiUrl", ApiUrl);
        builder.UseSetting("App:FrontendUrl", FrontendUrl);
        builder.UseSetting("App:AuthRequestsPerMinute", "10000");
        builder.UseSetting("App:AuthEmailCooldownSeconds", EmailCooldownSeconds.ToString());
        builder.UseSetting("Smtp:Host", "smtp.invalid");
        builder.UseSetting("Smtp:FromAddress", "noreply@example.com");
        builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-0123456789abcdef");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailService>();
            services.AddSingleton<IEmailService>(Emails);

            var maintenance = services.Single(d =>
                d.ServiceType == typeof(IHostedService)
                && d.ImplementationType == typeof(DatabaseMaintenanceService)
            );
            services.Remove(maintenance);
        });
    }

    public HttpClient CreateApiClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public async Task<TestSession> RegisterConfirmAndLoginAsync(
        HttpClient client,
        string email,
        string password = "password1"
    )
    {
        (await client.PostAsJsonAsync("/auth/register", new { email, password }))
            .StatusCode.ShouldBe(System.Net.HttpStatusCode.Accepted);

        var confirm = await Emails.WaitForLinkAsync(email, "Confirm");
        (await client.GetAsync(confirm.PathAndQuery)).StatusCode.ShouldBe(
            System.Net.HttpStatusCode.Redirect
        );

        var login = await client.PostAsJsonAsync("/auth/login", new { email, password });
        login.EnsureSuccessStatusCode();
        return await ReadSessionAsync(login);
    }

    public static async Task<TestSession> ReadSessionAsync(HttpResponseMessage response)
    {
        var body = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        return new TestSession(body.AccessToken, RefreshCookie(response).Value.ToString());
    }

    public static SetCookieHeaderValue RefreshCookie(HttpResponseMessage response) =>
        SetCookieHeaderValue
            .ParseList(response.Headers.GetValues("Set-Cookie").ToList())
            .Single(c => c.Name == AuthController.RefreshCookieName);

    public static HttpRequestMessage Refresh(string refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/auth/refresh");
        request.Headers.Add("Cookie", $"{AuthController.RefreshCookieName}={refreshToken}");
        return request;
    }

    public static HttpRequestMessage Authorised(HttpMethod method, string url, string token)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(DataDirectory))
            Directory.Delete(DataDirectory, recursive: true);
    }
}

public class CapturingEmailService : IEmailService
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public IEnumerable<EmailMessage> Sent => _sent;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public async Task<Uri> WaitForLinkAsync(string to, string subjectContains, int index = 0)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var match = _sent
                .Where(m => m.To == to && m.Subject.Contains(subjectContains))
                .ElementAtOrDefault(index);

            if (match is not null)
            {
                var start = match.Text.IndexOf("http", StringComparison.Ordinal);
                var end = match.Text.IndexOfAny(['\n', ' '], start);
                return new Uri(match.Text[start..(end < 0 ? match.Text.Length : end)]);
            }

            await Task.Delay(20);
        }

        throw new TimeoutException($"No '{subjectContains}' email #{index} sent to {to}");
    }
}

public record TestSession(string AccessToken, string RefreshToken);
