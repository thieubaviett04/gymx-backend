using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace GymX.Api.Hubs;

/// <summary>
/// PaymentHub — kết nối realtime giữa Backend với màn hình Admin và Tablet khách hàng.
/// </summary>
public class PaymentHub : Hub
{
    public const string AdminPaymentsGroup = "admin-payments";
    public const string CustomerDisplayGroup = "customer-display";

    public async Task JoinContractGroup(string memberPackageId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"contract-{memberPackageId}");
    }

    public async Task LeaveContractGroup(string memberPackageId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"contract-{memberPackageId}");
    }

    public async Task JoinCustomerDisplayGroup()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, CustomerDisplayGroup);
    }

    public async Task LeaveCustomerDisplayGroup()
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, CustomerDisplayGroup);
    }

    /// <summary>
    /// Client gọi hàm này để đăng ký nhận sự kiện của một đơn hàng cụ thể.
    /// </summary>
    public async Task JoinOrderGroup(string orderCode)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"order-{orderCode}");
    }

    /// <summary>
    /// Client gọi hàm này để rời khỏi group khi đóng màn hình thanh toán.
    /// </summary>
    public async Task LeaveOrderGroup(string orderCode)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"order-{orderCode}");
    }

    /// <summary>
    /// Màn hình quản trị (Admin / Lễ tân) tham gia nhóm nhận thông báo thanh toán QR toàn cục.
    /// </summary>
    [Authorize]
    public async Task JoinAdminPaymentsGroup()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, AdminPaymentsGroup);
    }

    [Authorize]
    public async Task LeaveAdminPaymentsGroup()
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, AdminPaymentsGroup);
    }
}
