using System.Security.Cryptography;
using BizConnect.IAM.Application.Abstractions;

namespace BizConnect.IAM.Infrastructure.Security;

public sealed class DummyPasswordVerifier(IPasswordHasher passwords) : IDummyPasswordVerifier
{
    private readonly string _hash = passwords.HashPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
    public void Verify(string password) => passwords.Verify(_hash, password);
}
