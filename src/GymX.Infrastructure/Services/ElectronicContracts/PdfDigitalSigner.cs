using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Domain.Constants.Contracts;
using GymX.Infrastructure.Options;
using iText.Bouncycastle.Crypto;
using iText.Bouncycastle.X509;
using iText.Commons.Bouncycastle.Cert;
using iText.Kernel.Pdf;
using iText.Signatures;
using Microsoft.Extensions.Options;
using Org.BouncyCastle.Pkcs;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed class PdfDigitalSigner(IOptions<DigitalSigningOptions> options) : IPdfDigitalSigner
{
    private const string DefaultDevPassword = "GymXDevSigningKey#2026";
    private readonly DigitalSigningOptions _options = options.Value;
    private readonly object _certificateLock = new();
    private byte[]? _cachedPfxBytes;
    private string? _cachedPassword;
    private DigitalSignatureMetadata? _cachedMetadata;

    public DigitalSignatureMetadata GetActiveCertificateMetadata()
    {
        EnsureCertificateLoaded();
        return _cachedMetadata!;
    }

    public SignedPdfResult SignPdf(
        byte[] unsignedPdfBytes,
        string contractNumber,
        string reason,
        string location)
    {
        EnsureCertificateLoaded();

        using var pfxStream = new MemoryStream(_cachedPfxBytes!, writable: false);
        var store = new Pkcs12StoreBuilder().Build();
        store.Load(pfxStream, _cachedPassword!.ToCharArray());

        string? keyAlias = null;
        foreach (var alias in store.Aliases)
        {
            if (store.IsKeyEntry(alias))
            {
                keyAlias = alias;
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(keyAlias))
        {
            throw new InvalidOperationException("Chứng thư số PFX không chứa khóa bí mật hợp lệ để ký PDF.");
        }

        var privateKeyParameter = store.GetKey(keyAlias).Key;
        var certificateChainEntries = store.GetCertificateChain(keyAlias);
        var chain = certificateChainEntries
            .Select(entry => (IX509Certificate)new X509CertificateBC(entry.Certificate))
            .ToArray();

        using var inputStream = new MemoryStream(unsignedPdfBytes, writable: false);
        using var outputStream = new MemoryStream();
        using var pdfReader = new PdfReader(inputStream);

        var stampingProperties = new StampingProperties().UseAppendMode();
        var pdfSigner = new PdfSigner(pdfReader, outputStream, stampingProperties);

        var safeFieldSuffix = new string(contractNumber.Where(char.IsLetterOrDigit).ToArray());
        var fieldName = string.IsNullOrWhiteSpace(safeFieldSuffix)
            ? "GymXDigitalSignature"
            : $"GymXSig_{safeFieldSuffix}";

        var signerProperties = pdfSigner.GetSignerProperties();
        signerProperties.SetFieldName(fieldName);
        signerProperties.SetReason(reason);
        signerProperties.SetLocation(location);

        var externalSignature = new PrivateKeySignature(
            new PrivateKeyBC(privateKeyParameter),
            "SHA-256");
        var externalDigest = new BouncyCastleDigest();

        pdfSigner.SignDetached(
            externalDigest,
            externalSignature,
            chain,
            null,
            null,
            null,
            0,
            PdfSigner.CryptoStandard.CADES);

        var finalSignedPdfBytes = outputStream.ToArray();
        var finalHashSha256 = ComputeSha256Hex(finalSignedPdfBytes);

        return new SignedPdfResult(
            SignedPdfBytes: finalSignedPdfBytes,
            DocumentHashSha256: finalHashSha256,
            Metadata: _cachedMetadata!);
    }

    public PdfSignatureVerificationResult VerifyPdf(byte[] pdfBytes)
    {
        EnsureCertificateLoaded();
        var computedHash = ComputeSha256Hex(pdfBytes);

        try
        {
            using var inputStream = new MemoryStream(pdfBytes, writable: false);
            using var pdfReader = new PdfReader(inputStream);
            using var pdfDocument = new PdfDocument(pdfReader);

            var signatureUtil = new SignatureUtil(pdfDocument);
            var signatureNames = signatureUtil.GetSignatureNames();

            if (signatureNames.Count == 0)
            {
                return new PdfSignatureVerificationResult(
                    HasDigitalSignature: false,
                    IsCryptographicallyValid: false,
                    MatchesConfiguredCertificate: false,
                    ComputedHashSha256: computedHash,
                    SignerName: null,
                    CertificateSubject: null,
                    CertificateIssuer: null,
                    CertificateThumbprint: null,
                    CertificateSerialNumber: null,
                    SignedAtUtc: null,
                    FailureReason: "Tệp PDF không chứa chữ ký số X.509 nào.");
            }

            var latestSignatureName = signatureNames[^1];
            var coversWholeDocument = signatureUtil.SignatureCoversWholeDocument(latestSignatureName);
            var pkcs7 = signatureUtil.ReadSignatureData(latestSignatureName);
            var isIntegrityValid = coversWholeDocument && pkcs7.VerifySignatureIntegrityAndAuthenticity();

            var signingCert = pkcs7.GetSigningCertificate();
            string? subject = null;
            string? issuer = null;
            string? thumbprint = null;
            string? serialNumber = null;

            if (signingCert is not null)
            {
                var rawCertBytes = signingCert.GetEncoded();
                using var dotnetCert = X509CertificateLoader.LoadCertificate(rawCertBytes);
                subject = dotnetCert.Subject;
                issuer = dotnetCert.Issuer;
                thumbprint = dotnetCert.Thumbprint;
                serialNumber = dotnetCert.SerialNumber;
            }

            var matchesCertificate = !string.IsNullOrWhiteSpace(thumbprint) &&
                string.Equals(thumbprint, _cachedMetadata!.CertificateThumbprint, StringComparison.OrdinalIgnoreCase);

            var signDate = pkcs7.GetSignDate();
            DateTime? signedAtUtc = signDate == default ? null : signDate.ToUniversalTime();

            string? failureReason = null;
            if (!coversWholeDocument)
            {
                failureReason = "Chữ ký số không bao phủ toàn bộ nội dung tài liệu (tệp đã bị chèn thêm dữ liệu sau khi ký).";
            }
            else if (!isIntegrityValid)
            {
                failureReason = "Xác thực mật mã thất bại: nội dung tệp PDF đã bị chỉnh sửa sau khi ký số.";
            }
            else if (!matchesCertificate)
            {
                failureReason = "Chữ ký số không khớp với chứng thư số X.509 đang hoạt động của GymX.";
            }

            return new PdfSignatureVerificationResult(
                HasDigitalSignature: true,
                IsCryptographicallyValid: isIntegrityValid,
                MatchesConfiguredCertificate: matchesCertificate,
                ComputedHashSha256: computedHash,
                SignerName: pkcs7.GetSignName() ?? subject,
                CertificateSubject: subject,
                CertificateIssuer: issuer,
                CertificateThumbprint: thumbprint,
                CertificateSerialNumber: serialNumber,
                SignedAtUtc: signedAtUtc,
                FailureReason: failureReason);
        }
        catch (Exception exception)
        {
            return new PdfSignatureVerificationResult(
                HasDigitalSignature: false,
                IsCryptographicallyValid: false,
                MatchesConfiguredCertificate: false,
                ComputedHashSha256: computedHash,
                SignerName: null,
                CertificateSubject: null,
                CertificateIssuer: null,
                CertificateThumbprint: null,
                CertificateSerialNumber: null,
                SignedAtUtc: null,
                FailureReason: $"Không thể đọc cấu trúc chữ ký số PDF: {exception.Message}");
        }
    }

    public string ComputeSha256Hex(byte[] contentBytes)
    {
        return Convert.ToHexString(SHA256.HashData(contentBytes)).ToLowerInvariant();
    }

    private void EnsureCertificateLoaded()
    {
        if (_cachedPfxBytes is not null && _cachedMetadata is not null)
        {
            return;
        }

        lock (_certificateLock)
        {
            if (_cachedPfxBytes is not null && _cachedMetadata is not null)
            {
                return;
            }

            var resolvedPath = ResolveCertificatePath(_options.CertificatePath);
            var password = string.IsNullOrWhiteSpace(_options.CertificatePassword)
                ? DefaultDevPassword
                : _options.CertificatePassword;

            if (!File.Exists(resolvedPath))
            {
                if (!_options.AutoGenerateDevCertificate)
                {
                    throw new FileNotFoundException($"Không tìm thấy tệp chứng thư số X.509 tại đường dẫn: {resolvedPath}");
                }

                var directory = Path.GetDirectoryName(resolvedPath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var generatedPfx = CreateSelfSignedPfxBytes(password);
                File.WriteAllBytes(resolvedPath, generatedPfx);
            }

            var pfxBytes = File.ReadAllBytes(resolvedPath);
            using var dotnetCert = X509CertificateLoader.LoadPkcs12(
                pfxBytes,
                password,
                X509KeyStorageFlags.Exportable);

            _cachedPfxBytes = pfxBytes;
            _cachedPassword = password;
            _cachedMetadata = new DigitalSignatureMetadata(
                CertificateSubject: dotnetCert.Subject,
                CertificateIssuer: dotnetCert.Issuer,
                CertificateThumbprint: dotnetCert.Thumbprint,
                CertificateSerialNumber: dotnetCert.SerialNumber,
                SignatureAlgorithm: ElectronicContractDefaults.SignatureAlgorithm);
        }
    }

    private byte[] CreateSelfSignedPfxBytes(string password)
    {
        using var rsa = RSA.Create(2048);
        var distinguishedName = new X500DistinguishedName(
            $"CN={_options.OrganizationName}, O=GymX Training Club, L=Hanoi, C=VN");

        var request = new CertificateRequest(
            distinguishedName,
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation,
            true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));

        var notBefore = DateTimeOffset.UtcNow.AddMinutes(-5);
        var notAfter = notBefore.AddYears(5);
        using var certificate = request.CreateSelfSigned(notBefore, notAfter);

        return certificate.Export(X509ContentType.Pfx, password);
    }

    private static string ResolveCertificatePath(string configuredPath)
    {
        var path = string.IsNullOrWhiteSpace(configuredPath)
            ? "certs/gymx-dev-signing.pfx"
            : configuredPath.Trim();

        return Path.IsPathRooted(path)
            ? path
            : Path.Combine(Directory.GetCurrentDirectory(), path);
    }
}
