using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Web;
using Backend.DTOs;
using Backend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Backend.Tests.Integration;

public class AuthFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private async Task<ProblemDetails> ProblemAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync("/auth/login", new { email, password });

    [Fact]
    public async Task Register_ConfirmThenLogin_TokenAuthorisesApi()
    {
        var email = NewEmail();

        var tokens = await factory.RegisterConfirmAndLoginAsync(_client, email);

        var me = await _client.SendAsync(
            ApiFactory.Authorised(HttpMethod.Get, "/profile/me", tokens.AccessToken)
        );
        me.StatusCode.ShouldBe(HttpStatusCode.OK);
        tokens.RefreshToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task ConfirmEmail_RedirectsToFrontendLogin()
    {
        var email = NewEmail();
        await _client.PostAsJsonAsync("/auth/register", new { email, password = "password1" });
        var link = await factory.Emails.WaitForLinkAsync(email, "Confirm");

        link.GetLeftPart(UriPartial.Authority).ShouldBe(ApiFactory.ApiUrl);
        var response = await _client.GetAsync(link.PathAndQuery);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldStartWith(
            $"{ApiFactory.FrontendUrl}/login#success_message="
        );
    }

    [Fact]
    public async Task ConfirmEmail_InvalidToken_RedirectsWithError()
    {
        var response = await _client.GetAsync(
            $"/auth/confirm-email?userId={Guid.NewGuid()}&token=nonsense"
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldContain("expired");
    }

    [Fact]
    public async Task Login_BeforeConfirming_ReturnsEmailNotConfirmed()
    {
        var email = NewEmail();
        await _client.PostAsJsonAsync("/auth/register", new { email, password = "password1" });

        var response = await LoginAsync(email, "password1");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ProblemAsync(response)).Extensions["errorCode"]!.ToString()
            .ShouldBe("email_not_confirmed");
    }

    [Fact]
    public async Task Login_WrongPasswordOnUnconfirmedAccount_DoesNotRevealAccount()
    {
        var email = NewEmail();
        await _client.PostAsJsonAsync("/auth/register", new { email, password = "password1" });

        var response = await LoginAsync(email, "wrong-password");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ProblemAsync(response)).Title.ShouldBe("Invalid email or password.");
    }

    [Fact]
    public async Task Login_UnknownEmail_ReturnsInvalidCredentials()
    {
        var response = await LoginAsync(NewEmail(), "password1");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ProblemAsync(response)).Extensions["errorCode"]!.ToString()
            .ShouldBe("invalid_credentials");
    }

    [Fact]
    public async Task Login_ManyFailures_DoNotLockOutTheOwner()
    {
        var email = NewEmail();
        await factory.RegisterConfirmAndLoginAsync(_client, email);

        for (var i = 0; i < 10; i++)
            await LoginAsync(email, "wrong-password");

        (await LoginAsync(email, "password1")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_WeakPassword_ReturnsWeakPassword()
    {
        var response = await _client.PostAsJsonAsync(
            "/auth/register",
            new { email = NewEmail(), password = "abc" }
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemAsync(response)).Extensions["errorCode"]!.ToString()
            .ShouldBe("weak_password");
    }

    [Fact]
    public async Task Register_EmailWithApostrophe_IsAllowed()
    {
        var email = $"o'neil-{Guid.NewGuid():N}@example.com";

        var response = await _client.PostAsJsonAsync(
            "/auth/register",
            new { email, password = "password1" }
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Register_ConfirmedEmailAgain_LooksIdenticalAndSendsNothing()
    {
        var email = NewEmail();
        await factory.RegisterConfirmAndLoginAsync(_client, email);
        var sentBefore = factory.Emails.Sent.Count(m => m.To == email);

        var response = await _client.PostAsJsonAsync(
            "/auth/register",
            new { email, password = "another-password" }
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await Task.Delay(100);
        factory.Emails.Sent.Count(m => m.To == email).ShouldBe(sentBefore);
        (await LoginAsync(email, "password1")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_UnconfirmedEmailAgain_NeitherPasswordIsTrusted()
    {
        var email = NewEmail();
        await _client.PostAsJsonAsync("/auth/register", new { email, password = "first-pw" });
        var firstLink = await factory.Emails.WaitForLinkAsync(email, "Confirm");

        await _client.PostAsJsonAsync("/auth/register", new { email, password = "second-pw" });
        var setupLink = await factory.Emails.WaitForLinkAsync(email, "Finish");

        (await _client.GetAsync(firstLink.PathAndQuery)).Headers.Location!.ToString()
            .ShouldContain("expired");
        (await LoginAsync(email, "first-pw")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await LoginAsync(email, "second-pw")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        setupLink.GetLeftPart(UriPartial.Path).ShouldBe($"{ApiFactory.FrontendUrl}/reset-password");
        var reset = await _client.PostAsJsonAsync(
            "/auth/reset-password",
            new
            {
                tokenHash = HttpUtility.ParseQueryString(setupLink.Query)["token_hash"],
                password = "owner-pw",
            }
        );
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await LoginAsync(email, "owner-pw")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_SetsRefreshTokenAsHttpOnlyCookieOnly()
    {
        var email = NewEmail();
        await factory.RegisterConfirmAndLoginAsync(_client, email);

        var login = await LoginAsync(email, "password1");

        var cookie = ApiFactory.RefreshCookie(login);
        cookie.HttpOnly.ShouldBeTrue();
        cookie.Secure.ShouldBeTrue();
        cookie.SameSite.ShouldBe(Microsoft.Net.Http.Headers.SameSiteMode.Strict);
        cookie.Path.ToString().ShouldBe("/auth");
        cookie.Expires.ShouldNotBeNull();
        var body = (await login.Content.ReadFromJsonAsync<AuthResponse>())!;
        body.TokenType.ShouldBe("bearer");
        body.ExpiresIn.ShouldBe(3600);
        (await login.Content.ReadAsStringAsync()).ShouldNotContain("refresh", Case.Insensitive);
    }

    [Fact]
    public async Task Refresh_WithoutCookie_IsUnauthorized()
    {
        var response = await _client.PostAsync("/auth/refresh", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_ClearsRefreshCookie()
    {
        var tokens = await factory.RegisterConfirmAndLoginAsync(_client, NewEmail());

        var logout = await _client.SendAsync(
            ApiFactory.Authorised(HttpMethod.Post, "/auth/logout", tokens.AccessToken)
        );

        var cookie = ApiFactory.RefreshCookie(logout);
        cookie.Value.ToString().ShouldBeEmpty();
        cookie.Path.ToString().ShouldBe("/auth");
        cookie.Expires.ShouldNotBeNull();
        cookie.Expires!.Value.ShouldBeLessThan(DateTimeOffset.UtcNow);
        (await _client.SendAsync(ApiFactory.Refresh(tokens.RefreshToken))).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
    }

    [Fact]
    public async Task Refresh_ConcurrentRequestsWithSameToken_AllSucceed()
    {
        var tokens = await factory.RegisterConfirmAndLoginAsync(_client, NewEmail());

        var responses = await Task.WhenAll(
            Enumerable
                .Range(0, 3)
                .Select(_ =>
                    _client.SendAsync(ApiFactory.Refresh(tokens.RefreshToken))
                )
        );

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.OK);
        foreach (var response in responses)
        {
            var refreshed = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
            (
                await _client.SendAsync(
                    ApiFactory.Authorised(HttpMethod.Get, "/profile/me", refreshed.AccessToken)
                )
            ).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Refresh_AfterLogout_ReplayIsRejected()
    {
        var tokens = await factory.RegisterConfirmAndLoginAsync(_client, NewEmail());

        var first = await _client.SendAsync(ApiFactory.Refresh(tokens.RefreshToken));
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rotated = await ApiFactory.ReadSessionAsync(first);
        rotated.RefreshToken.ShouldNotBe(tokens.RefreshToken);

        await _client.SendAsync(
            ApiFactory.Authorised(HttpMethod.Post, "/auth/logout", rotated.AccessToken)
        );
        var replay = await _client.SendAsync(ApiFactory.Refresh(tokens.RefreshToken));
        replay.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var afterReplay = await _client.SendAsync(ApiFactory.Refresh(rotated.RefreshToken));
        afterReplay.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (
            await _client.SendAsync(
                ApiFactory.Authorised(HttpMethod.Get, "/profile/me", rotated.AccessToken)
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_RevokesOnlyThatSession()
    {
        var email = NewEmail();
        var laptop = await factory.RegisterConfirmAndLoginAsync(_client, email);
        var phone = await ApiFactory.ReadSessionAsync(await LoginAsync(email, "password1"));

        var logout = await _client.SendAsync(
            ApiFactory.Authorised(HttpMethod.Post, "/auth/logout", laptop.AccessToken)
        );
        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (
            await _client.SendAsync(
                ApiFactory.Authorised(HttpMethod.Get, "/profile/me", laptop.AccessToken)
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (
            await _client.SendAsync(
                ApiFactory.Authorised(HttpMethod.Get, "/profile/me", phone.AccessToken)
            )
        ).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task LogoutAll_RevokesEverySession()
    {
        var email = NewEmail();
        var laptop = await factory.RegisterConfirmAndLoginAsync(_client, email);
        var phone = await ApiFactory.ReadSessionAsync(await LoginAsync(email, "password1"));

        await _client.SendAsync(
            ApiFactory.Authorised(HttpMethod.Post, "/auth/logout-all", laptop.AccessToken)
        );

        (
            await _client.SendAsync(
                ApiFactory.Authorised(HttpMethod.Get, "/profile/me", phone.AccessToken)
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ForgotThenResetPassword_ChangesPasswordAndEndsSessions()
    {
        var email = NewEmail();
        var session = await factory.RegisterConfirmAndLoginAsync(_client, email);

        (await _client.PostAsJsonAsync("/auth/forgot-password", new { email }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        var link = await factory.Emails.WaitForLinkAsync(email, "Reset");

        link.GetLeftPart(UriPartial.Path).ShouldBe($"{ApiFactory.FrontendUrl}/reset-password");
        var query = HttpUtility.ParseQueryString(link.Query);
        query["type"].ShouldBe("recovery");

        var reset = await _client.PostAsJsonAsync(
            "/auth/reset-password",
            new { tokenHash = query["token_hash"], password = "brand-new-pw" }
        );
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await LoginAsync(email, "password1")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await LoginAsync(email, "brand-new-pw")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (
            await _client.SendAsync(
                ApiFactory.Authorised(HttpMethod.Get, "/profile/me", session.AccessToken)
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var reuse = await _client.PostAsJsonAsync(
            "/auth/reset-password",
            new { tokenHash = query["token_hash"], password = "third-password" }
        );
        reuse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("not base64 at all!!")]
    [InlineData("pkce_8a7f3e2b1c0d9e8f7a6b5c4d3e2f1a0b9c8d7e6f5a4b3c2d1e0f9a8b")]
    [InlineData("bm9jb2xvbg")]
    public async Task ResetPassword_BadOrLegacyToken_ReturnsLinkExpired(string tokenHash)
    {
        var response = await _client.PostAsJsonAsync(
            "/auth/reset-password",
            new { tokenHash, password = "whatever-pw" }
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ProblemAsync(response)).Extensions["errorCode"]!.ToString().ShouldBe("otp_expired");
    }

    [Fact]
    public async Task ForgotPassword_UnknownEmail_LooksIdentical()
    {
        var response = await _client.PostAsJsonAsync(
            "/auth/forgot-password",
            new { email = NewEmail() }
        );

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UpdatePassword_WrongCurrentPassword_IsBadRequestNotUnauthorised()
    {
        var tokens = await factory.RegisterConfirmAndLoginAsync(_client, NewEmail());
        var request = ApiFactory.Authorised(
            HttpMethod.Post,
            "/auth/update-password",
            tokens.AccessToken
        );
        request.Content = JsonContent.Create(
            new { oldPassword = "not-it", newPassword = "new-password" }
        );

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdatePassword_CorrectCurrentPassword_ChangesIt()
    {
        var email = NewEmail();
        var tokens = await factory.RegisterConfirmAndLoginAsync(_client, email);
        var request = ApiFactory.Authorised(
            HttpMethod.Post,
            "/auth/update-password",
            tokens.AccessToken
        );
        request.Content = JsonContent.Create(
            new { oldPassword = "password1", newPassword = "new-password" }
        );

        (await _client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await LoginAsync(email, "new-password")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UpdatePassword_SignsOutOtherSessionsButKeepsThisOne()
    {
        var email = NewEmail();
        var current = await factory.RegisterConfirmAndLoginAsync(_client, email);
        var otherLogin = await LoginAsync(email, "password1");
        var other = await ApiFactory.ReadSessionAsync(otherLogin);
        var request = ApiFactory.Authorised(
            HttpMethod.Post,
            "/auth/update-password",
            current.AccessToken
        );
        request.Content = JsonContent.Create(
            new { oldPassword = "password1", newPassword = "new-password" }
        );

        (await _client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var otherRefresh = await _client.SendAsync(ApiFactory.Refresh(other.RefreshToken));
        var currentRefresh = await _client.SendAsync(ApiFactory.Refresh(current.RefreshToken));
        otherRefresh.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        currentRefresh.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ImportedSupabaseUser_LogsInWithOldPassword_AndHashIsUpgraded()
    {
        var email = NewEmail();
        var userId = Guid.NewGuid();
        var supabaseHash = BCrypt.Net.BCrypt.HashPassword("old-supabase-pw", 10).Replace("$2b$", "$2a$");
        await factory.WithDbAsync(async db =>
        {
            db.Users.Add(
                new AppUser
                {
                    Id = userId,
                    UserName = email,
                    NormalizedUserName = email.ToUpperInvariant(),
                    Email = email,
                    NormalizedEmail = email.ToUpperInvariant(),
                    EmailConfirmed = true,
                    PasswordHash = supabaseHash,
                    SecurityStamp = Guid.NewGuid().ToString("N"),
                    LockoutEnabled = true,
                }
            );
            db.Profiles.Add(new Profile { Id = userId });
            return await db.SaveChangesAsync();
        });

        var response = await LoginAsync(email, "old-supabase-pw");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var hash = await factory.WithDbAsync(db =>
            db.Users.Where(u => u.Id == userId).Select(u => u.PasswordHash).SingleAsync()
        );
        hash.ShouldNotStartWith("$2");
        (await LoginAsync(email, "old-supabase-pw")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ProtectedEndpoint_TokenSignedWithOtherKey_IsRejected()
    {
        var forged = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().CreateToken(
            new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
            {
                Issuer = "mod-together",
                Audience = "authenticated",
                Expires = DateTime.UtcNow.AddMinutes(5),
                Claims = new Dictionary<string, object>
                {
                    ["sub"] = Guid.NewGuid().ToString(),
                    ["session_id"] = Guid.NewGuid().ToString(),
                },
                SigningCredentials = new(
                    new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes("some-other-key-that-is-long-enough-0123456789")
                    ),
                    "HS256"
                ),
            }
        );

        var response = await _client.SendAsync(
            ApiFactory.Authorised(HttpMethod.Get, "/profile/me", forged)
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
