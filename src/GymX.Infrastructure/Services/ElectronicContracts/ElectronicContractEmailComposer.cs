using System.Globalization;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Templates;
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
        var expiresAtVietnam = expiresAtUtc.AddHours(7).ToString("HH:mm · dd/MM/yyyy", VietnamCulture);
        var footerLine = BuildFooterLine();

        var htmlBody = EmailTemplates.BuildContractSigningInvitationEmail(
            recipientName: memberFullName,
            documentDisplayName: documentDisplayName,
            codeLabel: codeLabel,
            contractNumber: contractNumber,
            packageName: packageName,
            finalTotalAmount: finalTotalAmount,
            signingUrl: signingUrl,
            expiresAtDisplay: expiresAtVietnam,
            signerRoleLabel: signerRoleLabel,
            organizationFooter: footerLine);

        return emailService.SendEmailAsync(
            memberEmail,
            $"[GymX] Mời ký {documentDisplayName.ToLowerInvariant()} {contractNumber}",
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
        var signedAtVietnam = signedAtUtc.AddHours(7).ToString("HH:mm · dd/MM/yyyy", VietnamCulture);
        var footerLine = BuildFooterLine();

        var htmlBody = EmailTemplates.BuildSignedContractPdfEmail(
            recipientName: memberFullName,
            documentDisplayName: documentDisplayName,
            codeLabel: codeLabel,
            contractNumber: contractNumber,
            packageName: packageName,
            signedAtDisplay: signedAtVietnam,
            documentHashSha256: documentHashSha256,
            verifyUrl: verifyUrl,
            organizationFooter: footerLine);

        return emailService.SendEmailWithAttachmentAsync(
            memberEmail,
            $"[GymX] Bản PDF {documentDisplayName.ToLowerInvariant()} đã ký - {contractNumber}",
            htmlBody,
            signedPdfBytes,
            $"{filePrefix}_{contractNumber}.pdf",
            ElectronicContractDefaults.PdfContentType,
            cancellationToken);
    }

    private string BuildFooterLine()
    {
        var parts = new List<string> { "GymX" };
        if (!string.IsNullOrWhiteSpace(_options.OrganizationAddress))
        {
            parts.Add(_options.OrganizationAddress.Trim());
        }
        if (!string.IsNullOrWhiteSpace(_options.OrganizationHotline))
        {
            parts.Add($"Hotline: {_options.OrganizationHotline.Trim()}");
        }
        return string.Join(" · ", parts);
    }
}
