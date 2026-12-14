using GymX.Application.Common.Interfaces;
using GymX.Infrastructure.Options;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace GymX.Infrastructure.Services;

public class EmailService(
    IOptions<MailOptions> mailOptions,
    ILogger<EmailService> logger) : IEmailService
{
    private readonly MailOptions _options = mailOptions.Value;

    public Task<bool> SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        return SendInternalAsync(to, subject, htmlBody, null, null, null, cancellationToken);
    }

    public Task<bool> SendEmailWithAttachmentAsync(
        string to,
        string subject,
        string htmlBody,
        byte[] attachmentBytes,
        string attachmentFileName,
        string attachmentContentType = "application/pdf",
        CancellationToken cancellationToken = default)
    {
        return SendInternalAsync(
            to,
            subject,
            htmlBody,
            attachmentBytes,
            attachmentFileName,
            attachmentContentType,
            cancellationToken);
    }

    private async Task<bool> SendInternalAsync(
        string to,
        string subject,
        string htmlBody,
        byte[]? attachmentBytes,
        string? attachmentFileName,
        string? attachmentContentType,
        CancellationToken cancellationToken)
    {
        try
        {
            var email = new MimeMessage();
            email.From.Add(new MailboxAddress(_options.DisplayName, _options.From));
            email.To.Add(MailboxAddress.Parse(to));
            email.Subject = subject;

            var builder = new BodyBuilder { HtmlBody = htmlBody };
            if (attachmentBytes is { Length: > 0 } && !string.IsNullOrWhiteSpace(attachmentFileName))
            {
                var contentType = ContentType.Parse(string.IsNullOrWhiteSpace(attachmentContentType)
                    ? "application/pdf"
                    : attachmentContentType);
                builder.Attachments.Add(attachmentFileName, attachmentBytes, contentType);
            }

            email.Body = builder.ToMessageBody();

            using var smtp = new SmtpClient();
            smtp.Timeout = 15000;

            await smtp.ConnectAsync(_options.SmtpServer, _options.Port, SecureSocketOptions.StartTls, cancellationToken);
            await smtp.AuthenticateAsync(_options.Username, _options.Password, cancellationToken);

            await smtp.SendAsync(email, cancellationToken);
            await smtp.DisconnectAsync(true, cancellationToken);

            logger.LogInformation("Đã gửi email thành công tới {To}", to);
            return true;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Lỗi khi gửi email tới {To}. Chi tiết: {Message}", to, exception.Message);
            return false;
        }
    }
}
