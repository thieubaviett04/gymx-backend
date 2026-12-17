using GymX.Application.Common.Interfaces;
using GymX.Application.Modules.Contracts.Commands.RegisterMemberPackage;
using GymX.Application.Modules.ContractRenewals.Commands.PayRenewalTicket;
using GymX.Application.Modules.ContractRenewals.Commands.RenewMemberPackage;
using GymX.Application.Modules.Contracts.Commands.PayContractTicket;
using GymX.Application.Modules.Payments.Commands.HandleWebhook;
using GymX.Application.Modules.Payments.Commands.ProcessWebhookPayload;
using GymX.Application.Modules.Payments.Queries.GetPaymentStatus;
using GymX.Application.Modules.POS.Commands.CheckoutPos;
using GymX.Application.Modules.POS.DTOs;
using GymX.Application.Tests.Modules.Members;
using GymX.Application.Tests.Modules.POS;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Packages;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;

namespace GymX.Application.Tests.Modules.Payments;

public class PaymentSandboxTests
{
    [Fact]
    public async Task RegisterPackageWithOnlineGateway_ShouldRemainPendingUntilWebhookSuccess()
    {
        var memberRepo = new FakeMemberRepo();
        var memberPackageRepo = new FakeMemberPackageRepo();
        var packageRepo = new FakePackageRepo();
        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var notifier = new RecordingPaymentNotifier();
        var staffUserId = Guid.NewGuid();
        var currentUserService = new FakeCurrentUser { UserId = staffUserId.ToString() };
        var unitOfWork = new FakeUow();

        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV1001", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);
        memberRepo.Members[memberId] = member;

        var packageId = Guid.NewGuid();
        var package = Package.Create("VIP 3M", 1800000m, 3, DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Package).GetProperty("Id")?.SetValue(package, packageId);
        packageRepo.Packages[packageId] = package;

        var registerHandler = new RegisterMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            invoiceRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var startDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var registerResult = await registerHandler.Handle(
            new RegisterMemberPackageCommand(memberId, packageId, startDate, 1800000m, PaymentMethodType.VietQr),
            CancellationToken.None);

        Assert.True(registerResult.IsSuccess);
        Assert.Equal(MemberPackageStatus.PendingPayment, registerResult.Value.Status);
        Assert.NotNull(registerResult.Value.PaymentInfo);
        Assert.Equal(InvoiceStatus.Pending, registerResult.Value.PaymentInfo!.Status);

        var orderCode = registerResult.Value.PaymentInfo.OrderCode;
        var savedPackage = memberPackageRepo.SavedMemberPackages[0];
        var savedInvoice = invoiceRepo.SavedInvoices[0];
        var savedPayment = invoiceRepo.SavedPayments[0];

        Assert.Equal(MemberPackageStatus.PendingPayment, savedPackage.Status);
        Assert.Equal(InvoiceStatus.Pending, savedInvoice.Status);
        Assert.Equal(PaymentTransactionStatus.Pending, savedPayment.Status);
        Assert.Equal(orderCode.ToString(), savedPayment.GatewayTransactionRef);

        var webhookHandler = new HandlePaymentWebhookCommandHandler(
            invoiceRepo,
            memberPackageRepo,
            dayTicketRepo,
            unitOfWork,
            notifier,
            new FakeNotificationService(),
            NullLogger<HandlePaymentWebhookCommandHandler>.Instance);

        var webhookResult = await webhookHandler.Handle(
            new HandlePaymentWebhookCommand(orderCode, true),
            CancellationToken.None);

        Assert.True(webhookResult.IsSuccess);
        Assert.Equal(MemberPackageStatus.Active, savedPackage.Status);
        Assert.Equal(InvoiceStatus.Paid, savedInvoice.Status);
        Assert.Equal(PaymentTransactionStatus.Success, savedPayment.Status);
        Assert.Single(notifier.SuccessNotifications);
        Assert.Equal(orderCode, notifier.SuccessNotifications[0].OrderCode);
    }

    [Fact]
    public async Task RegisterPackageWithOnlineGateway_ShouldCancelWhenWebhookFailed()
    {
        var memberRepo = new FakeMemberRepo();
        var memberPackageRepo = new FakeMemberPackageRepo();
        var packageRepo = new FakePackageRepo();
        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var notifier = new RecordingPaymentNotifier();
        var staffUserId = Guid.NewGuid();
        var currentUserService = new FakeCurrentUser { UserId = staffUserId.ToString() };
        var unitOfWork = new FakeUow();

        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV1002", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);
        memberRepo.Members[memberId] = member;

        var packageId = Guid.NewGuid();
        var package = Package.Create("Basic 1M", 500000m, 1, DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Package).GetProperty("Id")?.SetValue(package, packageId);
        packageRepo.Packages[packageId] = package;

        var registerHandler = new RegisterMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            invoiceRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var registerResult = await registerHandler.Handle(
            new RegisterMemberPackageCommand(memberId, packageId, DateOnly.FromDateTime(DateTime.UtcNow), 500000m, PaymentMethodType.VietQr),
            CancellationToken.None);

        var orderCode = registerResult.Value.PaymentInfo!.OrderCode;
        var webhookHandler = new HandlePaymentWebhookCommandHandler(
            invoiceRepo,
            memberPackageRepo,
            dayTicketRepo,
            unitOfWork,
            notifier,
            new FakeNotificationService(),
            NullLogger<HandlePaymentWebhookCommandHandler>.Instance);

        var webhookResult = await webhookHandler.Handle(
            new HandlePaymentWebhookCommand(orderCode, false),
            CancellationToken.None);

        Assert.True(webhookResult.IsSuccess);
        Assert.Equal(MemberPackageStatus.PendingPayment, memberPackageRepo.SavedMemberPackages[0].Status);
        Assert.Equal(InvoiceStatus.Pending, invoiceRepo.SavedInvoices[0].Status);
        Assert.Equal(PaymentTransactionStatus.Cancelled, invoiceRepo.SavedPayments[0].Status);
        Assert.Single(notifier.CancelledNotifications);
    }

    [Fact]
    public async Task RenewPackageWithOnlineGateway_ShouldRenewOnlyAfterWebhookSuccess_AndBeIdempotent()
    {
        var memberRepo = new FakeMemberRepo();
        var memberPackageRepo = new FakeMemberPackageRepo();
        var packageRepo = new FakePackageRepo();
        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var notifier = new RecordingPaymentNotifier();
        var staffUserId = Guid.NewGuid();
        var currentUserService = new FakeCurrentUser { UserId = staffUserId.ToString() };
        var unitOfWork = new FakeUow();

        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV1003", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);
        memberRepo.Members[memberId] = member;

        var packageId = Guid.NewGuid();
        var package = Package.Create("Pro 1M", 700000m, 1, DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Package).GetProperty("Id")?.SetValue(package, packageId);
        packageRepo.Packages[packageId] = package;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var originalEndDate = today.AddDays(15);
        var existingPackage = MemberPackage.Create(memberId, packageId, 700000m, today.AddDays(-15), originalEndDate, null, staffUserId);
        existingPackage.Activate();
        var memberPackageId = Guid.NewGuid();
        typeof(MemberPackage).GetProperty("Id")?.SetValue(existingPackage, memberPackageId);
        memberPackageRepo.SavedMemberPackages.Add(existingPackage);

        var renewalRepo = new FakeRenewalHistoryRepo();
        var electronicContractRepo = new FakeElectronicContractRepo();
        var eContractFakes = new FakeElectronicContractDependencies();
        var dateTimeProvider = new FakeDateTimeProvider();
        var renewHandler = new RenewMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            renewalRepo,
            currentUserService,
            new FakeNotificationService(),
            unitOfWork,
            FakeEmployeeRepoFactory.Create(),
            electronicContractRepo,
            eContractFakes,
            eContractFakes,
            eContractFakes,
            eContractFakes,
            eContractFakes,
            dateTimeProvider);

        var renewResult = await renewHandler.Handle(
            new RenewMemberPackageCommand(memberId, 30, 10, 700000m, PaymentMethodType.VietQr, null, memberPackageId),
            CancellationToken.None);

        Assert.True(renewResult.IsSuccess);
        Assert.Equal(originalEndDate, existingPackage.EndDate);
        Assert.Equal(700000m, existingPackage.PriceAtPurchase);
        var renewalTicket = renewalRepo.Items[0];
        Assert.Equal(RenewalTicketStatus.PendingSignature, renewalTicket.Status);
        Assert.Empty(invoiceRepo.SavedInvoices);

        electronicContractRepo.SavedContracts[0].MarkSigned(
            DateTime.UtcNow,
            DateTime.UtcNow,
            "sig.png",
            "signed.pdf",
            "hash",
            "CN=GymX",
            "CN=GymX",
            "thumb",
            "serial",
            ElectronicContractDefaults.SignatureAlgorithm,
            "127.0.0.1",
            "test");
        renewalTicket.MarkSignedAwaitingPayment();
        var lifecycle = new FakeSimpleTicketLifecycleService(memberPackageRepo);
        var payTicketHandler = new PayRenewalTicketCommandHandler(
            memberRepo,
            memberPackageRepo,
            renewalRepo,
            invoiceRepo,
            lifecycle,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork,
            electronicContractRepo,
            dateTimeProvider,
            sender: null!,
            NullLogger<PayRenewalTicketCommandHandler>.Instance);
        var payTicketResult = await payTicketHandler.Handle(
            new PayRenewalTicketCommand(renewalTicket.Id, PaymentMethodType.VietQr, 700000m),
            CancellationToken.None);

        Assert.True(payTicketResult.IsSuccess);
        Assert.NotNull(payTicketResult.Value.PaymentInfo);

        var orderCode = payTicketResult.Value.PaymentInfo!.OrderCode;
        var webhookHandler = new HandlePaymentWebhookCommandHandler(
            invoiceRepo,
            memberPackageRepo,
            dayTicketRepo,
            unitOfWork,
            notifier,
            new FakeNotificationService(),
            NullLogger<HandlePaymentWebhookCommandHandler>.Instance,
            renewalHistoryRepository: renewalRepo,
            contractTicketLifecycleService: lifecycle);

        var firstCall = await webhookHandler.Handle(new HandlePaymentWebhookCommand(orderCode, true), CancellationToken.None);
        var secondCall = await webhookHandler.Handle(new HandlePaymentWebhookCommand(orderCode, true), CancellationToken.None);

        Assert.True(firstCall.IsSuccess);
        Assert.True(secondCall.IsSuccess);
        Assert.Equal(InvoiceReferenceType.PackageRenewal, invoiceRepo.SavedInvoices[0].ReferenceType);
        Assert.Equal(originalEndDate.AddDays(30), existingPackage.EndDate);
        Assert.Equal(1400000m, existingPackage.PriceAtPurchase);
        Assert.Equal(10, existingPackage.RemainingCheckins);
        Assert.Single(notifier.SuccessNotifications);
    }

    [Fact]
    public async Task RenewPackageWithOnlineGateway_ShouldKeepExistingPackageActive_WhenWebhookCancelled()
    {
        var memberRepo = new FakeMemberRepo();
        var memberPackageRepo = new FakeMemberPackageRepo();
        var packageRepo = new FakePackageRepo();
        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var notifier = new RecordingPaymentNotifier();
        var staffUserId = Guid.NewGuid();
        var currentUserService = new FakeCurrentUser { UserId = staffUserId.ToString() };
        var unitOfWork = new FakeUow();

        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV1004", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);
        memberRepo.Members[memberId] = member;

        var packageId = Guid.NewGuid();
        var package = Package.Create("Pro 1M", 700000m, 1, DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Package).GetProperty("Id")?.SetValue(package, packageId);
        packageRepo.Packages[packageId] = package;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var originalEndDate = today.AddDays(10);
        var existingPackage = MemberPackage.Create(memberId, packageId, 700000m, today.AddDays(-20), originalEndDate, null, staffUserId);
        existingPackage.Activate();
        var memberPackageId = Guid.NewGuid();
        typeof(MemberPackage).GetProperty("Id")?.SetValue(existingPackage, memberPackageId);
        memberPackageRepo.SavedMemberPackages.Add(existingPackage);

        var renewalRepo = new FakeRenewalHistoryRepo();
        var electronicContractRepo = new FakeElectronicContractRepo();
        var eContractFakes = new FakeElectronicContractDependencies();
        var dateTimeProvider = new FakeDateTimeProvider();
        var renewHandler = new RenewMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            renewalRepo,
            currentUserService,
            new FakeNotificationService(),
            unitOfWork,
            FakeEmployeeRepoFactory.Create(),
            electronicContractRepo,
            eContractFakes,
            eContractFakes,
            eContractFakes,
            eContractFakes,
            eContractFakes,
            dateTimeProvider);

        var renewResult = await renewHandler.Handle(
            new RenewMemberPackageCommand(memberId, 30, null, 700000m, "VIETQR", null, memberPackageId),
            CancellationToken.None);

        Assert.True(renewResult.IsSuccess);
        var renewalTicket = renewalRepo.Items[0];
        electronicContractRepo.SavedContracts[0].MarkSigned(
            DateTime.UtcNow,
            DateTime.UtcNow,
            "sig.png",
            "signed.pdf",
            "hash",
            "CN=GymX",
            "CN=GymX",
            "thumb",
            "serial",
            ElectronicContractDefaults.SignatureAlgorithm,
            "127.0.0.1",
            "test");
        renewalTicket.MarkSignedAwaitingPayment();
        var lifecycle = new FakeSimpleTicketLifecycleService(memberPackageRepo);
        var payTicketHandler = new PayRenewalTicketCommandHandler(
            memberRepo,
            memberPackageRepo,
            renewalRepo,
            invoiceRepo,
            lifecycle,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork,
            electronicContractRepo,
            dateTimeProvider,
            sender: null!,
            NullLogger<PayRenewalTicketCommandHandler>.Instance);
        var payTicketResult = await payTicketHandler.Handle(
            new PayRenewalTicketCommand(renewalTicket.Id, "VIETQR", 700000m),
            CancellationToken.None);

        Assert.True(payTicketResult.IsSuccess);
        Assert.NotNull(payTicketResult.Value.PaymentInfo);

        var webhookHandler = new HandlePaymentWebhookCommandHandler(
            invoiceRepo,
            memberPackageRepo,
            dayTicketRepo,
            unitOfWork,
            notifier,
            new FakeNotificationService(),
            NullLogger<HandlePaymentWebhookCommandHandler>.Instance);

        var cancelResult = await webhookHandler.Handle(
            new HandlePaymentWebhookCommand(payTicketResult.Value.PaymentInfo!.OrderCode, false),
            CancellationToken.None);

        Assert.True(cancelResult.IsSuccess);
        Assert.Equal(MemberPackageStatus.Active, existingPackage.Status);
        Assert.Equal(originalEndDate, existingPackage.EndDate);
        Assert.Equal(InvoiceStatus.Pending, invoiceRepo.SavedInvoices[0].Status);
        Assert.Equal(PaymentTransactionStatus.Cancelled, invoiceRepo.SavedPayments[0].Status);
        Assert.Single(notifier.CancelledNotifications);
    }

    [Fact]
    public async Task RegisterPackageAndCheckoutPosWithVietQr_ShouldCreatePendingGatewayOrder()
    {
        var memberRepo = new FakeMemberRepo();
        var memberPackageRepo = new FakeMemberPackageRepo();
        var packageRepo = new FakePackageRepo();
        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var userRepo = new FakeUserRepo();
        var staffUserId = Guid.NewGuid();
        var currentUserService = new FakeCurrentUser { UserId = staffUserId.ToString() };
        var unitOfWork = new FakeUow();

        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV1005", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);
        memberRepo.Members[memberId] = member;

        var packageId = Guid.NewGuid();
        var package = Package.Create("VietQR 1M", 500000m, 1, DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Package).GetProperty("Id")?.SetValue(package, packageId);
        packageRepo.Packages[packageId] = package;

        var registerHandler = new RegisterMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            invoiceRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var registerResult = await registerHandler.Handle(
            new RegisterMemberPackageCommand(memberId, packageId, DateOnly.FromDateTime(DateTime.UtcNow), 500000m, "VIETQR"),
            CancellationToken.None);

        Assert.True(registerResult.IsSuccess);
        Assert.Equal(MemberPackageStatus.PendingPayment, registerResult.Value.Status);
        Assert.NotNull(registerResult.Value.PaymentInfo);
        Assert.Equal(InvoiceStatus.Pending, registerResult.Value.PaymentInfo!.Status);

        var posCommand = new CheckoutPosCommand(
            Items: [new PosCheckoutItemRequest { ItemCode = "DP-STD", ItemName = "Vé ngày", Category = "DAY_PASS", Quantity = 1, UnitPrice = 40000m }],
            CustomerType: "GUEST",
            MemberId: null,
            GuestName: "Khach QR",
            GuestPhone: "0909123456",
            TicketTypeCode: "DP-STD",
            TicketDate: null,
            Quantity: 1,
            IsGrouped: false,
            ApplyVat: false,
            VatPercent: 0m,
            PriceIncludesVat: false,
            PaymentMethod: "VIETQR",
            Note: null);

        var validator = new CheckoutPosCommandValidator();
        Assert.True(validator.Validate(posCommand).IsValid);

        var checkoutHandler = new CheckoutPosCommandHandler(
            invoiceRepo,
            dayTicketRepo,
            memberRepo,
            userRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var posResult = await checkoutHandler.Handle(posCommand, CancellationToken.None);
        Assert.True(posResult.IsSuccess);
        Assert.Equal(InvoiceStatus.Pending, posResult.Value.InvoiceStatus);
        Assert.Equal(PaymentMethodType.VietQr, posResult.Value.PaymentMethod);
        Assert.NotNull(posResult.Value.PaymentInfo);
        Assert.Equal(InvoiceReferenceType.DayTicket, invoiceRepo.SavedInvoices[1].ReferenceType);
    }

    [Fact]
    public async Task RegisterAndRenewPtPackage_ShouldUsePtSessionReferenceType_ForBothCashAndOnlineGateway()
    {
        var memberRepo = new FakeMemberRepo();
        var memberPackageRepo = new FakeMemberPackageRepo();
        var packageRepo = new FakePackageRepo();
        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var notifier = new RecordingPaymentNotifier();
        var staffUserId = Guid.NewGuid();
        var currentUserService = new FakeCurrentUser { UserId = staffUserId.ToString() };
        var unitOfWork = new FakeUow();

        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV1006", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);
        memberRepo.Members[memberId] = member;

        var ptCategoryId = Guid.NewGuid();
        packageRepo.CategoryMetadata[ptCategoryId] = ("PT_1_1", "Gói tập PT 1:1");

        var ptPackageId = Guid.NewGuid();
        var ptPackage = Package.Create(
            "PT 10 Buổi",
            3500000m,
            1,
            DateOnly.FromDateTime(DateTime.UtcNow),
            categoryId: ptCategoryId);
        typeof(Package).GetProperty("Id")?.SetValue(ptPackage, ptPackageId);
        packageRepo.Packages[ptPackageId] = ptPackage;

        var registerHandler = new RegisterMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            invoiceRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var cashRegisterResult = await registerHandler.Handle(
            new RegisterMemberPackageCommand(memberId, ptPackageId, DateOnly.FromDateTime(DateTime.UtcNow), 3500000m, PaymentMethodType.Cash),
            CancellationToken.None);

        Assert.True(cashRegisterResult.IsSuccess);
        Assert.Equal(InvoiceReferenceType.PtSession, invoiceRepo.SavedInvoices[0].ReferenceType);
        Assert.Equal(InvoiceStatus.Paid, invoiceRepo.SavedInvoices[0].Status);

        var onlineRenewRepo = new FakeRenewalHistoryRepo();
        var electronicContractRepo = new FakeElectronicContractRepo();
        var eContractFakes = new FakeElectronicContractDependencies();
        var dateTimeProvider = new FakeDateTimeProvider();
        var onlineRenewHandler = new RenewMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            onlineRenewRepo,
            currentUserService,
            new FakeNotificationService(),
            unitOfWork,
            FakeEmployeeRepoFactory.Create(),
            electronicContractRepo,
            eContractFakes,
            eContractFakes,
            eContractFakes,
            eContractFakes,
            eContractFakes,
            dateTimeProvider);

        var onlineRenewResult = await onlineRenewHandler.Handle(
            new RenewMemberPackageCommand(memberId, 30, 5, 2000000m, "VIETQR", null, cashRegisterResult.Value.Id),
            CancellationToken.None);

        Assert.True(onlineRenewResult.IsSuccess);
        Assert.Single(invoiceRepo.SavedInvoices);

        var onlineRenewTicket = onlineRenewRepo.Items[0];
        electronicContractRepo.SavedContracts[0].MarkSigned(
            DateTime.UtcNow,
            DateTime.UtcNow,
            "sig.png",
            "signed.pdf",
            "hash",
            "CN=GymX",
            "CN=GymX",
            "thumb",
            "serial",
            ElectronicContractDefaults.SignatureAlgorithm,
            "127.0.0.1",
            "test");
        onlineRenewTicket.MarkSignedAwaitingPayment();
        var lifecycle = new FakeSimpleTicketLifecycleService(memberPackageRepo);
        var payTicketHandler = new PayRenewalTicketCommandHandler(
            memberRepo,
            memberPackageRepo,
            onlineRenewRepo,
            invoiceRepo,
            lifecycle,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork,
            electronicContractRepo,
            dateTimeProvider,
            sender: null!,
            NullLogger<PayRenewalTicketCommandHandler>.Instance);
        var payTicketResult = await payTicketHandler.Handle(
            new PayRenewalTicketCommand(onlineRenewTicket.Id, "VIETQR", 2000000m),
            CancellationToken.None);

        Assert.True(payTicketResult.IsSuccess);
        Assert.NotNull(payTicketResult.Value.PaymentInfo);
        Assert.Equal(2, invoiceRepo.SavedInvoices.Count);
        Assert.Equal(InvoiceReferenceType.PackageRenewal, invoiceRepo.SavedInvoices[1].ReferenceType);
        Assert.Equal(InvoiceStatus.Pending, invoiceRepo.SavedInvoices[1].Status);

        var webhookHandler = new HandlePaymentWebhookCommandHandler(
            invoiceRepo,
            memberPackageRepo,
            dayTicketRepo,
            unitOfWork,
            notifier,
            new FakeNotificationService(),
            NullLogger<HandlePaymentWebhookCommandHandler>.Instance,
            renewalHistoryRepository: onlineRenewRepo,
            contractTicketLifecycleService: lifecycle);

        var webhookResult = await webhookHandler.Handle(
            new HandlePaymentWebhookCommand(payTicketResult.Value.PaymentInfo!.OrderCode, true),
            CancellationToken.None);

        Assert.True(webhookResult.IsSuccess);
        Assert.Equal(InvoiceStatus.Paid, invoiceRepo.SavedInvoices[1].Status);
        Assert.Equal(5500000m, memberPackageRepo.SavedMemberPackages[0].PriceAtPurchase);
        Assert.Equal(5, memberPackageRepo.SavedMemberPackages[0].RemainingCheckins);
    }

    [Fact]
    public async Task CheckoutPosMixedWithDayPassAndDrink_ShouldUseGeneralReferenceType_AndActivateDayTicketOnWebhook()
    {
        var staffId = Guid.NewGuid();
        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var memberRepo = new FakeMemberRepo();
        var userRepo = new FakeUserRepo();
        var notifier = new RecordingPaymentNotifier();
        var currentUserService = new FakeCurrentUser { UserId = staffId.ToString() };
        var unitOfWork = new FakeUow();

        var checkoutHandler = new CheckoutPosCommandHandler(
            invoiceRepo,
            dayTicketRepo,
            memberRepo,
            userRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var checkoutResult = await checkoutHandler.Handle(
            new CheckoutPosCommand(
                Items:
                [
                    new PosCheckoutItemRequest { ItemCode = "DP-STD", ItemName = "Vé ngày", Category = "DAY_PASS", Quantity = 1, UnitPrice = 80000m },
                    new PosCheckoutItemRequest { ItemCode = "DRK-LAVIE", ItemName = "LaVie", Category = "DRINKS", Quantity = 1, UnitPrice = 10000m }
                ],
                CustomerType: "GUEST",
                MemberId: null,
                GuestName: "Khach Mix",
                GuestPhone: "0911111333",
                TicketTypeCode: null,
                TicketDate: null,
                Quantity: 1,
                IsGrouped: false,
                ApplyVat: false,
                VatPercent: 0m,
                PriceIncludesVat: false,
                PaymentMethod: "VIETQR",
                Note: null),
            CancellationToken.None);

        Assert.True(checkoutResult.IsSuccess);
        Assert.Equal(InvoiceReferenceType.DayTicket, invoiceRepo.SavedInvoices[0].ReferenceType);
        Assert.Equal(TicketStatus.PendingPayment, dayTicketRepo.SavedTickets[0].Status);

        var webhookHandler = new HandlePaymentWebhookCommandHandler(
            invoiceRepo,
            new FakeMemberPackageRepo(),
            dayTicketRepo,
            unitOfWork,
            notifier,
            new FakeNotificationService(),
            NullLogger<HandlePaymentWebhookCommandHandler>.Instance);

        var webhookResult = await webhookHandler.Handle(
            new HandlePaymentWebhookCommand(checkoutResult.Value.PaymentInfo!.OrderCode, true),
            CancellationToken.None);

        Assert.True(webhookResult.IsSuccess);
        Assert.Equal(TicketStatus.Active, dayTicketRepo.SavedTickets[0].Status);
    }

    [Fact]
    public async Task CheckoutPosWithOnlineGateway_ShouldActivateDayTicketsOnWebhookSuccess()
    {
        var staffId = Guid.NewGuid();
        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var memberRepo = new FakeMemberRepo();
        var userRepo = new FakeUserRepo();
        var notifier = new RecordingPaymentNotifier();
        var currentUserService = new FakeCurrentUser { UserId = staffId.ToString() };
        var unitOfWork = new FakeUow();

        var checkoutHandler = new CheckoutPosCommandHandler(
            invoiceRepo,
            dayTicketRepo,
            memberRepo,
            userRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var checkoutResult = await checkoutHandler.Handle(
            new CheckoutPosCommand(
                Items: [new PosCheckoutItemRequest { ItemCode = "DP-STD", ItemName = "Vé ngày", Category = "DAY_PASS", Quantity = 2, UnitPrice = 90000m }],
                CustomerType: "GUEST",
                MemberId: null,
                GuestName: "Khach Online",
                GuestPhone: "0911111222",
                TicketTypeCode: null,
                TicketDate: null,
                Quantity: 2,
                IsGrouped: false,
                ApplyVat: false,
                VatPercent: 0m,
                PriceIncludesVat: false,
                PaymentMethod: PaymentMethodType.VietQr,
                Note: null),
            CancellationToken.None);

        Assert.True(checkoutResult.IsSuccess);
        Assert.Equal(InvoiceStatus.Pending, checkoutResult.Value.InvoiceStatus);
        Assert.NotNull(checkoutResult.Value.PaymentInfo);
        Assert.All(dayTicketRepo.SavedTickets, ticket => Assert.Equal(TicketStatus.PendingPayment, ticket.Status));

        var orderCode = checkoutResult.Value.PaymentInfo!.OrderCode;
        var webhookHandler = new HandlePaymentWebhookCommandHandler(
            invoiceRepo,
            new FakeMemberPackageRepo(),
            dayTicketRepo,
            unitOfWork,
            notifier,
            new FakeNotificationService(),
            NullLogger<HandlePaymentWebhookCommandHandler>.Instance);

        var webhookResult = await webhookHandler.Handle(
            new HandlePaymentWebhookCommand(orderCode, true),
            CancellationToken.None);

        Assert.True(webhookResult.IsSuccess);
        Assert.All(dayTicketRepo.SavedTickets, ticket => Assert.Equal(TicketStatus.Active, ticket.Status));
        Assert.Equal(InvoiceStatus.Paid, invoiceRepo.SavedInvoices[0].Status);
        Assert.Single(notifier.SuccessNotifications);
    }

    [Fact]
    public async Task ProcessWebhook_ShouldReturnSuccess_WhenPayOSConfirmTestPingReceived()
    {
        var paymentService = new StubWebhookVerificationPaymentService(
            new PaymentWebhookVerificationResult(123, true, "PAID"));
        var sender = new StubSender(_ => Task.FromResult<object?>(
            Result.Failure<bool>(Error.NotFound("Invoice.NotFound", "Không tìm thấy hoá đơn."))));

        var handler = new ProcessPaymentWebhookCommandHandler(paymentService, sender);
        var result = await handler.Handle(new ProcessPaymentWebhookCommand("{}"), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task GetPaymentStatus_ShouldCancelPendingInvoiceAndPackage_WhenGatewayReturnsExpired()
    {
        var memberRepo = new FakeMemberRepo();
        var memberPackageRepo = new FakeMemberPackageRepo();
        var packageRepo = new FakePackageRepo();
        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var notifier = new RecordingPaymentNotifier();
        var currentUserService = new FakeCurrentUser { UserId = Guid.NewGuid().ToString() };
        var unitOfWork = new FakeUow();

        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV1003", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);
        memberRepo.Members[memberId] = member;

        var packageId = Guid.NewGuid();
        var package = Package.Create("Basic 1M", 500000m, 1, DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Package).GetProperty("Id")?.SetValue(package, packageId);
        packageRepo.Packages[packageId] = package;

        var registerHandler = new RegisterMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            invoiceRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var registerResult = await registerHandler.Handle(
            new RegisterMemberPackageCommand(memberId, packageId, DateOnly.FromDateTime(DateTime.UtcNow), 500000m, PaymentMethodType.VietQr),
            CancellationToken.None);

        var orderCode = registerResult.Value.PaymentInfo!.OrderCode;
        var expiredGateway = new StubStatusPaymentService("EXPIRED");
        var webhookHandler = new HandlePaymentWebhookCommandHandler(
            invoiceRepo,
            memberPackageRepo,
            dayTicketRepo,
            unitOfWork,
            notifier,
            new FakeNotificationService(),
            NullLogger<HandlePaymentWebhookCommandHandler>.Instance);

        var sender = new StubSender(req => req is HandlePaymentWebhookCommand cmd
            ? webhookHandler.Handle(cmd, CancellationToken.None).ContinueWith(t => (object?)t.Result)
            : throw new NotSupportedException());

        var statusHandler = new GetPaymentStatusQueryHandler(invoiceRepo, expiredGateway, sender);
        var statusResult = await statusHandler.Handle(new GetPaymentStatusQuery(orderCode), CancellationToken.None);

        Assert.True(statusResult.IsSuccess);
        Assert.Equal(InvoiceStatus.Pending, statusResult.Value.InvoiceStatus);
        Assert.Equal(PaymentTransactionStatus.Cancelled, statusResult.Value.PaymentStatus);
        Assert.Equal(MemberPackageStatus.PendingPayment, memberPackageRepo.SavedMemberPackages[0].Status);
        Assert.Single(notifier.CancelledNotifications);
    }

    private sealed class StubStatusPaymentService(string gatewayStatus) : IPaymentService
    {
        public Task<Result<CreatePaymentResponse>> CreatePaymentLinkAsync(CreatePaymentRequest request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<Result<string>> GetPaymentStatusAsync(long orderCode, CancellationToken cancellationToken = default)
            => Task.FromResult(Result<string>.Success(gatewayStatus));

        public Task<Result<bool>> CancelPaymentAsync(long orderCode, CancellationToken cancellationToken = default)
            => Task.FromResult(Result<bool>.Success(true));

        public Task<Result<PaymentWebhookVerificationResult>> VerifyWebhookAsync(string rawPayload, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class StubWebhookVerificationPaymentService(PaymentWebhookVerificationResult verificationResult) : IPaymentService
    {
        public Task<Result<CreatePaymentResponse>> CreatePaymentLinkAsync(CreatePaymentRequest request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<Result<string>> GetPaymentStatusAsync(long orderCode, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<Result<bool>> CancelPaymentAsync(long orderCode, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<Result<PaymentWebhookVerificationResult>> VerifyWebhookAsync(string rawPayload, CancellationToken cancellationToken = default)
            => Task.FromResult(Result<PaymentWebhookVerificationResult>.Success(verificationResult));
    }

    private sealed class StubSender(Func<object, Task<object?>> handler) : ISender
    {
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
            => handler(request).ContinueWith(t => (TResponse)t.Result!, cancellationToken);

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest
            => handler(request);

        public Task<object?> Send(object request, CancellationToken cancellationToken = default)
            => handler(request);

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class RecordingPaymentNotifier : IPaymentNotifier
    {
        public List<PaymentNotificationPayload> SuccessNotifications { get; } = [];
        public List<PaymentNotificationPayload> CancelledNotifications { get; } = [];

        public Task NotifyPaymentSuccessAsync(long orderCode, PaymentNotificationPayload payload, CancellationToken cancellationToken = default)
        {
            SuccessNotifications.Add(payload);
            return Task.CompletedTask;
        }

        public Task NotifyPaymentCancelledAsync(long orderCode, PaymentNotificationPayload payload, CancellationToken cancellationToken = default)
        {
            CancelledNotifications.Add(payload);
            return Task.CompletedTask;
        }
    }
}

