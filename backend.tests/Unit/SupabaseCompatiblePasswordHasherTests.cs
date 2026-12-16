using Backend.Models;
using Backend.Services.Auth;
using Microsoft.AspNetCore.Identity;
using Shouldly;

namespace Backend.Tests.Unit;

public class SupabaseCompatiblePasswordHasherTests
{
    private readonly SupabaseCompatiblePasswordHasher _hasher = new();
    private readonly AppUser _user = new() { Id = Guid.NewGuid() };

    private static string SupabaseHash(string password) =>
        BCrypt.Net.BCrypt.HashPassword(password, 10).Replace("$2b$", "$2a$");

    [Fact]
    public void Verify_SupabaseBcryptHash_CorrectPassword_RequestsRehash()
    {
        var result = _hasher.VerifyHashedPassword(_user, SupabaseHash("hunter22"), "hunter22");

        result.ShouldBe(PasswordVerificationResult.SuccessRehashNeeded);
    }

    [Fact]
    public void Verify_SupabaseBcryptHash_WrongPassword_Fails()
    {
        var result = _hasher.VerifyHashedPassword(_user, SupabaseHash("hunter22"), "hunter23");

        result.ShouldBe(PasswordVerificationResult.Failed);
    }

    [Fact]
    public void Verify_MalformedBcryptHash_Fails()
    {
        var result = _hasher.VerifyHashedPassword(_user, "$2a$10$nonsense", "hunter22");

        result.ShouldBe(PasswordVerificationResult.Failed);
    }

    [Fact]
    public void Verify_IdentityHash_Succeeds()
    {
        var hash = _hasher.HashPassword(_user, "hunter22");

        hash.ShouldNotStartWith("$2");
        _hasher
            .VerifyHashedPassword(_user, hash, "hunter22")
            .ShouldBe(PasswordVerificationResult.Success);
    }
}
