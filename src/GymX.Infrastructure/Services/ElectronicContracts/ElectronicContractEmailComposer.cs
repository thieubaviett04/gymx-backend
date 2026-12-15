using System.Globalization;
using System.Net;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Domain.Constants.Contracts;
using GymX.Infrastructure.Options;
using GymX.Infrastructure.Services.ElectronicContracts.Abstractions;
using Microsoft.Extensions.Options;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed class ElectronicContractEmailComposer(
    IEmailService emailService,
    IOptions<DigitalSigningOptions> options) : IElectronicContractEmailComposer
{
    private static readonly CultureInfo VietnamCulture = new("vi-VN");
    private readonly DigitalSigningOptions _options = options.Value;

    public Task<bool> SendSigningInvitationAsync(
        string memberEmail,
        string memberFullName,
        string contractNumber,
        string packageName,
        decimal finalTotalAmount,
        string signingUrl,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default,
        string documentType = ElectronicContractDocumentType.Registration,
        string? signerRoleLabel = null)
    {
        var documentDisplayName = ElectronicContractDocumentType.GetDisplayName(documentType);
        var codeLabel = ElectronicContractDocumentType.GetCodeLabel(documentType);
        var expiresAtVietnam = expiresAtUtc.AddHours(7).ToString("HH:mm dd/MM/yyyy", VietnamCulture);
        var formattedAmount = string.Format(VietnamCulture, "{0:N0} VNĐ", finalTotalAmount);
        var encodedName = WebUtility.HtmlEncode(memberFullName);
        var encodedContract = WebUtility.HtmlEncode(contractNumber);
        var encodedPackage = WebUtility.HtmlEncode(packageName);
        var encodedUrl = WebUtility.HtmlEncode(signingUrl);
        var encodedAddress = WebUtility.HtmlEncode(_options.OrganizationAddress);
        var encodedHotline = WebUtility.HtmlEncode(_options.OrganizationHotline);
        var roleLine = string.IsNullOrWhiteSpace(signerRoleLabel)
            ? string.Empty
            : $"<tr><td style=\"padding: 8px; border: 1px solid #e2e8f0; color: #475569;\">Vai trò ký</td><td style=\"padding: 8px; border: 1px solid #e2e8f0; font-weight: bold;\">{WebUtility.HtmlEncode(signerRoleLabel)}</td></tr>";

        var htmlBody = $"""
            <div style="font-family: Arial, Helvetica, sans-serif; max-width: 620px; margin: 0 auto; color: #0f172a; line-height: 1.6;">
              <div style="background: #064343; color: #ffffff; padding: 20px 24px; border-radius: 10px 10px 0 0;">
                <h2 style="margin: 0; font-size: 20px;">GYMX TRAINING CLUB</h2>
                <p style="margin: 4px 0 0; font-size: 13px; opacity: 0.9;">Yêu cầu xem và ký {WebUtility.HtmlEncode(documentDisplayName.ToLowerInvariant())} điện tử</p>
              </div>
              <div style="border: 1px solid #e2e8f0; border-top: none; padding: 24px; border-radius: 0 0 10px 10px; background: #ffffff;">
                <p>Xin chào <strong>{encodedName}</strong>,</p>
                <p>GymX đã khởi tạo <strong>{WebUtility.HtmlEncode(documentDisplayName)}</strong> điện tử cho gói tập của bạn. Vui lòng kiểm tra thông tin và hoàn tất ký xác nhận:</p>
                <table style="width: 100%; border-collapse: collapse; margin: 16px 0; font-size: 14px;">
                  <tr><td style="padding: 8px; border: 1px solid #e2e8f0; color: #475569;">{WebUtility.HtmlEncode(codeLabel)}</td><td style="padding: 8px; border: 1px solid #e2e8f0; font-weight: bold;">{encodedContract}</td></tr>
                  {roleLine}
                  <tr><td style="padding: 8px; border: 1px solid #e2e8f0; color: #475569;">Gói dịch vụ</td><td style="padding: 8px; border: 1px solid #e2e8f0; font-weight: bold;">{encodedPackage}</td></tr>
                  <tr><td style="padding: 8px; border: 1px solid #e2e8f0; color: #475569;">Tổng giá trị</td><td style="padding: 8px; border: 1px solid #e2e8f0; font-weight: bold; color: #064343;">{formattedAmount}</td></tr>
                  <tr><td style="padding: 8px; border: 1px solid #e2e8f0; color: #475569;">Hiệu lực liên kết</td><td style="padding: 8px; border: 1px solid #e2e8f0;">Đến {expiresAtVietnam} (giờ VN)</td></tr>
                </table>
                <div style="text-align: center; margin: 24px 0;">
                  <a href="{encodedUrl}" style="display: inline-block; background: #064343; color: #ffffff; text-decoration: none; padding: 12px 28px; border-radius: 8px; font-weight: bold; font-size: 15px;">
                    Xem &amp; Ký {WebUtility.HtmlEncode(documentDisplayName)}
                  </a>
                </div>
                <p style="font-size: 13px; color: #64748b;">Nếu nút bấm không hoạt động, bạn có thể sao chép liên kết sau vào trình duyệt:<br/><a href="{encodedUrl}" style="color: #064343; word-break: break-all;">{encodedUrl}</a></p>
                <hr style="border: none; border-top: 1px solid #e2e8f0; margin: 20px 0;"/>
                <p style="font-size: 12px; color: #64748b; margin: 0;">{_options.OrganizationName} · {encodedAddress} · Hotline: {encodedHotline}</p>
              </div>
            </div>
            """;

        return emailService.SendEmailAsync(
            memberEmail,
            $"[GymX] Mời ký {documentDisplayName.ToLowerInvariant()} điện tử {contractNumber}",
            htmlBody,
            cancellationToken);
    }

    public Task<bool> SendOtpEmailAsync(
        string memberEmail,
        string memberFullName,
        string contractNumber,
        string otpCode,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default,
        string documentType = ElectronicContractDocumentType.Registration)
    {
        var documentDisplayName = ElectronicContractDocumentType.GetDisplayName(documentType);
        var expiresAtVietnam = expiresAtUtc.AddHours(7).ToString("HH:mm:ss dd/MM/yyyy", VietnamCulture);
        var encodedName = WebUtility.HtmlEncode(memberFullName);
        var encodedContract = WebUtility.HtmlEncode(contractNumber);
        var encodedOtp = WebUtility.HtmlEncode(otpCode);

        var htmlBody = $"""
            <div style="font-family: Arial, Helvetica, sans-serif; max-width: 560px; margin: 0 auto; color: #0f172a; line-height: 1.6;">
              <div style="background: #064343; color: #ffffff; padding: 18px 24px; border-radius: 10px 10px 0 0;">
                <h2 style="margin: 0; font-size: 18px;">MÃ XÁC THỰC KÝ {WebUtility.HtmlEncode(documentDisplayName.ToUpperInvariant())} GYMX</h2>
              </div>
              <div style="border: 1px solid #e2e8f0; border-top: none; padding: 24px; border-radius: 0 0 10px 10px; background: #ffffff;">
                <p>Xin chào <strong>{encodedName}</strong>,</p>
                <p>Bạn đang thực hiện ký <strong>{WebUtility.HtmlEncode(documentDisplayName.ToLowerInvariant())}</strong> điện tử số <strong>{encodedContract}</strong>. Vui lòng nhập mã OTP bên dưới để xác nhận danh tính:</p>
                <div style="text-align: center; margin: 22px 0;">
                  <span style="display: inline-block; letter-spacing: 8px; font-size: 30px; font-weight: bold; color: #064343; background: #f0fdfa; border: 1px dashed #064343; padding: 12px 24px; border-radius: 8px;">{encodedOtp}</span>
                </div>
                <p style="font-size: 13px; color: #475569;">Mã có hiệu lực đến <strong>{expiresAtVietnam}</strong> (5 phút) và tối đa 5 lần nhập sai. Tuyệt đối không chia sẻ mã này cho người khác.</p>
              </div>
            </div>
            """;

        return emailService.SendEmailAsync(
            memberEmail,
            $"[GymX] Mã OTP {otpCode} xác thực ký {documentDisplayName.ToLowerInvariant()} {contractNumber}",
            htmlBody,
            cancellationToken);
    }

    public Task<bool> SendSignedContractPdfAsync(
        string memberEmail,
        string memberFullName,
        string contractNumber,
        string packageName,
        DateTime signedAtUtc,
        string documentHashSha256,
        string verifyUrl,
        byte[] signedPdfBytes,
        CancellationToken cancellationToken = default,
        string documentType = ElectronicContractDocumentType.Registration)
    {
        var documentDisplayName = ElectronicContractDocumentType.GetDisplayName(documentType);
        var codeLabel = ElectronicContractDocumentType.GetCodeLabel(documentType);
        var filePrefix = ElectronicContractDocumentType.GetPdfFilePrefix(documentType);
        var signedAtVietnam = signedAtUtc.AddHours(7).ToString("HH:mm:ss dd/MM/yyyy", VietnamCulture);
        var encodedName = WebUtility.HtmlEncode(memberFullName);
        var encodedContract = WebUtility.HtmlEncode(contractNumber);
        var encodedPackage = WebUtility.HtmlEncode(packageName);
        var encodedHash = WebUtility.HtmlEncode(documentHashSha256);
        var encodedVerifyUrl = WebUtility.HtmlEncode(verifyUrl);

        var htmlBody = $"""
            <div style="font-family: Arial, Helvetica, sans-serif; max-width: 620px; margin: 0 auto; color: #0f172a; line-height: 1.6;">
              <div style="background: #064343; color: #ffffff; padding: 20px 24px; border-radius: 10px 10px 0 0;">
                <h2 style="margin: 0; font-size: 20px;">{WebUtility.HtmlEncode(documentDisplayName.ToUpperInvariant())} ĐÃ KÝ SỐ THÀNH CÔNG</h2>
                <p style="margin: 4px 0 0; font-size: 13px; opacity: 0.9;">GymX Training Club gửi kèm bản PDF đã niêm phong chữ ký số X.509</p>
              </div>
              <div style="border: 1px solid #e2e8f0; border-top: none; padding: 24px; border-radius: 0 0 10px 10px; background: #ffffff;">
                <p>Xin chào <strong>{encodedName}</strong>,</p>
                <p>{WebUtility.HtmlEncode(documentDisplayName)} điện tử của bạn đã được ký xác nhận và niêm phong toàn vẹn bằng chứng thư số X.509. File PDF chính thức được đính kèm ngay trong Email này để bạn lưu trữ đối chứng.</p>
                <table style="width: 100%; border-collapse: collapse; margin: 16px 0; font-size: 13px;">
                  <tr><td style="padding: 8px; border: 1px solid #e2e8f0; color: #475569;">{WebUtility.HtmlEncode(codeLabel)}</td><td style="padding: 8px; border: 1px solid #e2e8f0; font-weight: bold;">{encodedContract}</td></tr>
                  <tr><td style="padding: 8px; border: 1px solid #e2e8f0; color: #475569;">Gói dịch vụ</td><td style="padding: 8px; border: 1px solid #e2e8f0; font-weight: bold;">{encodedPackage}</td></tr>
                  <tr><td style="padding: 8px; border: 1px solid #e2e8f0; color: #475569;">Thời điểm ký số</td><td style="padding: 8px; border: 1px solid #e2e8f0;">{signedAtVietnam} (giờ VN)</td></tr>
                  <tr><td style="padding: 8px; border: 1px solid #e2e8f0; color: #475569;">Mã băm toàn vẹn SHA-256</td><td style="padding: 8px; border: 1px solid #e2e8f0; font-family: monospace; word-break: break-all;">{encodedHash}</td></tr>
                </table>
                <p style="font-size: 13px;">Bạn có thể kiểm tra tính nguyên vẹn của file PDF bất cứ lúc nào tại: <a href="{encodedVerifyUrl}" style="color: #064343;">{encodedVerifyUrl}</a></p>
              </div>
            </div>
            """;

        return emailService.SendEmailWithAttachmentAsync(
            memberEmail,
            $"[GymX] Bản PDF {documentDisplayName} đã ký số - {contractNumber}",
            htmlBody,
            signedPdfBytes,
            $"{filePrefix}_{contractNumber}.pdf",
            ElectronicContractDefaults.PdfContentType,
            cancellationToken);
    }
}
