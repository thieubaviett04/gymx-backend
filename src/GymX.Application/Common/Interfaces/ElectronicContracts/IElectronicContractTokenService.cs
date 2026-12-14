namespace GymX.Application.Common.Interfaces.ElectronicContracts;

public sealed record GeneratedSigningToken(
    string RawToken,
    string TokenHash,
    DateTime ExpiresAtUtc,
    string SigningUrl);

public interface IElectronicContractTokenService
{
    GeneratedSigningToken GenerateToken(DateTime nowUtc);
    string HashToken(string rawToken);
    string BuildSigningUrl(string rawToken);
    string BuildVerifyUrl(string contractNumber);
}
