using System.Globalization;
using System.Text.RegularExpressions;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed partial class ElectronicContractPdfGenerator : IElectronicContractPdfGenerator
{
    private const string InkHex = "#111111";
    private const string MutedHex = "#4B5563";
    private const string StampRedHex = "#DC2626";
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
        var qrPngBytes = GenerateQrPng(request.VerifyUrl);
        var (dayText, monthText, yearText) = ParseContractDateParts(snapshot.ContractDate);
        var legalBases = snapshot.LegalBases is { Count: > 0 }
            ? snapshot.LegalBases
            :
            [
                "Căn cứ Bộ luật Dân sự số 91/2015/QH13 ngày 24 tháng 11 năm 2015;",
                "Căn cứ Luật Giao dịch điện tử số 20/2023/QH15 ngày 22 tháng 06 năm 2023;",
                "Căn cứ Quy chế hoạt động, Nội quy vận hành và Chính sách Hội viên của Hệ thống GymX;",
                "Căn cứ nhu cầu và sự thỏa thuận tự nguyện của hai bên."
            ];

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.MarginHorizontal(56);
                page.MarginVertical(46);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(style => style.FontFamily("Times New Roman").FontSize(11.5f).FontColor(InkHex).LineHeight(1.42f));

                page.Content().Column(column =>
                {
                    column.Spacing(6);

                    column.Item().AlignCenter().Text("CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM").Bold().FontSize(12);
                    column.Item().AlignCenter().Text("Độc lập – Tự do – Hạnh phúc").Bold().FontSize(11.5f);
                    column.Item().PaddingBottom(8).AlignCenter().Width(145).LineHorizontal(0.8f).LineColor(InkHex);

                    column.Item().PaddingTop(4).AlignCenter().Text("HỢP ĐỒNG HỘI VIÊN PHÒNG TẬP GYMX").Bold().FontSize(14.5f);
                    column.Item().PaddingBottom(6).AlignCenter().Text($"Số: {snapshot.ContractNumber}").Italic().FontSize(11);

                    column.Item().PaddingLeft(14).Column(basesCol =>
                    {
                        basesCol.Spacing(2);
                        foreach (var basis in legalBases)
                        {
                            basesCol.Item().Text($"-  {basis}").Italic().FontSize(10.5f);
                        }
                    });

                    column.Item().PaddingTop(6).Text(text =>
                    {
                        text.Span("Hôm nay, ngày ").FontSize(11f);
                        text.Span(dayText).Bold().FontSize(11f);
                        text.Span(" tháng ").FontSize(11f);
                        text.Span(monthText).Bold().FontSize(11f);
                        text.Span(" năm ").FontSize(11f);
                        text.Span(yearText).Bold().FontSize(11f);
                        text.Span(", tại Cơ sở Hệ thống phòng tập GymX, hai bên tham gia ký kết gồm:").FontSize(11f);
                    });

                    column.Item().PaddingVertical(6).BorderTop(0.6f).BorderBottom(0.6f).BorderColor(BorderHex).PaddingVertical(8).Row(partiesRow =>
                    {
                        partiesRow.Spacing(0);

                        partiesRow.RelativeItem().BorderRight(0.5f).BorderColor(BorderHex).PaddingRight(16).Column(partyACol =>
                        {
                            partyACol.Spacing(2.5f);
                            partyACol.Item().PaddingBottom(2).Text("BÊN A: ĐƠN VỊ CUNG CẤP DỊCH VỤ").Bold().FontSize(10.5f);
                            RenderCompactFieldRow(partyACol, "Đơn vị", FormatShortOrganizationName(snapshot.OrganizationName), true);
                            RenderCompactFieldRow(partyACol, "Đại diện", snapshot.RepresentativeName, false);
                            RenderCompactFieldRow(partyACol, "Mã số thuế", snapshot.OrganizationTaxCode ?? "0109886688", false);
                            RenderCompactFieldRow(partyACol, "Điện thoại", snapshot.OrganizationHotline, false);
                            RenderCompactFieldRow(partyACol, "Email", snapshot.OrganizationEmail, false);
                            RenderCompactFieldRow(partyACol, "Địa chỉ", snapshot.OrganizationAddress, false);
                            partyACol.Item().PaddingTop(2).Text("(Sau đây gọi tắt là Bên A)").Italic().FontSize(9.5f).FontColor(MutedHex);
                        });

                        partiesRow.RelativeItem().PaddingLeft(24).Column(partyBCol =>
                        {
                            partyBCol.Spacing(2.5f);
                            partyBCol.Item().PaddingBottom(2).Text("BÊN B: HỘI VIÊN ĐĂNG KÝ").Bold().FontSize(10.5f);
                            RenderCompactFieldRow(partyBCol, "Họ và tên", snapshot.MemberFullName, true);
                            RenderCompactFieldRow(partyBCol, "Mã hội viên", snapshot.MemberCode, false);
                            RenderCompactFieldRow(partyBCol, "Gói dịch vụ", snapshot.PackageName, false);
                            RenderCompactFieldRow(partyBCol, "Điện thoại", snapshot.MemberPhone, false);
                            RenderCompactFieldRow(partyBCol, "Email", snapshot.MemberEmail, false);
                            RenderCompactFieldRow(partyBCol, "CCCD/CMND", snapshot.MemberNationalId, false);
                            RenderCompactFieldRow(partyBCol, "Địa chỉ", snapshot.MemberAddress, false);
                            RenderCompactFieldRow(partyBCol, "Sức khỏe", string.IsNullOrWhiteSpace(snapshot.MemberHealthNote) ? "Bình thường" : snapshot.MemberHealthNote, false);
                            partyBCol.Item().PaddingTop(2).Text("(Sau đây gọi tắt là Bên B)").Italic().FontSize(9.5f).FontColor(MutedHex);
                        });
                    });

                    column.Item().PaddingTop(4).Text(
                        "Hai Bên thống nhất giao kết Hợp đồng Hội viên phòng tập GymX với các điều khoản cụ thể sau:")
                        .Justify();

                    foreach (var clause in snapshot.Clauses)
                    {
                        column.Item().PaddingTop(6).Column(clauseCol =>
                        {
                            clauseCol.Spacing(4);
                            clauseCol.Item().Text(clause.Heading).Bold().FontSize(11.5f);

                            var paragraphs = clause.Content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                            foreach (var paragraph in paragraphs)
                            {
                                RenderClauseParagraph(clauseCol, paragraph.Trim());
                            }
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(snapshot.AdditionalTerms))
                    {
                        column.Item().PaddingTop(6).Column(extraCol =>
                        {
                            extraCol.Spacing(3);
                            extraCol.Item().Text("ĐIỀU KHOẢN BỔ SUNG THỎA THUẬN RIÊNG").Bold().FontSize(11.5f);
                            extraCol.Item().PaddingLeft(14).Text(text =>
                            {
                                text.Justify();
                                AppendTextWithBoldMoney(text, snapshot.AdditionalTerms);
                            });
                        });
                    }

                    column.Item().ShowEntire().PaddingTop(20).Column(signatureSection =>
                    {
                        signatureSection.Spacing(14);

                        signatureSection.Item().Row(signRow =>
                        {
                            signRow.Spacing(24);

                            signRow.RelativeItem().Column(partyASign =>
                            {
                                partyASign.Spacing(3);
                                partyASign.Item().AlignCenter().Text("ĐẠI DIỆN BÊN A").Bold().FontSize(11.5f);
                                partyASign.Item().AlignCenter().Text("(Ký số và đóng dấu)").Italic().FontSize(10);

                                partyASign.Item().PaddingTop(6).Border(1.2f).BorderColor(StampRedHex).Background(Colors.White).Padding(8).Column(stampBox =>
                                {
                                    stampBox.Spacing(2.5f);
                                    stampBox.Item().AlignCenter().Text("CHỮ KÝ SỐ HỢP LỆ").Bold().FontSize(8.5f).FontColor("#16A34A");
                                    stampBox.Item().AlignCenter().Text($"Ký bởi: {FormatShortOrganizationName(snapshot.OrganizationName).ToUpperInvariant()}")
                                        .Bold().FontSize(8.5f).FontColor("#991B1B");
                                    stampBox.Item().AlignCenter().Text($"Ngày ký: {request.SignedAtVn:HH:mm:ss dd/MM/yyyy}").FontSize(8).FontColor(InkHex);
                                    stampBox.Item().AlignCenter().Text($"Serial: {request.CertificateSerialNumber}").FontSize(7.5f).FontColor(MutedHex);
                                });

                                partyASign.Item().PaddingTop(6).AlignCenter().Text(snapshot.RepresentativeName).Bold().FontSize(11.5f);
                            });

                            signRow.RelativeItem().Column(partyBSign =>
                            {
                                partyBSign.Spacing(3);
                                partyBSign.Item().AlignCenter().Text("ĐẠI DIỆN BÊN B").Bold().FontSize(11.5f);
                                partyBSign.Item().AlignCenter().Text("(Ký và ghi rõ họ tên)").Italic().FontSize(10);

                                partyBSign.Item().PaddingTop(6).Height(72).AlignCenter().AlignMiddle()
                                    .Image(request.CustomerSignaturePngBytes).FitArea();
                                partyBSign.Item().AlignCenter().Text(snapshot.MemberFullName).Bold().FontSize(11.5f);
                                partyBSign.Item().AlignCenter()
                                    .Text($"Xác thực OTP lúc {request.OtpVerifiedAtVn:HH:mm:ss dd/MM/yyyy}")
                                    .Italic().FontSize(8.5f).FontColor(MutedHex);
                            });
                        });

                        signatureSection.Item().PaddingTop(6).BorderTop(0.5f).BorderColor(BorderHex).PaddingTop(8).Row(verifyRow =>
                        {
                            verifyRow.Spacing(10);
                            verifyRow.AutoItem().Width(58).Height(58).Image(qrPngBytes).FitArea();
                            verifyRow.RelativeItem().Column(verifyCol =>
                            {
                                verifyCol.Spacing(2);
                                verifyCol.Item().Text("Tra cứu và kiểm tra tính toàn vẹn của Hợp đồng điện tử").Bold().FontSize(9.5f);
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

    private static void RenderCompactFieldRow(
        ColumnDescriptor parentColumn,
        string label,
        string? value,
        bool isBold)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        parentColumn.Item().Row(row =>
        {
            row.ConstantItem(64).Text(label).FontSize(10.2f).FontColor(MutedHex);
            row.ConstantItem(7).Text(":").FontSize(10.2f).FontColor(MutedHex);
            var textSpan = row.RelativeItem().Text(value.Trim()).FontSize(10.2f);
            if (isBold)
            {
                textSpan.Bold();
            }
        });
    }

    private static string FormatShortOrganizationName(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName) || rawName.Length > 30)
        {
            return "Công ty TNHH GymX";
        }

        return rawName.Trim();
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
            {
                text.Span(content[cursor..match.Index]);
            }

            text.Span(match.Value).Bold();
            cursor = match.Index + match.Length;
        }

        if (cursor < content.Length)
        {
            text.Span(content[cursor..]);
        }
    }

    private static (string Day, string Month, string Year) ParseContractDateParts(string rawDate)
    {
        if (DateOnly.TryParseExact(rawDate, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return (parsed.Day.ToString("00"), parsed.Month.ToString("00"), parsed.Year.ToString("0000"));
        }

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
