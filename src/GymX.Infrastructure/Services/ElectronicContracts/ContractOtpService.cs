using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Errors;
using Microsoft.Extensions.Caching.Distributed;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed class ContractOtpService(
    IDistributedCache distributedCache,
    IElectronicContractEmailComposer emailComposer) : IContractOtpService
{
    private sealed record StoredContractOtp(
        string CodeHash,
        DateTime ExpiresAtUtc,
        DateTime LastSentAtUtc,
        int FailedAttempts);

    public async Task<Result<ContractOtpDispatchResult>> IssueOtpAsync(
        Guid contractId,
        string contractNumber,
        string memberFullName,
        string memberEmail,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(memberEmail))
        {
            return Result.Failure<ContractOtpDispatchResult>(ElectronicContractErrors.MemberEmailRequired);
        }

        var nowUtc = DateTime.UtcNow;
        var cacheKey = BuildCacheKey(contractId);
        var existingRecord = await ReadRecordAsync(cacheKey, cancellationToken);

        if (existingRecord is not null)
        {
            var elapsedSeconds = (nowUtc - existingRecord.LastSentAtUtc).TotalSeconds;
            if (elapsedSeconds < ElectronicContractDefaults.OtpResendCooldownSeconds)
            {
                return Result.Failure<ContractOtpDispatchResult>(ElectronicContractErrors.OtpCooldownActive);
            }
        }

        var otpValue = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        var expiresAtUtc = nowUtc.AddMinutes(ElectronicContractDefaults.OtpExpirationMinutes);
        var otpRecord = new StoredContractOtp(
            CodeHash: HashOtp(contractId, otpValue),
            ExpiresAtUtc: expiresAtUtc,
            LastSentAtUtc: nowUtc,
            FailedAttempts: 0);

        var isSent = await emailComposer.SendOtpEmailAsync(
            memberEmail,
            memberFullName,
            contractNumber,
            otpValue,
            expiresAtUtc,
            cancellationToken);

        if (!isSent)
        {
            return Result.Failure<ContractOtpDispatchResult>(ElectronicContractErrors.EmailDeliveryFailed);
        }

        await WriteRecordAsync(cacheKey, otpRecord, expiresAtUtc, cancellationToken);

        return Result.Success(new ContractOtpDispatchResult(
            MaskedEmail: MaskEmail(memberEmail),
            ExpiresAtUtc: expiresAtUtc,
            CooldownSeconds: ElectronicContractDefaults.OtpResendCooldownSeconds));
    }

    public async Task<Result<DateTime>> VerifyOtpAsync(
        Guid contractId,
        string otpCode,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = BuildCacheKey(contractId);
        var existingRecord = await ReadRecordAsync(cacheKey, cancellationToken);
        var nowUtc = DateTime.UtcNow;

        if (existingRecord is null || nowUtc > existingRecord.ExpiresAtUtc)
        {
            await distributedCache.RemoveAsync(cacheKey, cancellationToken);
            return Result.Failure<DateTime>(ElectronicContractErrors.OtpNotFoundOrExpired);
        }

        var submittedHash = HashOtp(contractId, otpCode.Trim());
        var isMatch = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(submittedHash),
            Encoding.UTF8.GetBytes(existingRecord.CodeHash));

        if (!isMatch)
        {
            var updatedAttempts = existingRecord.FailedAttempts + 1;
            if (updatedAttempts >= ElectronicContractDefaults.OtpMaxFailedAttempts)
            {
                await distributedCache.RemoveAsync(cacheKey, cancellationToken);
                return Result.Failure<DateTime>(ElectronicContractErrors.OtpMaxAttemptsExceeded);
            }

            var updatedRecord = existingRecord with { FailedAttempts = updatedAttempts };
            await WriteRecordAsync(cacheKey, updatedRecord, existingRecord.ExpiresAtUtc, cancellationToken);
            return Result.Failure<DateTime>(ElectronicContractErrors.OtpInvalid);
        }

        await distributedCache.RemoveAsync(cacheKey, cancellationToken);
        return Result.Success(nowUtc);
    }

    private async Task<StoredContractOtp?> ReadRecordAsync(string cacheKey, CancellationToken cancellationToken)
    {
        var serialized = await distributedCache.GetStringAsync(cacheKey, cancellationToken);
        if (string.IsNullOrWhiteSpace(serialized))
        {
            return null;
        }

        return JsonSerializer.Deserialize<StoredContractOtp>(serialized);
    }

    private Task WriteRecordAsync(
        string cacheKey,
        StoredContractOtp record,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken)
    {
        var ttl = expiresAtUtc - DateTime.UtcNow;
        if (ttl < TimeSpan.FromSeconds(5))
        {
            ttl = TimeSpan.FromSeconds(5);
        }

        var entryOptions = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = ttl
        };

        return distributedCache.SetStringAsync(
            cacheKey,
            JsonSerializer.Serialize(record),
            entryOptions,
            cancellationToken);
    }

    private static string BuildCacheKey(Guid contractId) => $"econtract:otp:{contractId:N}";

    private static string HashOtp(Guid contractId, string otpCode)
    {
        var payload = $"{contractId:N}:{otpCode}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    private static string MaskEmail(string email)
    {
        var parts = email.Trim().Split('@');
        if (parts.Length != 2)
        {
            return "***";
        }

        var localPart = parts[0];
        var visiblePrefix = localPart.Length <= 2 ? localPart[..1] : localPart[..2];
        return $"{visiblePrefix}***@{parts[1]}";
    }
}
