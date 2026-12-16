using System.Net;
using System.Net.Http.Json;
using Shouldly;

namespace Backend.Tests.Integration;

public class ThrottledApiFactory : ApiFactory
{
    protected override int EmailCooldownSeconds => 60;
}

public class EmailThrottleTests(ThrottledApiFactory factory) : IClassFixture<ThrottledApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task ForgotPassword_Repeated_SendsOneEmailButLooksIdentical()
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        await factory.RegisterConfirmAndLoginAsync(_client, email);

        for (var i = 0; i < 5; i++)
            (await _client.PostAsJsonAsync("/auth/forgot-password", new { email }))
                .StatusCode.ShouldBe(HttpStatusCode.OK);

        await factory.Emails.WaitForLinkAsync(email, "Reset");
        await Task.Delay(200);
        factory.Emails.Sent.Count(m => m.To == email && m.Subject.Contains("Reset")).ShouldBe(1);
    }

    [Fact]
    public async Task Register_UnconfirmedRepeated_SendsNoExtraEmailWithinCooldown()
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";

        for (var i = 0; i < 5; i++)
            (await _client.PostAsJsonAsync("/auth/register", new { email, password = "password1" }))
                .StatusCode.ShouldBe(HttpStatusCode.Accepted);

        await factory.Emails.WaitForLinkAsync(email, "Confirm");
        await Task.Delay(200);
        factory.Emails.Sent.Count(m => m.To == email).ShouldBe(1);
    }
}
