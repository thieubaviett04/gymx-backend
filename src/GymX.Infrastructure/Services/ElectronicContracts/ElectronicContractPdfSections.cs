using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Infrastructure.Services.ElectronicContracts.Abstractions;
using QuestPDF.Fluent;
using QuestPDF.Helpers;

namespace GymX.Infrastructure.Services.ElectronicContracts;

internal static class ElectronicContractPdfSections
{
    private const string InkHex = "#111111";
    private const string MutedHex = "#4B5563";
    private const string StampRedHex = "#DC2626";
    private const string BorderHex = "#D1D5DB";

    public static void RenderTwoPartiesBlock(ColumnDescriptor column, ElectronicContractSnapshot snapshot, bool isRenewal)
    {
        column.Item().PaddingVertical(6).BorderTop(0.6f).BorderBottom(0.6f).BorderColor(BorderHex).PaddingVertical(8).Row(partiesRow =>
        {
            partiesRow.Spacing(0);

            partiesRow.RelativeItem().BorderRight(0.5f).BorderColor(BorderHex).PaddingRight(14).Column(partyACol =>
            {
                partyACol.Spacing(2.5f);
                partyACol.Item().PaddingBottom(2).Text("BÊN A: ĐƠN VỊ CUNG CẤP DỊCH VỤ").Bold().FontSize(10.2f);
                RenderCompactFieldRow(partyACol, "Đơn vị", FormatShortOrganizationName(snapshot.OrganizationName), true);
                RenderCompactFieldRow(partyACol, "Đại diện", snapshot.RepresentativeName, false);
                RenderCompactFieldRow(partyACol, "Mã số thuế", snapshot.OrganizationTaxCode ?? "0109886688", false);
                RenderCompactFieldRow(partyACol, "Điện thoại", snapshot.OrganizationHotline, false);
                RenderCompactFieldRow(partyACol, "Email", snapshot.OrganizationEmail, false);
                RenderCompactFieldRow(partyACol, "Địa chỉ", snapshot.OrganizationAddress, false);
                partyACol.Item().PaddingTop(2).Text("(Sau đây gọi tắt là Bên A)").Italic().FontSize(9.2f).FontColor(MutedHex);
            });

            partiesRow.RelativeItem().PaddingLeft(20).Column(partyBCol =>
            {
                partyBCol.Spacing(2.5f);
                partyBCol.Item().PaddingBottom(2).Text(isRenewal ? "BÊN B: HỘI VIÊN GIA HẠN" : "BÊN B: HỘI VIÊN ĐĂNG KÝ").Bold().FontSize(10.2f);
                RenderCompactFieldRow(partyBCol, "Họ và tên", snapshot.MemberFullName, true);
                RenderCompactFieldRow(partyBCol, "Mã hội viên", snapshot.MemberCode, false);
                RenderCompactFieldRow(partyBCol, "Gói dịch vụ", snapshot.PackageName, false);
                RenderCompactFieldRow(partyBCol, "Điện thoại", snapshot.MemberPhone, false);
                RenderCompactFieldRow(partyBCol, "Email", snapshot.MemberEmail, false);
                RenderCompactFieldRow(partyBCol, "CCCD/CMND", snapshot.MemberNationalId, false);
                RenderCompactFieldRow(partyBCol, "Địa chỉ", snapshot.MemberAddress, false);
                RenderCompactFieldRow(partyBCol, "Sức khỏe", string.IsNullOrWhiteSpace(snapshot.MemberHealthNote) ? "Bình thường" : snapshot.MemberHealthNote, false);
                partyBCol.Item().PaddingTop(2).Text("(Sau đây gọi tắt là Bên B)").Italic().FontSize(9.2f).FontColor(MutedHex);
            });
        });
    }

    public static void RenderThreePartiesBlock(ColumnDescriptor column, ElectronicContractSnapshot snapshot)
    {
        column.Item().PaddingVertical(5).BorderTop(0.6f).BorderBottom(0.6f).BorderColor(BorderHex).PaddingVertical(7).Column(partiesCol =>
        {
            partiesCol.Spacing(7);

            partiesCol.Item().BorderBottom(0.4f).BorderColor(BorderHex).PaddingBottom(6).Column(partyACol =>
            {
                partyACol.Spacing(2);
                partyACol.Item().Text("BÊN A: ĐƠN VỊ CUNG CẤP DỊCH VỤ (GYMX)").Bold().FontSize(10f);
                partyACol.Item().Row(rowA =>
                {
                    rowA.Spacing(14);
                    rowA.RelativeItem().Column(left =>
                    {
                        left.Spacing(2);
                        RenderCompactFieldRow(left, "Đơn vị", FormatShortOrganizationName(snapshot.OrganizationName), true);
                        RenderCompactFieldRow(left, "Đại diện", snapshot.RepresentativeName, false);
                        RenderCompactFieldRow(left, "Mã số thuế", snapshot.OrganizationTaxCode ?? "0109886688", false);
                    });
                    rowA.RelativeItem().Column(right =>
                    {
                        right.Spacing(2);
                        RenderCompactFieldRow(right, "Điện thoại", snapshot.OrganizationHotline, false);
                        RenderCompactFieldRow(right, "Email", snapshot.OrganizationEmail, false);
                        RenderCompactFieldRow(right, "Địa chỉ", snapshot.OrganizationAddress, false);
                    });
                });
            });

            partiesCol.Item().Row(bcRow =>
            {
                bcRow.Spacing(0);
                bcRow.RelativeItem().BorderRight(0.5f).BorderColor(BorderHex).PaddingRight(12).Column(partyBCol =>
                {
                    partyBCol.Spacing(2);
                    partyBCol.Item().PaddingBottom(1).Text("BÊN B: BÊN CHUYỂN NHƯỢNG").Bold().FontSize(10f);
                    RenderCompactFieldRow(partyBCol, "Họ và tên", snapshot.MemberFullName, true);
                    RenderCompactFieldRow(partyBCol, "Mã hội viên", snapshot.MemberCode, false);
                    RenderCompactFieldRow(partyBCol, "Hợp đồng gốc", snapshot.OriginalContractNumber, false);
                    RenderCompactFieldRow(partyBCol, "Điện thoại", snapshot.MemberPhone, false);
                    RenderCompactFieldRow(partyBCol, "Email", snapshot.MemberEmail, false);
                    RenderCompactFieldRow(partyBCol, "CCCD/CMND", snapshot.MemberNationalId, false);
                    partyBCol.Item().PaddingTop(1).Text("(Sau đây gọi tắt là Bên B)").Italic().FontSize(9f).FontColor(MutedHex);
                });

                bcRow.RelativeItem().PaddingLeft(16).Column(partyCCol =>
                {
                    partyCCol.Spacing(2);
                    partyCCol.Item().PaddingBottom(1).Text("BÊN C: BÊN NHẬN CHUYỂN NHƯỢNG").Bold().FontSize(10f);
                    RenderCompactFieldRow(partyCCol, "Họ và tên", snapshot.SecondaryMemberFullName, true);
                    RenderCompactFieldRow(partyCCol, "Mã hội viên", snapshot.SecondaryMemberCode, false);
                    RenderCompactFieldRow(partyCCol, "Hợp đồng mới", snapshot.NewContractNumber, false);
                    RenderCompactFieldRow(partyCCol, "Điện thoại", snapshot.SecondaryMemberPhone, false);
                    RenderCompactFieldRow(partyCCol, "Email", snapshot.SecondaryMemberEmail, false);
                    RenderCompactFieldRow(partyCCol, "CCCD/CMND", snapshot.SecondaryMemberNationalId, false);
                    RenderCompactFieldRow(partyCCol, "Sức khỏe", string.IsNullOrWhiteSpace(snapshot.SecondaryMemberHealthNote) ? "Bình thường" : snapshot.SecondaryMemberHealthNote, false);
                    partyCCol.Item().PaddingTop(1).Text("(Sau đây gọi tắt là Bên C)").Italic().FontSize(9f).FontColor(MutedHex);
                });
            });
        });
    }

    public static void RenderTwoColumnSignatures(
        ColumnDescriptor signatureSection,
        ElectronicContractPdfRenderRequest request,
        ElectronicContractSnapshot snapshot)
    {
        signatureSection.Item().Row(signRow =>
        {
            signRow.Spacing(24);
            signRow.RelativeItem().Column(partyASign =>
            {
                partyASign.Spacing(3);
                partyASign.Item().AlignCenter().Text("ĐẠI DIỆN BÊN A").Bold().FontSize(11.2f);
                partyASign.Item().AlignCenter().Text("(Ký số và đóng dấu)").Italic().FontSize(9.8f);
                partyASign.Item().PaddingTop(6).Border(1.2f).BorderColor(StampRedHex).Background(Colors.White).Padding(8).Column(stampBox =>
                {
                    stampBox.Spacing(2.5f);
                    stampBox.Item().AlignCenter().Text("CHỮ KÝ SỐ HỢP LỆ").Bold().FontSize(8.5f).FontColor("#16A34A");
                    stampBox.Item().AlignCenter().Text($"Ký bởi: {FormatShortOrganizationName(snapshot.OrganizationName).ToUpperInvariant()}").Bold().FontSize(8.5f).FontColor("#991B1B");
                    stampBox.Item().AlignCenter().Text($"Ngày ký: {request.SignedAtVn:HH:mm:ss dd/MM/yyyy}").FontSize(8).FontColor(InkHex);
                    stampBox.Item().AlignCenter().Text($"Serial: {request.CertificateSerialNumber}").FontSize(7.5f).FontColor(MutedHex);
                });
                partyASign.Item().PaddingTop(6).AlignCenter().Text(snapshot.RepresentativeName).Bold().FontSize(11.2f);
            });

            signRow.RelativeItem().Column(partyBSign =>
            {
                partyBSign.Spacing(3);
                partyBSign.Item().AlignCenter().Text("ĐẠI DIỆN BÊN B").Bold().FontSize(11.2f);
                partyBSign.Item().AlignCenter().Text("(Ký và ghi rõ họ tên)").Italic().FontSize(9.8f);
                partyBSign.Item().PaddingTop(6).Height(72).AlignCenter().AlignMiddle().Image(request.CustomerSignaturePngBytes).FitArea();
                partyBSign.Item().AlignCenter().Text(snapshot.MemberFullName).Bold().FontSize(11.2f);
                partyBSign.Item().AlignCenter().Text($"Xác thực OTP lúc {request.OtpVerifiedAtVn:HH:mm:ss dd/MM/yyyy}").Italic().FontSize(8.5f).FontColor(MutedHex);
            });
        });
    }

    public static void RenderThreeColumnSignatures(
        ColumnDescriptor signatureSection,
        ElectronicContractPdfRenderRequest request,
        ElectronicContractSnapshot snapshot)
    {
        signatureSection.Item().Row(signRow =>
        {
            signRow.Spacing(14);
            signRow.RelativeItem().Column(partyASign =>
            {
                partyASign.Spacing(2.5f);
                partyASign.Item().AlignCenter().Text("ĐẠI DIỆN BÊN A").Bold().FontSize(10f);
                partyASign.Item().AlignCenter().Text("(Ký số và đóng dấu)").Italic().FontSize(9f);
                partyASign.Item().PaddingTop(5).Border(1.1f).BorderColor(StampRedHex).Background(Colors.White).Padding(6).Column(stampBox =>
                {
                    stampBox.Spacing(2f);
                    stampBox.Item().AlignCenter().Text("CHỮ KÝ SỐ HỢP LỆ").Bold().FontSize(7.5f).FontColor("#16A34A");
                    stampBox.Item().AlignCenter().Text($"Ký bởi: {FormatShortOrganizationName(snapshot.OrganizationName).ToUpperInvariant()}").Bold().FontSize(7.5f).FontColor("#991B1B");
                    stampBox.Item().AlignCenter().Text($"Ngày ký: {request.SignedAtVn:HH:mm dd/MM/yyyy}").FontSize(7.2f).FontColor(InkHex);
                    stampBox.Item().AlignCenter().Text($"Serial: {request.CertificateSerialNumber}").FontSize(6.8f).FontColor(MutedHex);
                });
                partyASign.Item().PaddingTop(5).AlignCenter().Text(snapshot.RepresentativeName).Bold().FontSize(10f);
            });

            signRow.RelativeItem().Column(partyBSign =>
            {
                partyBSign.Spacing(2.5f);
                partyBSign.Item().AlignCenter().Text("BÊN B (CHUYỂN NHƯỢNG)").Bold().FontSize(10f);
                partyBSign.Item().AlignCenter().Text("(Ký và ghi rõ họ tên)").Italic().FontSize(9f);
                partyBSign.Item().PaddingTop(5).Height(64).AlignCenter().AlignMiddle().Image(request.CustomerSignaturePngBytes).FitArea();
                partyBSign.Item().AlignCenter().Text(snapshot.MemberFullName).Bold().FontSize(10f);
                partyBSign.Item().AlignCenter().Text($"OTP: {request.OtpVerifiedAtVn:HH:mm dd/MM/yyyy}").Italic().FontSize(7.8f).FontColor(MutedHex);
            });

            signRow.RelativeItem().Column(partyCSign =>
            {
                partyCSign.Spacing(2.5f);
                partyCSign.Item().AlignCenter().Text("BÊN C (NHẬN CHUYỂN)").Bold().FontSize(10f);
                partyCSign.Item().AlignCenter().Text("(Ký và ghi rõ họ tên)").Italic().FontSize(9f);
                if (request.SecondaryCustomerSignaturePngBytes is { Length: > 0 })
                    partyCSign.Item().PaddingTop(5).Height(64).AlignCenter().AlignMiddle().Image(request.SecondaryCustomerSignaturePngBytes).FitArea();
                else
                    partyCSign.Item().PaddingTop(5).Height(64).AlignCenter().AlignMiddle().Text("—").FontSize(10f).FontColor(MutedHex);
                partyCSign.Item().AlignCenter().Text(snapshot.SecondaryMemberFullName ?? string.Empty).Bold().FontSize(10f);
                if (request.SecondaryOtpVerifiedAtVn.HasValue)
                    partyCSign.Item().AlignCenter().Text($"OTP: {request.SecondaryOtpVerifiedAtVn.Value:HH:mm dd/MM/yyyy}").Italic().FontSize(7.8f).FontColor(MutedHex);
            });
        });
    }

    private static void RenderCompactFieldRow(ColumnDescriptor parentColumn, string label, string? value, bool isBold)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        parentColumn.Item().Row(row =>
        {
            row.ConstantItem(66).Text(label).FontSize(9.8f).FontColor(MutedHex);
            row.ConstantItem(6).Text(":").FontSize(9.8f).FontColor(MutedHex);
            var textSpan = row.RelativeItem().Text(value.Trim()).FontSize(9.8f);
            if (isBold) textSpan.Bold();
        });
    }

    private static string FormatShortOrganizationName(string rawName) =>
        string.IsNullOrWhiteSpace(rawName) || rawName.Length > 30
            ? "Công ty TNHH GymX"
            : rawName.Trim();
}
