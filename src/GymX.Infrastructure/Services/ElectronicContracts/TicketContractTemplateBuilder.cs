using System.Globalization;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Domain.Constants.Contracts;
using GymX.Infrastructure.Options;

namespace GymX.Infrastructure.Services.ElectronicContracts;

internal static class TicketContractTemplateBuilder
{
    private static readonly CultureInfo VietnamCulture = new("vi-VN");

    private static readonly IReadOnlyList<string> StandardLegalBases =
    [
        "Căn cứ Bộ luật Dân sự số 91/2015/QH13 ngày 24 tháng 11 năm 2015;",
        "Căn cứ Luật Giao dịch điện tử số 20/2023/QH15 ngày 22 tháng 06 năm 2023;",
        "Căn cứ Quy chế hoạt động, Nội quy vận hành và Chính sách Hội viên của Hệ thống GymX;",
        "Căn cứ nhu cầu và sự thỏa thuận tự nguyện của hai bên."
    ];

    private static readonly IReadOnlyList<string> TransferLegalBases =
    [
        "Căn cứ Bộ luật Dân sự số 91/2015/QH13 ngày 24 tháng 11 năm 2015;",
        "Căn cứ Luật Giao dịch điện tử số 20/2023/QH15 ngày 22 tháng 06 năm 2023;",
        "Căn cứ Quy chế hoạt động, Nội quy vận hành và Chính sách Chuyển nhượng Hội viên của Hệ thống GymX;",
        "Căn cứ nhu cầu và sự thỏa thuận tự nguyện của các bên."
    ];

    public static ElectronicContractSnapshot BuildRenewalSnapshot(
        DigitalSigningOptions options,
        string ticketCode,
        string originalContractNumber,
        int renewalNumber,
        DateOnly extensionDate,
        string memberCode,
        string memberFullName,
        string memberEmail,
        string? memberPhone,
        string? memberNationalId,
        string? memberAddress,
        string? memberHealthNote,
        string? memberDateOfBirth,
        string? memberGender,
        string packageName,
        string packageCode,
        bool isPtPackage,
        string? trainerName,
        DateOnly previousStartDate,
        DateOnly previousEndDate,
        DateOnly newStartDate,
        DateOnly newEndDate,
        int addedMonths,
        int addedDays,
        int addedSessions,
        decimal basePrice,
        decimal discountPercent,
        decimal discountAmount,
        decimal preVatAmount,
        bool applyVat,
        decimal vatPercent,
        decimal vatAmount,
        decimal finalTotalAmount,
        string? note)
    {
        var amountInWords = VietnameseNumberToWordsConverter.ConvertCurrencyToWords(finalTotalAmount);
        var formattedPrevStart = previousStartDate.ToString("dd/MM/yyyy");
        var formattedPrevEnd = previousEndDate.ToString("dd/MM/yyyy");
        var formattedNewStart = newStartDate.ToString("dd/MM/yyyy");
        var formattedNewEnd = newEndDate.ToString("dd/MM/yyyy");
        var formattedExtDate = extensionDate.ToString("dd/MM/yyyy");

        var renewalParts = new List<string>();
        if (addedMonths > 0) renewalParts.Add($"{addedMonths} tháng");
        if (addedDays > 0) renewalParts.Add($"{addedDays} ngày");
        if (addedSessions > 0) renewalParts.Add($"{addedSessions} buổi tập kèm PT");
        var renewalSummary = renewalParts.Count > 0 ? string.Join(", ", renewalParts) : "gia hạn thời hạn gói tập";

        var formattedPrice = string.Format(VietnamCulture, "{0:N0}", finalTotalAmount);
        var formattedBasePrice = string.Format(VietnamCulture, "{0:N0}", basePrice);
        var vatSuffix = applyVat ? $" (đã bao gồm thuế giá trị gia tăng {vatPercent:0.##}%)." : ".";
        var discountPart = discountAmount > 0 || discountPercent > 0
            ? $" (giá niêm yết {formattedBasePrice} VNĐ, đã áp dụng ưu đãi giảm trừ)."
            : string.Empty;
        var ptLine = isPtPackage
            ? $"\nd) Quy định tập cùng Huấn luyện viên cá nhân: Số buổi gia hạn cộng dồn vào quỹ buổi tập của Hợp đồng gốc{(!string.IsNullOrWhiteSpace(trainerName) ? $", Huấn luyện viên phụ trách: {trainerName.Trim()}" : string.Empty)}."
            : string.Empty;
        var paymentLine = finalTotalAmount > 0
            ? "b) Phương thức thanh toán: Bên B thanh toán bằng chuyển khoản mã QR hoặc tiền mặt tại quầy lễ tân ngay sau khi hoàn tất ký Phụ lục. Thời hạn gia hạn được hệ thống ghi nhận sau khi hoàn tất nghĩa vụ thanh toán."
            : "b) Phương thức thanh toán: Phụ lục gia hạn miễn phí (0 VNĐ), có hiệu lực ngay sau khi hai bên hoàn tất ký điện tử.";

        var clauses = new List<ElectronicContractClauseItem>
        {
            new(
                "ĐIỀU 1. THÔNG TIN HỢP ĐỒNG GỐC VÀ NỘI DUNG GIA HẠN",
                $"a) Hợp đồng gốc được gia hạn: Hợp đồng Hội viên số {originalContractNumber.Trim()}, gói dịch vụ {packageName.Trim()} (mã gói {packageCode.Trim()}), lần gia hạn thứ {renewalNumber:00}.\n" +
                $"b) Nội dung gia hạn: Hai bên thống nhất gia hạn thêm {renewalSummary}, áp dụng kể từ ngày {formattedExtDate}.\n" +
                $"c) Thời hạn hiệu lực sau gia hạn: Thời hạn cũ từ ngày {formattedPrevStart} đến hết ngày {formattedPrevEnd}; thời hạn mới sau gia hạn đến hết ngày {formattedNewEnd}.{ptLine}"),
            new(
                "ĐIỀU 2. PHÍ GIA HẠN VÀ PHƯƠNG THỨC THANH TOÁN",
                $"a) Phí gia hạn dịch vụ: {formattedPrice} VNĐ (Bằng chữ: {amountInWords}){vatSuffix}{discountPart}\n" +
                $"{paymentLine}\n" +
                "c) Chính sách hoàn hủy: Phí gia hạn không hoàn lại sau khi Bên B đã thanh toán và Phụ lục có hiệu lực, trừ trường hợp Bên A không thể cung cấp dịch vụ theo cam kết do lỗi vận hành từ phía Bên A."),
            new(
                "ĐIỀU 3. HIỆU LỰC PHỤ LỤC VÀ GIÁ TRỊ PHÁP LÝ ĐIỆN TỬ",
                $"a) Tính gắn kết với Hợp đồng gốc: Phụ lục này là bộ phận không tách rời của Hợp đồng Hội viên số {originalContractNumber.Trim()}. Toàn bộ các điều khoản về quyền lợi, nội quy phòng tập, bảo mật sinh trắc học và trách nhiệm sức khỏe trong Hợp đồng gốc tiếp tục giữ nguyên hiệu lực.\n" +
                "b) Giá trị pháp lý điện tử: Phụ lục được giao kết dưới dạng thông điệp dữ liệu điện tử theo Luật Giao dịch điện tử số 20/2023/QH15, xác thực qua liên kết bảo mật Email và chữ ký điện tử của Bên B cùng chữ ký số X.509 của Bên A.\n" +
                "c) Lưu trữ và đối chứng: Bản PDF chính thức có dấu chữ ký số được gửi tự động về Email của Bên B để hai bên lưu trữ và tra cứu tính nguyên vẹn bất cứ lúc nào.")
        };

        var legalBases = new List<string>(StandardLegalBases)
        {
            $"Căn cứ Hợp đồng Hội viên phòng tập GymX số {originalContractNumber.Trim()} đã ký kết giữa hai bên."
        };

        return new ElectronicContractSnapshot(
            TemplateVersion: ElectronicContractDefaults.CurrentTemplateVersion,
            DocumentType: ElectronicContractDocumentType.Renewal,
            ContractNumber: ticketCode.Trim(),
            ContractDate: formattedExtDate,
            OrganizationName: options.OrganizationName,
            OrganizationAddress: options.OrganizationAddress,
            OrganizationHotline: options.OrganizationHotline,
            OrganizationEmail: options.OrganizationEmail,
            RepresentativeName: options.RepresentativeName,
            RepresentativeTitle: options.RepresentativeTitle,
            MemberCode: memberCode.Trim(),
            MemberFullName: memberFullName.Trim(),
            MemberEmail: memberEmail.Trim(),
            MemberPhone: TrimOrNull(memberPhone),
            MemberNationalId: TrimOrNull(memberNationalId),
            MemberAddress: TrimOrNull(memberAddress),
            MemberHealthNote: TrimOrNull(memberHealthNote),
            PackageName: packageName.Trim(),
            PackageCode: packageCode.Trim(),
            IsPtPackage: isPtPackage,
            TrainerName: TrimOrNull(trainerName),
            StartDate: formattedNewStart,
            EndDate: formattedNewEnd,
            TotalSessions: addedSessions > 0 ? addedSessions : null,
            BonusMonths: 0,
            BonusDays: 0,
            BonusSessions: 0,
            BasePrice: basePrice,
            DiscountPercent: discountPercent,
            DiscountAmount: discountAmount,
            EffectivePrice: preVatAmount,
            ApplyVat: applyVat,
            VatPercent: vatPercent,
            VatAmount: vatAmount,
            FinalTotalAmount: finalTotalAmount,
            PromotionName: null,
            CouponCode: null,
            AdditionalTerms: TrimOrNull(note),
            Clauses: clauses,
            OrganizationTaxCode: options.OrganizationTaxCode,
            OrganizationWebsite: options.OrganizationWebsite,
            MemberDateOfBirth: TrimOrNull(memberDateOfBirth),
            MemberGender: TrimOrNull(memberGender),
            FinalTotalAmountInWords: amountInWords,
            LegalBases: legalBases,
            OriginalContractNumber: originalContractNumber.Trim(),
            RenewalNumber: renewalNumber,
            PreviousStartDate: formattedPrevStart,
            PreviousEndDate: formattedPrevEnd,
            AddedMonths: addedMonths,
            AddedDays: addedDays,
            AddedSessions: addedSessions,
            ExtensionDate: formattedExtDate);
    }

    public static ElectronicContractSnapshot BuildTransferSnapshot(
        DigitalSigningOptions options,
        string ticketCode,
        string sourceContractNumber,
        string newContractNumber,
        DateOnly transferDate,
        string sourceMemberCode,
        string sourceMemberFullName,
        string sourceMemberEmail,
        string? sourceMemberPhone,
        string? sourceMemberNationalId,
        string? sourceMemberAddress,
        string? sourceMemberHealthNote,
        string targetMemberCode,
        string targetMemberFullName,
        string targetMemberEmail,
        string? targetMemberPhone,
        string? targetMemberNationalId,
        string? targetMemberAddress,
        string? targetMemberHealthNote,
        string packageName,
        string packageCode,
        bool isPtPackage,
        string? sourceTrainerName,
        string? targetTrainerName,
        DateOnly newStartDate,
        DateOnly newEndDate,
        int remainingDays,
        int? remainingSessions,
        decimal transferFee,
        decimal trainerUpgradeFee,
        decimal transferredDebtAmount,
        string feePayer,
        bool applyVat,
        decimal vatPercent,
        decimal vatAmount,
        decimal finalTotalAmount,
        string? note)
    {
        var amountInWords = VietnameseNumberToWordsConverter.ConvertCurrencyToWords(finalTotalAmount);
        var formattedTransferDate = transferDate.ToString("dd/MM/yyyy");
        var formattedNewStart = newStartDate.ToString("dd/MM/yyyy");
        var formattedNewEnd = newEndDate.ToString("dd/MM/yyyy");
        var formattedTotal = string.Format(VietnamCulture, "{0:N0}", finalTotalAmount);
        var formattedTransferFee = string.Format(VietnamCulture, "{0:N0}", transferFee);
        var formattedUpgradeFee = string.Format(VietnamCulture, "{0:N0}", trainerUpgradeFee);
        var formattedDebt = string.Format(VietnamCulture, "{0:N0}", transferredDebtAmount);

        var payerLabel = string.Equals(feePayer, TransferFeePayer.Sender, StringComparison.OrdinalIgnoreCase)
            ? "Bên A (Bên chuyển nhượng)"
            : "Bên B (Bên nhận chuyển nhượng)";
        var entitlementDetail = isPtPackage && remainingSessions.HasValue
            ? $"{remainingDays} ngày hiệu lực và {remainingSessions.Value} buổi tập kèm Huấn luyện viên cá nhân"
            : $"{remainingDays} ngày hiệu lực còn lại";
        var trainerLine = isPtPackage && !string.IsNullOrWhiteSpace(targetTrainerName)
            ? $"\nd) Huấn luyện viên phụ trách mới: {targetTrainerName.Trim()}{(!string.IsNullOrWhiteSpace(sourceTrainerName) && !string.Equals(sourceTrainerName, targetTrainerName, StringComparison.OrdinalIgnoreCase) ? $" (chuyển đổi từ huấn luyện viên {sourceTrainerName.Trim()})" : string.Empty)}."
            : string.Empty;
        var feeBreakdown = trainerUpgradeFee > 0
            ? $", bao gồm phí thủ tục chuyển nhượng {formattedTransferFee} VNĐ và phụ thu chênh lệch nâng hạng Huấn luyện viên {formattedUpgradeFee} VNĐ"
            : string.Empty;
        var vatSuffix = applyVat ? $" (đã bao gồm thuế VAT {vatPercent:0.##}%)" : string.Empty;
        var debtLine = transferredDebtAmount > 0
            ? $"d) Công nợ chuyển giao: Bên B xác nhận kế thừa và chịu trách nhiệm thanh toán khoản công nợ còn lại của Hợp đồng gốc là {formattedDebt} VNĐ theo thỏa thuận giữa các bên."
            : "d) Công nợ chuyển giao: Hợp đồng gốc không còn công nợ chuyển giao (0 VNĐ).";
        var paymentLine = finalTotalAmount > 0
            ? $"b) Bên thanh toán phí thủ tục: {payerLabel} có trách nhiệm thanh toán đầy đủ khoản phí trên cho Công ty TNHH GymX qua mã QR hoặc tiền mặt tại quầy lễ tân sau khi cả Bên A và Bên B hoàn tất ký điện tử."
            : "b) Thanh toán phí thủ tục: Giao dịch chuyển nhượng miễn phí (0 VNĐ), có hiệu lực và cấp Hợp đồng mới cho Bên B ngay sau khi cả Bên A và Bên B hoàn tất ký điện tử.";
        const string privateSettlementLine =
            "c) Giá trị còn lại của gói tập: Mọi thỏa thuận và việc thanh toán giá trị còn lại của Hợp đồng gốc do Bên A và Bên B tự giải quyết trực tiếp với nhau; GymX không thu hộ, không can thiệp và không chịu trách nhiệm đối với các tranh chấp tài chính phát sinh giữa hai bên.";

        var clauses = new List<ElectronicContractClauseItem>
        {
            new(
                "ĐIỀU 1. NỘI DUNG VÀ QUYỀN LỢI CHUYỂN NHƯỢNG",
                $"a) Hợp đồng chuyển nhượng: Bên A tự nguyện chuyển nhượng toàn bộ quyền lợi còn lại của Hợp đồng Hội viên số {sourceContractNumber.Trim()}, gói dịch vụ {packageName.Trim()} (mã gói {packageCode.Trim()}) cho Bên B.\n" +
                $"b) Quyền lợi chuyển giao: Gồm {entitlementDetail}.\n" +
                $"c) Hợp đồng mới cấp cho Bên B: Số {newContractNumber.Trim()}, thời hạn sử dụng từ ngày {formattedNewStart} đến hết ngày {formattedNewEnd}.{trainerLine}"),
            new(
                "ĐIỀU 2. PHÍ THỦ TỤC CHUYỂN NHƯỢNG VÀ CÔNG NỢ CHUYỂN GIAO",
                $"a) Phí thủ tục chuyển nhượng nộp cho GymX: {formattedTotal} VNĐ (Bằng chữ: {amountInWords}){vatSuffix}{feeBreakdown}.\n{paymentLine}\n{privateSettlementLine}\n{debtLine}"),
            new(
                "ĐIỀU 3. QUYỀN, NGHĨA VỤ VÀ CAM KẾT CỦA CÁC BÊN",
                $"a) Cam kết của Bên A (Bên chuyển nhượng): Xác nhận việc chuyển nhượng là hoàn toàn tự nguyện; chấm dứt toàn bộ quyền ra vào tập luyện và quyền lợi liên quan tới Hợp đồng số {sourceContractNumber.Trim()} kể từ thời điểm giao dịch chuyển nhượng hoàn tất; cam kết không khiếu nại ngược đối với GymX sau khi hoàn tất bàn giao.\n" +
                "b) Cam kết của Bên B (Bên nhận chuyển nhượng): Kế thừa đầy đủ quyền lợi của gói tập theo Hợp đồng mới; thực hiện đăng ký nhận diện khuôn mặt tại quầy lễ tân; chấp hành nghiêm nội quy phòng tập, tự bảo quản tài sản cá nhân và tự chịu trách nhiệm về tình trạng sức khỏe trong quá trình tập luyện.\n" +
                "c) Trách nhiệm xác nhận của GymX: Hủy hiệu lực quyền truy cập của Bên A trên Hợp đồng cũ, kích hoạt Hợp đồng mới cho Bên B đúng thời hạn và đảm bảo đầy đủ tiện ích, thiết bị tập luyện theo cam kết của gói dịch vụ."),
            new(
                "ĐIỀU 4. HIỆU LỰC VÀ GIÁ TRỊ PHÁP LÝ CỦA BIÊN BẢN ĐIỆN TỬ",
                "a) Điều kiện có hiệu lực: Biên bản có giá trị pháp lý theo Luật Giao dịch điện tử số 20/2023/QH15 ngay khi có đầy đủ chữ ký điện tử xác thực qua liên kết bảo mật Email của cả Bên A và Bên B, cùng chữ ký số X.509 niêm phong toàn vẹn của Công ty TNHH GymX.\n" +
                "b) Lưu trữ và đối chứng: Ngay khi hai hội viên hoàn tất ký xác nhận, bản PDF chính thức đã đóng dấu chữ ký số X.509 sẽ được gửi tự động về địa chỉ Email của cả Bên A và Bên B để lưu trữ và tra cứu đối chứng.")
        };

        var legalBases = new List<string>(TransferLegalBases)
        {
            $"Căn cứ Hợp đồng Hội viên số {sourceContractNumber.Trim()} đang hiệu lực tại Hệ thống phòng tập GymX."
        };

        return new ElectronicContractSnapshot(
            TemplateVersion: ElectronicContractDefaults.CurrentTemplateVersion,
            DocumentType: ElectronicContractDocumentType.Transfer,
            ContractNumber: ticketCode.Trim(),
            ContractDate: formattedTransferDate,
            OrganizationName: options.OrganizationName,
            OrganizationAddress: options.OrganizationAddress,
            OrganizationHotline: options.OrganizationHotline,
            OrganizationEmail: options.OrganizationEmail,
            RepresentativeName: options.RepresentativeName,
            RepresentativeTitle: options.RepresentativeTitle,
            MemberCode: sourceMemberCode.Trim(),
            MemberFullName: sourceMemberFullName.Trim(),
            MemberEmail: sourceMemberEmail.Trim(),
            MemberPhone: TrimOrNull(sourceMemberPhone),
            MemberNationalId: TrimOrNull(sourceMemberNationalId),
            MemberAddress: TrimOrNull(sourceMemberAddress),
            MemberHealthNote: TrimOrNull(sourceMemberHealthNote),
            PackageName: packageName.Trim(),
            PackageCode: packageCode.Trim(),
            IsPtPackage: isPtPackage,
            TrainerName: TrimOrNull(targetTrainerName ?? sourceTrainerName),
            StartDate: formattedNewStart,
            EndDate: formattedNewEnd,
            TotalSessions: remainingSessions,
            BonusMonths: 0,
            BonusDays: 0,
            BonusSessions: 0,
            BasePrice: transferFee + trainerUpgradeFee,
            DiscountPercent: 0m,
            DiscountAmount: 0m,
            EffectivePrice: Math.Max(0m, finalTotalAmount - vatAmount),
            ApplyVat: applyVat,
            VatPercent: vatPercent,
            VatAmount: vatAmount,
            FinalTotalAmount: finalTotalAmount,
            PromotionName: null,
            CouponCode: null,
            AdditionalTerms: TrimOrNull(note),
            Clauses: clauses,
            OrganizationTaxCode: options.OrganizationTaxCode,
            OrganizationWebsite: options.OrganizationWebsite,
            FinalTotalAmountInWords: amountInWords,
            LegalBases: legalBases,
            OriginalContractNumber: sourceContractNumber.Trim(),
            NewContractNumber: newContractNumber.Trim(),
            TransferDate: formattedTransferDate,
            RemainingDays: remainingDays,
            RemainingSessions: remainingSessions,
            TransferFee: transferFee,
            TrainerUpgradeFee: trainerUpgradeFee,
            TransferredDebtAmount: transferredDebtAmount,
            FeePayer: feePayer,
            SourceTrainerName: TrimOrNull(sourceTrainerName),
            TargetTrainerName: TrimOrNull(targetTrainerName),
            SecondaryMemberCode: targetMemberCode.Trim(),
            SecondaryMemberFullName: targetMemberFullName.Trim(),
            SecondaryMemberEmail: targetMemberEmail.Trim(),
            SecondaryMemberPhone: TrimOrNull(targetMemberPhone),
            SecondaryMemberNationalId: TrimOrNull(targetMemberNationalId),
            SecondaryMemberAddress: TrimOrNull(targetMemberAddress),
            SecondaryMemberHealthNote: TrimOrNull(targetMemberHealthNote));
    }

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
