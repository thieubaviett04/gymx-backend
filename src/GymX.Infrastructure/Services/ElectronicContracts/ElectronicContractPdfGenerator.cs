using System.Globalization;
using System.Text.RegularExpressions;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Domain.Constants.Contracts;
using GymX.Infrastructure.Services.ElectronicContracts.Abstractions;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed partial class ElectronicContractPdfGenerator : IElectronicContractPdfGenerator
{
    private const string InkHex = "#111111";
    private const string MutedHex = "#4B5563";
    private const string BorderHex = "#D1D5DB";

    [GeneratedRegex(@"(\d{1,3}(?:\.\d{3})+(?:\s?(?:VNĐ|VND|đ|₫)))")]
    private static partial Regex MoneyTokenRegex();

    static ElectronicContractPdfGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.UseSystemFonts = true;
        QuestPDF.Settings.ThrowOnMissingFontFamilies = false;
    }

    public byte[] GenerateContractPdf(ElectronicContractPdfRenderRequest request)
    {
        var snapshot = request.Snapshot;
        var isRenewal = string.Equals(snapshot.DocumentType, ElectronicContractDocumentType.Renewal, StringComparison.OrdinalIgnoreCase);
        var isTransfer = string.Equals(snapshot.DocumentType, ElectronicContractDocumentType.Transfer, StringComparison.OrdinalIgnoreCase);
        var qrPngBytes = GenerateQrPng(request.VerifyUrl);
        var (dayText, monthText, yearText) = ParseContractDateParts(snapshot.ContractDate);
        var legalBases = snapshot.LegalBases is { Count: > 0 }
            ? snapshot.LegalBases
            :
            [
                "Căn cứ Bộ luật Dân sự số 91/2015/QH13 ngày 24 tháng 11 năm 2015;",
                "Căn cứ Luật Giao dịch điện tử số 20/2023/QH15 ngày 22 tháng 06 năm 2023;",
                "Căn cứ Quy chế hoạt động, Nội quy vận hành và Chính sách Hội viên của Hệ thống GymX;",
                isTransfer
                    ? "Căn cứ nhu cầu và sự thỏa thuận tự nguyện của ba bên."
                    : "Căn cứ nhu cầu và sự thỏa thuận tự nguyện của hai bên."
            ];

        var documentTitle = isTransfer
            ? "BIÊN BẢN THỎA THUẬN CHUYỂN NHƯỢNG HỢP ĐỒNG HỘI VIÊN"
            : isRenewal
                ? "PHỤ LỤC GIA HẠN HỢP ĐỒNG HỘI VIÊN PHÒNG TẬP GYMX"
                : "HỢP ĐỒNG HỘI VIÊN PHÒNG TẬP GYMX";

        var numberSubline = isTransfer && !string.IsNullOrWhiteSpace(snapshot.OriginalContractNumber)
            ? $"Số: {snapshot.ContractNumber} (Chuyển nhượng từ HĐ {snapshot.OriginalContractNumber} sang HĐ {snapshot.NewContractNumber})"
            : isRenewal && !string.IsNullOrWhiteSpace(snapshot.OriginalContractNumber)
                ? $"Số: {snapshot.ContractNumber} (Đính kèm Hợp đồng gốc số: {snapshot.OriginalContractNumber})"
                : $"Số: {snapshot.ContractNumber}";

        var introPartyPhrase = isTransfer
            ? ", tại Cơ sở Hệ thống phòng tập GymX, các bên tham gia ký kết gồm:"
            : ", tại Cơ sở Hệ thống phòng tập GymX, hai bên tham gia ký kết gồm:";

        var agreementLead = isTransfer
            ? "Các Bên thống nhất ký kết Biên bản thỏa thuận chuyển nhượng Hợp đồng Hội viên GymX với các điều khoản cụ thể sau:"
            : isRenewal
                ? "Hai Bên thống nhất ký kết Phụ lục gia hạn Hợp đồng Hội viên phòng tập GymX với các điều khoản cụ thể sau:"
                : "Hai Bên thống nhất giao kết Hợp đồng Hội viên phòng tập GymX với các điều khoản cụ thể sau:";

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.MarginHorizontal(50);
                page.MarginVertical(44);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(style => style.FontFamily("Times New Roman").FontSize(11.2f).FontColor(InkHex).LineHeight(1.4f));

                page.Content().Column(column =>
                {
                    column.Spacing(6);
                    column.Item().AlignCenter().Text("CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM").Bold().FontSize(12);
                    column.Item().AlignCenter().Text("Độc lập – Tự do – Hạnh phúc").Bold().FontSize(11.5f);
                    column.Item().PaddingBottom(8).AlignCenter().Width(145).LineHorizontal(0.8f).LineColor(InkHex);
                    column.Item().PaddingTop(4).AlignCenter().Text(documentTitle).Bold().FontSize(isTransfer ? 13.5f : 14.2f);
                    column.Item().PaddingBottom(6).AlignCenter().Text(numberSubline).Italic().FontSize(10.5f);

                    column.Item().PaddingLeft(12).Column(basesCol =>
                    {
                        basesCol.Spacing(2);
                        foreach (var basis in legalBases)
                            basesCol.Item().Text($"-  {basis}").Italic().FontSize(10.2f);
                    });

                    column.Item().PaddingTop(5).Text(text =>
                    {
                        text.Span("Hôm nay, ngày ").FontSize(10.8f);
                        text.Span(dayText).Bold().FontSize(10.8f);
                        text.Span(" tháng ").FontSize(10.8f);
                        text.Span(monthText).Bold().FontSize(10.8f);
                        text.Span(" năm ").FontSize(10.8f);
                        text.Span(yearText).Bold().FontSize(10.8f);
                        text.Span(introPartyPhrase).FontSize(10.8f);
                    });

                    if (isTransfer)
                        ElectronicContractPdfSections.RenderTransferPartiesBlock(column, snapshot);
                    else
                        ElectronicContractPdfSections.RenderTwoPartiesBlock(column, snapshot, isRenewal);

                    column.Item().PaddingTop(4).Text(agreementLead).Justify();

                    foreach (var clause in snapshot.Clauses)
                    {
                        column.Item().PaddingTop(5).Column(clauseCol =>
                        {
                            clauseCol.Spacing(3.5f);
                            clauseCol.Item().Text(clause.Heading).Bold().FontSize(11.2f);
                            foreach (var paragraph in clause.Content.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                                RenderClauseParagraph(clauseCol, paragraph.Trim());
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(snapshot.AdditionalTerms))
                    {
                        column.Item().PaddingTop(5).Column(extraCol =>
                        {
                            extraCol.Spacing(3);
                            extraCol.Item().Text("ĐIỀU KHOẢN BỔ SUNG / GHI CHÚ").Bold().FontSize(11.2f);
                            extraCol.Item().PaddingLeft(14).Text(text =>
                            {
                                text.Justify();
                                AppendTextWithBoldMoney(text, snapshot.AdditionalTerms);
                            });
                        });
                    }

                    column.Item().ShowEntire().PaddingTop(18).Column(signatureSection =>
                    {
                        signatureSection.Spacing(12);
                        if (isTransfer)
                            ElectronicContractPdfSections.RenderThreeColumnSignatures(signatureSection, request, snapshot);
                        else
                            ElectronicContractPdfSections.RenderTwoColumnSignatures(signatureSection, request, snapshot);

                        signatureSection.Item().PaddingTop(6).BorderTop(0.5f).BorderColor(BorderHex).PaddingTop(8).Row(verifyRow =>
                        {
                            verifyRow.Spacing(10);
                            verifyRow.AutoItem().Width(56).Height(56).Image(qrPngBytes).FitArea();
                            verifyRow.RelativeItem().Column(verifyCol =>
                            {
                                verifyCol.Spacing(2);
                                verifyCol.Item().Text("Tra cứu và kiểm tra tính toàn vẹn của văn bản điện tử").Bold().FontSize(9.5f);
                                verifyCol.Item().Text($"Quét mã QR hoặc truy cập: {request.VerifyUrl}").FontSize(8.5f).FontColor(MutedHex);
                                verifyCol.Item().Text($"Chứng thư số: {request.CertificateSubject}").FontSize(8).FontColor(MutedHex);
                            });
                        });
                    });
                });

                page.Footer().AlignCenter().Text(footer =>
                {
                    footer.Span("Trang ").FontSize(9.5f).FontColor(MutedHex);
                    footer.CurrentPageNumber().FontSize(9.5f).FontColor(MutedHex);
                    footer.Span(" / ").FontSize(9.5f).FontColor(MutedHex);
                    footer.TotalPages().FontSize(9.5f).FontColor(MutedHex);
                });
            });
        });

        return document.GeneratePdf();
    }

    private static void RenderClauseParagraph(ColumnDescriptor parentColumn, string paragraph)
    {
        parentColumn.Item().PaddingLeft(14).Text(text =>
        {
            text.Justify();
            AppendTextWithBoldMoney(text, paragraph);
        });
    }

    private static void AppendTextWithBoldMoney(TextDescriptor text, string content)
    {
        var matches = MoneyTokenRegex().Matches(content);
        if (matches.Count == 0)
        {
            text.Span(content);
            return;
        }

        var cursor = 0;
        foreach (Match match in matches)
        {
            if (match.Index > cursor)
                text.Span(content[cursor..match.Index]);
            text.Span(match.Value).Bold();
            cursor = match.Index + match.Length;
        }

        if (cursor < content.Length)
            text.Span(content[cursor..]);
    }

    private static (string Day, string Month, string Year) ParseContractDateParts(string rawDate)
    {
        if (DateOnly.TryParseExact(rawDate, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return (parsed.Day.ToString("00"), parsed.Month.ToString("00"), parsed.Year.ToString("0000"));

        var nowVn = DateTime.UtcNow.AddHours(7);
        return (nowVn.Day.ToString("00"), nowVn.Month.ToString("00"), nowVn.Year.ToString("0000"));
    }

    private static byte[] GenerateQrPng(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        using var pngQr = new PngByteQRCode(data);
        return pngQr.GetGraphic(6);
    }
}
