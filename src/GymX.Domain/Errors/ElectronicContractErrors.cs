using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class ElectronicContractErrors
{
    public static readonly Error NotFound =
        Error.NotFound("ElectronicContract.NotFound", "Không tìm thấy hợp đồng điện tử.");

    public static readonly Error InvalidSigningToken =
        Error.NotFound("ElectronicContract.InvalidSigningToken", "Liên kết ký hợp đồng không hợp lệ hoặc đã bị thay thế.");

    public static readonly Error SigningTokenExpired =
        Error.Validation("ElectronicContract.SigningTokenExpired", "Liên kết ký hợp đồng đã hết hạn. Vui lòng yêu cầu lễ tân gửi lại liên kết mới.");

    public static readonly Error ContractCancelled =
        Error.Conflict("ElectronicContract.Cancelled", "Hợp đồng điện tử này đã bị hủy và không thể ký.");

    public static readonly Error MemberEmailRequired =
        Error.Validation("ElectronicContract.MemberEmailRequired", "Hội viên chưa có địa chỉ Email để gửi liên kết ký và mã OTP xác thực.");

    public static readonly Error TermsAgreementRequired =
        Error.Validation("ElectronicContract.TermsAgreementRequired", "Vui lòng xác nhận đồng ý với toàn bộ điều khoản hợp đồng trước khi ký.");

    public static readonly Error InvalidSignatureImage =
        Error.Validation("ElectronicContract.InvalidSignatureImage", "Ảnh chữ ký tay không hợp lệ hoặc vượt quá dung lượng cho phép.");

    public static readonly Error OtpCooldownActive =
        Error.Validation("ElectronicContract.OtpCooldownActive", "Vui lòng đợi ít nhất 60 giây trước khi yêu cầu gửi lại mã OTP.");

    public static readonly Error ResendSigningLinkCooldownActive =
        Error.Validation("ElectronicContract.ResendSigningLinkCooldownActive", "Vui lòng đợi ít nhất 60 giây trước khi gửi lại liên kết ký hợp đồng.");

    public static readonly Error OtpNotFoundOrExpired =
        Error.Validation("ElectronicContract.OtpNotFoundOrExpired", "Mã OTP không tồn tại hoặc đã hết hạn. Vui lòng yêu cầu mã mới.");

    public static readonly Error OtpInvalid =
        Error.Validation("ElectronicContract.OtpInvalid", "Mã OTP không chính xác. Vui lòng kiểm tra lại.");

    public static readonly Error OtpMaxAttemptsExceeded =
        Error.Validation("ElectronicContract.OtpMaxAttemptsExceeded", "Bạn đã nhập sai mã OTP quá 5 lần. Mã hiện tại đã bị hủy, vui lòng yêu cầu mã OTP mới.");

    public static readonly Error SignatureRequiredBeforePayment =
        Error.Conflict("ElectronicContract.SignatureRequiredBeforePayment", "Hội viên cần hoàn tất ký hợp đồng điện tử trước khi tiến hành thanh toán.");

    public static readonly Error ContractLockedAfterSigning =
        Error.Conflict("ElectronicContract.ContractLockedAfterSigning", "Hợp đồng đã được ký số xác nhận nên không thể chỉnh sửa thông tin tài chính hoặc điều khoản gốc.");

    public static readonly Error CannotResendForSignedContract =
        Error.Conflict("ElectronicContract.CannotResendForSignedContract", "Hợp đồng này đã được ký số hoàn tất, không thể cấp lại liên kết ký.");

    public static readonly Error CannotResendForCancelledPackage =
        Error.Conflict("ElectronicContract.CannotResendForCancelledPackage", "Gói tập đã bị hủy hoặc hết hạn nên không thể cấp lại liên kết ký.");

    public static readonly Error SignedPdfNotAvailable =
        Error.NotFound("ElectronicContract.SignedPdfNotAvailable", "Tệp PDF hợp đồng đã ký số chưa sẵn sàng.");

    public static readonly Error InvalidPdfFile =
        Error.Validation("ElectronicContract.InvalidPdfFile", "Tệp tải lên phải là định dạng PDF hợp lệ và dung lượng tối đa 15MB.");

    public static readonly Error EmailDeliveryFailed =
        Error.Failure("ElectronicContract.EmailDeliveryFailed", "Không thể gửi Email xác thực tới hội viên. Vui lòng kiểm tra cấu hình SMTP hoặc thử lại.");

    public static readonly Error SecondaryMemberEmailRequired =
        Error.Validation("ElectronicContract.SecondaryMemberEmailRequired", "Hội viên nhận chuyển nhượng chưa có địa chỉ Email để gửi liên kết ký và mã OTP xác thực.");

    public static readonly Error SignerAlreadySigned =
        Error.Conflict("ElectronicContract.SignerAlreadySigned", "Bên này đã hoàn tất ký xác nhận, không thể cấp lại liên kết ký.");

    public static readonly Error InvalidDocumentType =
        Error.Validation("ElectronicContract.InvalidDocumentType", "Loại chứng từ điện tử không hợp lệ.");

    public static readonly Error PendingRenewalTicketExists =
        Error.Conflict("ElectronicContract.PendingRenewalTicketExists", "Hợp đồng đang có phiếu gia hạn chờ ký hoặc chờ thanh toán. Vui lòng hoàn tất hoặc hủy phiếu cũ trước.");

    public static readonly Error PendingTransferTicketExists =
        Error.Conflict("ElectronicContract.PendingTransferTicketExists", "Hợp đồng đang có phiếu sang nhượng chờ ký hoặc chờ thanh toán. Vui lòng hoàn tất hoặc hủy phiếu cũ trước.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("ElectronicContract.ConcurrencyConflict", "Hợp đồng đang được cập nhật đồng thời. Vui lòng thử lại trong giây lát.");
}
