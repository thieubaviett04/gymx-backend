using System.Security.Cryptography;
using System.Text;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Domain.Constants.Contracts;
using GymX.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed class ElectronicContractTokenService(IOptions<DigitalSigningOptions> options)
    : IElectronicContractTokenService
{
    private readonly DigitalSigningOptions _options = options.Value;

    public GeneratedSigningToken GenerateToken(DateTime nowUtc)
    {
        var tokenBytes = RandomNumberGenerator.GetBytes(32);
        var rawToken = Convert.ToBase64String(tokenBytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');

        var tokenHash = HashToken(rawToken);
        var expiresAtUtc = nowUtc.AddHours(ElectronicContractDefaults.SigningTokenExpirationHours);
        var signingUrl = BuildSigningUrl(rawToken);

        return new GeneratedSigningToken(rawToken, tokenHash, expiresAtUtc, signingUrl);
    }

    public string HashToken(string rawToken)
    {
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    public string BuildSigningUrl(string rawToken)
    {
        var baseUrl = NormalizeFrontendBaseUrl(_options.FrontendBaseUrl);
        return $"{baseUrl}/vi/sign-contract/{Uri.EscapeDataString(rawToken.Trim())}";
    }

    public string BuildVerifyUrl(string contractNumber)
    {
        var baseUrl = NormalizeFrontendBaseUrl(_options.FrontendBaseUrl);
        return $"{baseUrl}/vi/verify-contract?code={Uri.EscapeDataString(contractNumber.Trim())}";
    }

    private static string NormalizeFrontendBaseUrl(string? rawBaseUrl)
    {
        var candidate = string.IsNullOrWhiteSpace(rawBaseUrl) ? "http://localhost:3000" : rawBaseUrl.Trim();
        return candidate.TrimEnd('/');
    }
}
