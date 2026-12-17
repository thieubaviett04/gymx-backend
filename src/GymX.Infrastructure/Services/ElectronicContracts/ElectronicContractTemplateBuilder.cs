using System.Globalization;
using System.Text.Json;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Domain.Constants.Contracts;
using GymX.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed class ElectronicContractTemplateBuilder(IOptions<DigitalSigningOptions> options)
    : IElectronicContractTemplateBuilder
{
    private static readonly CultureInfo VietnamCulture = new("vi-VN");
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private static readonly IReadOnlyList<string> StandardLegalBases =
    [
        "Căn cứ Bộ luật Dân sự số 91/2015/QH13 ngày 24 tháng 11 năm 2015;",
        "Căn cứ Luật Giao dịch điện tử số 20/2023/QH15 ngày 22 tháng 06 năm 2023;",
        "Căn cứ Quy chế hoạt động, Nội quy vận hành và Chính sách Hội viên của Hệ thống GymX;",
        "Căn cứ nhu cầu và sự thỏa thuận tự nguyện của hai bên."
    ];

    private readonly DigitalSigningOptions _options = options.Value;

    public ElectronicContractSnapshot BuildRegistrationSnapshot(
        string contractNumber,
        DateOnly contractDate,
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
        DateOnly startDate,
        DateOnly endDate,
        int? totalSessions,
        int bonusMonths,
        int bonusDays,
        int bonusSessions,
        decimal basePrice,
        decimal discountPercent,
        decimal discountAmount,
        decimal effectivePrice,
        bool applyVat,
        decimal vatPercent,
        decimal vatAmount,
        decimal finalTotalAmount,
        string? promotionName,
        string? couponCode,
        string? additionalTerms)
    {
        var amountInWords = VietnameseNumberToWordsConverter.ConvertCurrencyToWords(finalTotalAmount);
        var formattedStartDate = startDate.ToString("dd/MM/yyyy");
        var formattedEndDate = endDate.ToString("dd/MM/yyyy");
        var clauses = BuildStandardClauses(
            packageName.Trim(), packageCode.Trim(), isPtPackage, trainerName, totalSessions,
            formattedStartDate, formattedEndDate, bonusMonths, bonusDays, bonusSessions,
            finalTotalAmount, amountInWords, applyVat, vatPercent);

        return new ElectronicContractSnapshot(
            ElectronicContractDefaults.CurrentTemplateVersion, ElectronicContractDocumentType.Registration,
            contractNumber.Trim(), contractDate.ToString("dd/MM/yyyy"), _options.OrganizationName,
            _options.OrganizationAddress, _options.OrganizationHotline, _options.OrganizationEmail,
            _options.RepresentativeName, _options.RepresentativeTitle, memberCode.Trim(), memberFullName.Trim(),
            memberEmail.Trim(), TrimOrNull(memberPhone), TrimOrNull(memberNationalId), TrimOrNull(memberAddress),
            TrimOrNull(memberHealthNote), packageName.Trim(), packageCode.Trim(), isPtPackage, TrimOrNull(trainerName),
            formattedStartDate, formattedEndDate, totalSessions, bonusMonths, bonusDays, bonusSessions,
            basePrice, discountPercent, discountAmount, effectivePrice, applyVat, vatPercent, vatAmount,
            finalTotalAmount, TrimOrNull(promotionName), TrimOrNull(couponCode), TrimOrNull(additionalTerms),
            clauses, _options.OrganizationTaxCode, _options.OrganizationWebsite,
            TrimOrNull(memberDateOfBirth), TrimOrNull(memberGender), amountInWords, StandardLegalBases);
    }

    public ElectronicContractSnapshot BuildRenewalSnapshot(
        string ticketCode, string originalContractNumber, int renewalNumber, DateOnly extensionDate,
        string memberCode, string memberFullName, string memberEmail, string? memberPhone,
        string? memberNationalId, string? memberAddress, string? memberHealthNote,
        string? memberDateOfBirth, string? memberGender, string packageName, string packageCode,
        bool isPtPackage, string? trainerName, DateOnly previousStartDate, DateOnly previousEndDate,
        DateOnly newStartDate, DateOnly newEndDate, int addedMonths, int addedDays, int addedSessions,
        decimal basePrice, decimal discountPercent, decimal discountAmount, decimal preVatAmount,
        bool applyVat, decimal vatPercent, decimal vatAmount, decimal finalTotalAmount, string? note) =>
        TicketContractTemplateBuilder.BuildRenewalSnapshot(
            _options, ticketCode, originalContractNumber, renewalNumber, extensionDate,
            memberCode, memberFullName, memberEmail, memberPhone, memberNationalId, memberAddress,
            memberHealthNote, memberDateOfBirth, memberGender, packageName, packageCode, isPtPackage,
            trainerName, previousStartDate, previousEndDate, newStartDate, newEndDate,
            addedMonths, addedDays, addedSessions, basePrice, discountPercent, discountAmount,
            preVatAmount, applyVat, vatPercent, vatAmount, finalTotalAmount, note);

    public ElectronicContractSnapshot BuildTransferSnapshot(
        string ticketCode, string sourceContractNumber, string newContractNumber, DateOnly transferDate,
        string sourceMemberCode, string sourceMemberFullName, string sourceMemberEmail,
        string? sourceMemberPhone, string? sourceMemberNationalId, string? sourceMemberAddress,
        string? sourceMemberHealthNote, string targetMemberCode, string targetMemberFullName,
        string targetMemberEmail, string? targetMemberPhone, string? targetMemberNationalId,
        string? targetMemberAddress, string? targetMemberHealthNote, string packageName, string packageCode,
        bool isPtPackage, string? sourceTrainerName, string? targetTrainerName,
        DateOnly newStartDate, DateOnly newEndDate, int remainingDays, int? remainingSessions,
        decimal transferFee, decimal trainerUpgradeFee, decimal transferredDebtAmount, string feePayer,
        bool applyVat, decimal vatPercent, decimal vatAmount, decimal finalTotalAmount, string? note) =>
        TicketContractTemplateBuilder.BuildTransferSnapshot(
            _options, ticketCode, sourceContractNumber, newContractNumber, transferDate,
            sourceMemberCode, sourceMemberFullName, sourceMemberEmail, sourceMemberPhone,
            sourceMemberNationalId, sourceMemberAddress, sourceMemberHealthNote,
            targetMemberCode, targetMemberFullName, targetMemberEmail, targetMemberPhone,
            targetMemberNationalId, targetMemberAddress, targetMemberHealthNote, packageName, packageCode,
            isPtPackage, sourceTrainerName, targetTrainerName, newStartDate, newEndDate,
            remainingDays, remainingSessions, transferFee, trainerUpgradeFee, transferredDebtAmount,
            feePayer, applyVat, vatPercent, vatAmount, finalTotalAmount, note);

    public string SerializeSnapshot(ElectronicContractSnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot, SerializerOptions);

    public ElectronicContractSnapshot? DeserializeSnapshot(string snapshotJson) =>
        string.IsNullOrWhiteSpace(snapshotJson)
            ? null
            : JsonSerializer.Deserialize<ElectronicContractSnapshot>(snapshotJson, SerializerOptions);

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static IReadOnlyList<ElectronicContractClauseItem> BuildStandardClauses(
        string packageName, string packageCode, bool isPtPackage, string? trainerName, int? totalSessions,
        string formattedStartDate, string formattedEndDate, int bonusMonths, int bonusDays, int bonusSessions,
        decimal finalTotalAmount, string amountInWords, bool applyVat, decimal vatPercent)
    {
        var packageDescriptor = isPtPackage
            ? $"{packageName} (mã gói {packageCode}), hình thức tập kèm Huấn luyện viên cá nhân 1-1{(totalSessions.HasValue ? $", gồm {totalSessions.Value} buổi tập" : string.Empty)}{(!string.IsNullOrWhiteSpace(trainerName) ? $", Huấn luyện viên phụ trách: {trainerName.Trim()}" : string.Empty)}."
            : $"{packageName} (mã gói {packageCode}).";

        var bonusParts = new List<string>();
        if (bonusMonths > 0) bonusParts.Add($"{bonusMonths} tháng");
        if (bonusDays > 0) bonusParts.Add($"{bonusDays} ngày");
        if (bonusSessions > 0) bonusParts.Add($"{bonusSessions} buổi tập kèm");
        var bonusSuffix = bonusParts.Count > 0 ? $" (đã bao gồm ưu đãi tặng thêm {string.Join(", ", bonusParts)})." : ".";

        var formattedPrice = string.Format(VietnamCulture, "{0:N0}", finalTotalAmount);
        var vatSuffix = applyVat ? $" (đã bao gồm thuế giá trị gia tăng {vatPercent:0.##}%)." : ".";
        var article2ExtraPt = isPtPackage
            ? "\ne) Quy định buổi tập cùng Huấn luyện viên cá nhân: Lịch tập được sắp xếp theo sự thống nhất giữa Bên B và Huấn luyện viên phụ trách. Trường hợp cần thay đổi hoặc hủy buổi tập, Bên B có trách nhiệm thông báo trước tối thiểu 06 giờ để bảo toàn số buổi."
            : string.Empty;

        return
        [
            new(
                "ĐIỀU 1. ĐỐI TƯỢNG VÀ NỘI DUNG HỢP ĐỒNG",
                "a) Đối tượng hợp đồng: Bên A cung cấp dịch vụ tập luyện thể hình và các tiện ích liên quan cho Bên B tại cơ sở Hệ thống phòng tập GymX.\n" +
                "b) Kiểm soát ra vào phòng tập: Bên B thực hiện đăng ký và nhận diện khuôn mặt trực tiếp tại quầy lễ tân khi đến tập, không sử dụng thẻ vật lý. Bên B không được chia sẻ quyền hội viên hoặc đưa người không có gói tập vào khu vực tập luyện. Trường hợp thiết bị nhận diện gặp sự cố, nhân viên lễ tân sẽ hỗ trợ xác nhận thủ công sau khi đối chiếu thông tin.\n" +
                "c) Quyền ra vào tập luyện: Trong thời gian gói tập còn hiệu lực, Bên B được quyền ra vào tập luyện không giới hạn số lượt trong ngày theo khung giờ hoạt động công bố của cơ sở.\n" +
                "d) Tiện ích sử dụng: Bên B được sử dụng trang thiết bị tập luyện, khu vực thay đồ, phòng tắm và các tiện ích công cộng khác thuộc phạm vi gói dịch vụ đã đăng ký."),
            new(
                "ĐIỀU 2. GÓI DỊCH VỤ, THỜI HẠN, BẢO LƯU VÀ CHUYỂN NHƯỢNG",
                $"a) Gói dịch vụ đăng ký: {packageDescriptor}\n" +
                $"b) Thời hạn sử dụng: Tính theo kỳ hạn (quy chuẩn 01 tháng bằng 30 ngày), bắt đầu từ ngày {formattedStartDate} đến hết ngày {formattedEndDate}{bonusSuffix} Hợp đồng tự động hết hiệu lực khi kết thúc thời hạn trừ khi hai bên có thỏa thuận gia hạn.\n" +
                "c) Chính sách bảo lưu: Áp dụng đối với các gói tập có thời hạn từ 03 tháng trở lên; thời gian bảo lưu tối đa từ 30 đến 60 ngày khi có lý do chính đáng như chấn thương, thai sản hoặc đi công tác dài ngày có xác nhận. Bên B cần thông báo và làm thủ tục trước tại quầy lễ tân.\n" +
                "d) Chính sách chuyển nhượng: Bên B được chuyển nhượng Hợp đồng khi thời hạn còn lại từ 30 ngày trở lên cho người nhận chưa phải là hội viên đang có gói hiệu lực tại GymX. Phí hành chính chuyển nhượng từ 100.000đ đến 200.000đ, thực hiện trực tiếp tại quầy lễ tân với sự xác nhận của Bên A.\n" +
                $"đ) Bảo toàn quyền lợi khi thay đổi bảng giá: Trường hợp Bên A điều chỉnh biểu phí hoặc ngừng cung cấp gói tập cũ, toàn bộ quyền lợi, mức phí và thời hạn đã giao kết của Bên B vẫn được giữ nguyên cho đến hết thời hạn Hợp đồng.{article2ExtraPt}"),
            new(
                "ĐIỀU 3. PHÍ DỊCH VỤ VÀ PHƯƠNG THỨC THANH TOÁN",
                $"a) Phí dịch vụ: {formattedPrice} VNĐ (Bằng chữ: {amountInWords}){vatSuffix} Đây là tổng mức phí cuối cùng cho gói dịch vụ đã chọn, không phát sinh chi phí ngoài Hợp đồng.\n" +
                "b) Phương thức thanh toán: Bên B thanh toán bằng chuyển khoản mã QR hoặc tiền mặt trực tiếp tại quầy lễ tân trước khi gói tập được kích hoạt. Bên A có trách nhiệm xuất phiếu thu hoặc hóa đơn hợp lệ ngay sau khi nhận đủ tiền.\n" +
                "c) Chính sách hoàn hủy: Phí dịch vụ không áp dụng hoàn lại sau khi Bên B đã thanh toán và kích hoạt gói tập, trừ trường hợp Bên A không thể cung cấp dịch vụ theo cam kết do lỗi vận hành từ phía Bên A."),
            new(
                "ĐIỀU 4. QUYỀN VÀ NGHĨA VỤ CỦA CÁC BÊN",
                "a) Quyền và nghĩa vụ của Bên A: Cung cấp đầy đủ trang thiết bị và tiện ích đúng theo gói dịch vụ đã ký kết; bảo trì thiết bị định kỳ đảm bảo an toàn; bảo mật thông tin cá nhân và dữ liệu sinh trắc học của Bên B theo quy định pháp luật. Bên A có quyền nhắc nhở, từ chối cung cấp dịch vụ hoặc chấm dứt Hợp đồng nếu Bên B vi phạm nghiêm trọng nội quy phòng tập.\n" +
                "b) Quyền và nghĩa vụ của Bên B: Được sử dụng đầy đủ dịch vụ theo gói đã đăng ký và có quyền góp ý, khiếu nại khi chất lượng dịch vụ không đúng cam kết. Bên B có nghĩa vụ thanh toán đầy đủ, khai báo trung thực tình trạng sức khỏe trước khi tập, tự bảo quản tài sản cá nhân và chấp hành nội quy phòng tập."),
            new(
                "ĐIỀU 5. NỘI QUY PHÒNG TẬP VÀ AN TOÀN TẬP LUYỆN",
                "a) Trang phục và tác phong: Bên B mang giày thể thao sạch chuyên dụng và trang phục thể thao lịch sự khi vào khu vực tập luyện; mang theo khăn cá nhân và lau sạch mồ hôi trên ghế, máy tập sau khi sử dụng.\n" +
                "b) Sử dụng thiết bị và giữ gìn vệ sinh: Sử dụng máy móc đúng hướng dẫn kỹ thuật; không thả tạ mạnh gây hư hại sàn và thiết bị; thu gọn tạ về đúng giá đỡ sau khi tập. Không mang đồ ăn nặng mùi, không hút thuốc và không sử dụng rượu bia hay chất kích thích trong khuôn viên phòng tập.\n" +
                "c) Tài sản cá nhân và sức khỏe: Bên B tự bảo quản tư trang, tài sản cá nhân có giá trị trong thời gian tập luyện; Bên A không chịu trách nhiệm đối với tài sản để quên ngoài khu vực quy định. Bên B tự chịu trách nhiệm về tình trạng sức khỏe cá nhân và cần tham khảo ý kiến bác sĩ hoặc huấn luyện viên nếu có tiền sử tim mạch, huyết áp, xương khớp hoặc đang mang thai."),
            new(
                "ĐIỀU 6. BỒI THƯỜNG THIỆT HẠI VÀ HIỆU LỰC HỢP ĐỒNG",
                "a) Bồi thường thiệt hại: Bên B có trách nhiệm bồi thường chi phí sửa chữa hoặc giá trị thực tế nếu làm hư hỏng trang thiết bị, tài sản của phòng tập do cố ý hoặc sử dụng sai mục đích. Bên A chịu trách nhiệm bồi thường thiệt hại thực tế nếu sự cố phát sinh do lỗi chủ quan trong công tác bảo trì thiết bị.\n" +
                "b) Giá trị pháp lý của Hợp đồng điện tử: Hợp đồng được giao kết dưới dạng thông điệp dữ liệu điện tử theo Luật Giao dịch điện tử số 20/2023/QH15, có giá trị pháp lý như bản giấy. Bên B xác nhận giao kết thông qua liên kết bảo mật gửi về Email cá nhân và chữ ký điện tử; Bên A xác nhận và niêm phong toàn vẹn tài liệu bằng chữ ký số tổ chức.\n" +
                "c) Lưu trữ và đối chứng: Ngay sau khi hoàn tất ký kết, bản PDF chính thức đã được ký số sẽ được gửi tự động về địa chỉ Email của Bên B để hai bên lưu trữ và đối chiếu khi cần thiết.")
        ];
    }
}
