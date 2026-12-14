using System.Reflection;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractCancellations.Commands.CreateCancellationTicket;
using GymX.Application.Modules.ContractRenewals.Commands.RenewMemberPackage;
using GymX.Application.Modules.Contracts.Commands.ActivateMemberPackage;
using GymX.Application.Modules.Contracts.Commands.PayMemberPackage;
using GymX.Application.Modules.Contracts.Commands.UpdateMemberPackage;
using GymX.Application.Modules.Contracts.DTOs.Request;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ElectronicContracts.Commands.RequestContractOtp;
using GymX.Application.Modules.ElectronicContracts.Commands.SendSigningLink;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Packages;
using GymX.Domain.Errors;

namespace GymX.Application.Tests.Modules.ElectronicContracts;

public sealed class ElectronicContractHandlerTests
{
    [Fact]
    public async Task PayMemberPackage_BlocksPayment_WhenUnsignedElectronicContractExists()
    {
        var memberId = Guid.NewGuid();
        var packageId = Guid.NewGuid();
        var memberPackage = MemberPackage.Create(
            memberId,
            packageId,
            1500000m,
            new DateOnly(2026, 12, 15),
            new DateOnly(2027, 1, 14),
            null,
            Guid.NewGuid());

        var memberPackageRepository = MethodStubProxy<IMemberPackageRepository>.Create((method, _) =>
            method.Name == nameof(IMemberPackageRepository.GetByIdAndMemberIdAsync)
                ? Task.FromResult<MemberPackage?>(memberPackage)
                : throw new NotImplementedException(method.Name));

        var electronicContractRepository = MethodStubProxy<IElectronicContractRepository>.Create((method, _) =>
            method.Name == nameof(IElectronicContractRepository.HasUnsignedRegistrationContractAsync)
                ? Task.FromResult(true)
                : throw new NotImplementedException(method.Name));

        var handler = new PayMemberPackageCommandHandler(
            memberRepository: null!,
            memberPackageRepository: memberPackageRepository,
            packageRepository: null!,
            invoiceRepository: null!,
            paymentService: null!,
            currentUserService: null!,
            notificationService: null!,
            unitOfWork: null!,
            electronicContractRepository: electronicContractRepository);

        var result = await handler.Handle(
            new PayMemberPackageCommand(memberId, memberPackage.Id, 1500000m, "CASH", null),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ElectronicContractErrors.SignatureRequiredBeforePayment.Code, result.Error.Code);
    }

    [Fact]
    public async Task UpdateMemberPackage_BlocksFinancialAndTermsChanges_WhenElectronicContractIsSigned()
    {
        var member = Member.Create(Guid.NewGuid(), "MEM-100", new DateOnly(2026, 12, 1));
        var memberPackage = MemberPackage.Create(
            member.Id,
            Guid.NewGuid(),
            2000000m,
            new DateOnly(2026, 12, 15),
            new DateOnly(2027, 1, 14),
            null,
            Guid.NewGuid());

        var memberRepository = MethodStubProxy<IMemberRepository>.Create((method, _) =>
            method.Name == nameof(IMemberRepository.GetByIdAsync)
                ? Task.FromResult<Member?>(member)
                : throw new NotImplementedException(method.Name));

        var memberPackageRepository = MethodStubProxy<IMemberPackageRepository>.Create((method, _) =>
            method.Name == nameof(IMemberPackageRepository.GetByIdAsync)
                ? Task.FromResult<MemberPackage?>(memberPackage)
                : throw new NotImplementedException(method.Name));

        var electronicContractRepository = MethodStubProxy<IElectronicContractRepository>.Create((method, _) =>
            method.Name == nameof(IElectronicContractRepository.HasSignedRegistrationContractAsync)
                ? Task.FromResult(true)
                : throw new NotImplementedException(method.Name));

        var handler = new UpdateMemberPackageCommandHandler(
            memberRepository: memberRepository,
            memberPackageRepository: memberPackageRepository,
            notificationService: null!,
            unitOfWork: null!,
            electronicContractRepository: electronicContractRepository);

        var result = await handler.Handle(
            UpdateMemberPackageCommand.FromRequest(
                member.Id,
                memberPackage.Id,
                new UpdateMemberPackageRequest { DiscountAmount = 500000m }),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ElectronicContractErrors.ContractLockedAfterSigning.Code, result.Error.Code);
    }

    [Fact]
    public async Task ElectronicContractCommands_DelegateToWorkflowService()
    {
        var memberPackageId = Guid.NewGuid();
        var workflowService = MethodStubProxy<IElectronicContractWorkflowService>.Create((method, args) =>
        {
            if (method.Name == nameof(IElectronicContractWorkflowService.ResendSigningLinkAsync))
            {
                return Task.FromResult(Result.Success(new ElectronicContractSummaryDto
                {
                    Id = Guid.NewGuid(),
                    ReferenceId = (Guid)args![0]!,
                    ContractNumber = "HD-TEST-001",
                    Status = "PENDING_SIGNATURE"
                }));
            }

            if (method.Name == nameof(IElectronicContractWorkflowService.RequestOtpAsync))
            {
                return Task.FromResult(Result.Success(new ContractOtpResponseDto
                {
                    MaskedEmail = "an***@example.com",
                    ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5),
                    CooldownSeconds = 60
                }));
            }

            throw new NotImplementedException(method.Name);
        });

        var resendHandler = new SendSigningLinkCommandHandler(workflowService);
        var resendResult = await resendHandler.Handle(new SendSigningLinkCommand(memberPackageId), CancellationToken.None);

        Assert.True(resendResult.IsSuccess);
        Assert.Equal(memberPackageId, resendResult.Value.ReferenceId);

        var otpHandler = new RequestContractOtpCommandHandler(workflowService);
        var otpResult = await otpHandler.Handle(new RequestContractOtpCommand("raw-token"), CancellationToken.None);

        Assert.True(otpResult.IsSuccess);
        Assert.Equal("an***@example.com", otpResult.Value.MaskedEmail);
    }

    [Theory]
    [InlineData(MemberPackageStatus.PendingSignature)]
    [InlineData(MemberPackageStatus.PendingPayment)]
    public async Task RenewMemberPackage_BlocksRenewal_WhenContractIsPendingSignatureOrPendingPayment(string status)
    {
        var member = Member.Create(Guid.NewGuid(), "MEM-201", new DateOnly(2026, 12, 1));
        var memberPackage = MemberPackage.Create(
            member.Id,
            Guid.NewGuid(),
            3000000m,
            new DateOnly(2026, 12, 15),
            new DateOnly(2027, 6, 15),
            null,
            Guid.NewGuid());
        if (status == MemberPackageStatus.PendingSignature)
        {
            memberPackage.MarkPendingSignature();
        }

        var memberRepository = MethodStubProxy<IMemberRepository>.Create((method, _) =>
            method.Name == nameof(IMemberRepository.GetByIdAsync)
                ? Task.FromResult<Member?>(member)
                : throw new NotImplementedException(method.Name));

        var memberPackageRepository = MethodStubProxy<IMemberPackageRepository>.Create((method, _) =>
            method.Name == nameof(IMemberPackageRepository.GetByIdAndMemberIdAsync)
                ? Task.FromResult<MemberPackage?>(memberPackage)
                : throw new NotImplementedException(method.Name));

        var handler = new RenewMemberPackageCommandHandler(
            memberRepository: memberRepository,
            memberPackageRepository: memberPackageRepository,
            packageRepository: null!,
            invoiceRepository: null!,
            renewalHistoryRepository: null!,
            paymentService: null!,
            currentUserService: null!,
            notificationService: null!,
            unitOfWork: null!);

        var result = await handler.Handle(
            new RenewMemberPackageCommand(
                MemberId: member.Id,
                PackageId: memberPackage.Id,
                Price: 1000000m,
                ExtensionMonths: 1,
                ExtensionDays: null,
                AdditionalSessions: null,
                PaymentMethod: "CASH",
                Note: null),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(MemberPackageErrors.CannotRenewPendingOrInactive.Code, result.Error.Code);
    }

    [Theory]
    [InlineData(MemberPackageStatus.PendingSignature)]
    [InlineData(MemberPackageStatus.PendingPayment)]
    public async Task ActivateMemberPackage_BlocksActivation_WhenContractIsPendingSignatureOrPendingPayment(string status)
    {
        var memberId = Guid.NewGuid();
        var memberPackage = MemberPackage.Create(
            memberId,
            Guid.NewGuid(),
            2000000m,
            new DateOnly(2026, 12, 20),
            new DateOnly(2027, 1, 20),
            null,
            Guid.NewGuid());
        if (status == MemberPackageStatus.PendingSignature)
        {
            memberPackage.MarkPendingSignature();
        }

        var memberPackageRepository = MethodStubProxy<IMemberPackageRepository>.Create((method, _) =>
            method.Name == nameof(IMemberPackageRepository.GetByIdAndMemberIdAsync)
                ? Task.FromResult<MemberPackage?>(memberPackage)
                : throw new NotImplementedException(method.Name));

        var handler = new ActivateMemberPackageCommandHandler(
            memberPackageRepository: memberPackageRepository,
            packageRepository: null!,
            dateTimeProvider: null!,
            notificationService: null!,
            unitOfWork: null!);

        var result = await handler.Handle(
            new ActivateMemberPackageCommand(memberId, memberPackage.Id, new DateOnly(2026, 12, 15)),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(MemberPackageErrors.CannotActivateUnpaid.Code, result.Error.Code);
    }

    [Fact]
    public async Task UpdateMemberPackage_RecalculatesPackageAndTrainerPrice_WhenContractIsPendingSignature()
    {
        var member = Member.Create(Guid.NewGuid(), "MEM-202", new DateOnly(2026, 12, 1));
        var oldPackageId = Guid.NewGuid();
        var memberPackage = MemberPackage.Create(
            member.Id,
            oldPackageId,
            1500000m,
            new DateOnly(2026, 12, 15),
            new DateOnly(2027, 1, 14),
            null,
            Guid.NewGuid());
        memberPackage.MarkPendingSignature();

        var ptPackage = Package.Create(
            name: "Goi PT 12 buoi",
            price: 3600000m,
            durationMonths: 2,
            effectiveStartDate: new DateOnly(2026, 1, 1),
            customCode: "PT-12",
            categoryId: Guid.NewGuid(),
            totalSessions: 12);

        var trainer = Trainer.Create(
            employeeId: Guid.NewGuid(),
            specializationId: Guid.NewGuid(),
            experienceYears: 5,
            pricePerSession: 450000m);

        var refreshCalled = false;

        var memberRepository = MethodStubProxy<IMemberRepository>.Create((method, _) =>
            method.Name == nameof(IMemberRepository.GetByIdAsync)
                ? Task.FromResult<Member?>(member)
                : throw new NotImplementedException(method.Name));

        var memberPackageRepository = MethodStubProxy<IMemberPackageRepository>.Create((method, _) =>
        {
            if (method.Name == nameof(IMemberPackageRepository.GetByIdAsync))
                return Task.FromResult<MemberPackage?>(memberPackage);
            if (method.Name == nameof(IMemberPackageRepository.GetMemberPackageDetailDtoAsync))
                return Task.FromResult<MemberPackageDetailDto?>(new MemberPackageDetailDto
                {
                    Id = memberPackage.Id,
                    PackageId = memberPackage.PackageId,
                    Price = memberPackage.PriceAtPurchase,
                    Status = memberPackage.Status
                });
            throw new NotImplementedException(method.Name);
        });

        var packageRepository = MethodStubProxy<IPackageRepository>.Create((method, _) =>
            method.Name == nameof(IPackageRepository.GetByIdAsync)
                ? Task.FromResult<Package?>(ptPackage)
                : throw new NotImplementedException(method.Name));

        var trainerRepository = MethodStubProxy<ITrainerRepository>.Create((method, _) =>
            method.Name == nameof(ITrainerRepository.GetByIdAsync)
                ? Task.FromResult<Trainer?>(trainer)
                : throw new NotImplementedException(method.Name));

        var electronicContractRepository = MethodStubProxy<IElectronicContractRepository>.Create((method, _) =>
        {
            if (method.Name == nameof(IElectronicContractRepository.HasSignedRegistrationContractAsync))
                return Task.FromResult(false);
            if (method.Name == nameof(IElectronicContractRepository.HasUnsignedRegistrationContractAsync))
                return Task.FromResult(true);
            throw new NotImplementedException(method.Name);
        });

        var workflowService = MethodStubProxy<IElectronicContractWorkflowService>.Create((method, _) =>
        {
            if (method.Name == nameof(IElectronicContractWorkflowService.RefreshPendingSnapshotAsync))
            {
                refreshCalled = true;
                return Task.FromResult(Result.Success(new ElectronicContractSummaryDto { Status = "PENDING_SIGNATURE" }));
            }
            throw new NotImplementedException(method.Name);
        });

        var unitOfWork = MethodStubProxy<IUnitOfWork>.Create((method, _) =>
            method.Name == nameof(IUnitOfWork.SaveChangesAsync)
                ? Task.FromResult(1)
                : throw new NotImplementedException(method.Name));

        var notificationService = MethodStubProxy<INotificationService>.Create((method, _) =>
            method.Name == nameof(INotificationService.NotifyActivityAsync)
                ? Task.CompletedTask
                : throw new NotImplementedException(method.Name));

        var handler = new UpdateMemberPackageCommandHandler(
            memberRepository: memberRepository,
            memberPackageRepository: memberPackageRepository,
            notificationService: notificationService,
            unitOfWork: unitOfWork,
            electronicContractRepository: electronicContractRepository,
            electronicContractWorkflowService: workflowService,
            packageRepository: packageRepository,
            trainerRepository: trainerRepository);

        var result = await handler.Handle(
            UpdateMemberPackageCommand.FromRequest(
                member.Id,
                memberPackage.Id,
                new UpdateMemberPackageRequest
                {
                    NewPackageId = ptPackage.Id,
                    TrainerId = trainer.Id,
                    DiscountAmount = 400000m,
                    ApplyVat = true,
                    VatPercent = 10m
                }),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ptPackage.Id, memberPackage.PackageId);
        Assert.Equal(trainer.Id, memberPackage.TrainerId);
        Assert.Equal(5000000m, memberPackage.PriceAtPurchase);
        Assert.Equal(500000m, memberPackage.VatAmount);
        Assert.Equal(12, memberPackage.TotalSessions);
        Assert.True(refreshCalled);
    }

    [Fact]
    public async Task CreateCancellationTicket_BlocksRefundExceedingPaidMinusCancelFee()
    {
        var memberId = Guid.NewGuid();
        var memberPackage = MemberPackage.Create(
            memberId,
            Guid.NewGuid(),
            6000000m,
            new DateOnly(2026, 12, 1),
            new DateOnly(2027, 6, 1),
            null,
            Guid.NewGuid());
        memberPackage.Activate();

        var paidInvoice = Invoice.CreatePaid(
            "INV-TEST-01",
            InvoiceReferenceType.Package,
            memberPackage.Id,
            6000000m,
            6000000m,
            DateTime.UtcNow,
            memberId,
            "Test Member",
            "0901234567",
            Guid.NewGuid(),
            "Test");

        var memberPackageRepository = MethodStubProxy<IMemberPackageRepository>.Create((method, _) =>
            method.Name == nameof(IMemberPackageRepository.GetByIdAndMemberIdAsync)
                ? Task.FromResult<MemberPackage?>(memberPackage)
                : throw new NotImplementedException(method.Name));

        var invoiceRepository = MethodStubProxy<IInvoiceRepository>.Create((method, _) =>
            method.Name == nameof(IInvoiceRepository.GetByReferenceIdAsync)
                ? Task.FromResult<IReadOnlyList<Invoice>>([paidInvoice])
                : throw new NotImplementedException(method.Name));

        var handler = new CreateCancellationTicketCommandHandler(
            memberRepository: null!,
            memberPackageRepository: memberPackageRepository,
            cancellationRepository: null!,
            contractFreezeRepository: null!,
            contractRenewalRepository: null!,
            invoiceRepository: invoiceRepository,
            expenseRepository: null!,
            currentUserService: null!,
            notificationService: null!,
            unitOfWork: null!);

        var result = await handler.Handle(
            new CreateCancellationTicketCommand(
                MemberId: memberId,
                PackageId: memberPackage.Id,
                CancelDate: null,
                CancelFee: 500000m,
                RefundAmount: 6000000m,
                RefundDate: null,
                RefundPaymentMethod: "CASH",
                Reason: "Khach chuyen cong tac",
                Note: null,
                TicketCode: null,
                SalesEmployeeId: null),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ContractTicketErrors.CancellationRefundExceedsPaid.Code, result.Error.Code);
    }

    [Fact]
    public async Task CreateCancellationTicket_BlocksCancelFee_WhenContractIsPendingSignature()
    {
        var memberId = Guid.NewGuid();
        var memberPackage = MemberPackage.Create(
            memberId,
            Guid.NewGuid(),
            3000000m,
            new DateOnly(2026, 12, 15),
            new DateOnly(2027, 3, 15),
            null,
            Guid.NewGuid());
        memberPackage.MarkPendingSignature();

        var memberPackageRepository = MethodStubProxy<IMemberPackageRepository>.Create((method, _) =>
            method.Name == nameof(IMemberPackageRepository.GetByIdAndMemberIdAsync)
                ? Task.FromResult<MemberPackage?>(memberPackage)
                : throw new NotImplementedException(method.Name));

        var handler = new CreateCancellationTicketCommandHandler(
            memberRepository: null!,
            memberPackageRepository: memberPackageRepository,
            cancellationRepository: null!,
            contractFreezeRepository: null!,
            contractRenewalRepository: null!,
            invoiceRepository: null!,
            expenseRepository: null!,
            currentUserService: null!,
            notificationService: null!,
            unitOfWork: null!);

        var result = await handler.Handle(
            new CreateCancellationTicketCommand(
                MemberId: memberId,
                PackageId: memberPackage.Id,
                CancelDate: null,
                CancelFee: 200000m,
                RefundAmount: 0m,
                RefundDate: null,
                RefundPaymentMethod: null,
                Reason: "Khach doi y truoc khi ky",
                Note: null,
                TicketCode: null,
                SalesEmployeeId: null),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ContractTicketErrors.CancellationInvalidAmount.Code, result.Error.Code);
    }

    public class MethodStubProxy<TInterface> : DispatchProxy where TInterface : class
    {
        private Func<MethodInfo, object?[]?, object?>? _interceptor;

        public static TInterface Create(Func<MethodInfo, object?[]?, object?> interceptor)
        {
            var proxy = DispatchProxy.Create<TInterface, MethodStubProxy<TInterface>>();
            ((MethodStubProxy<TInterface>)(object)proxy)._interceptor = interceptor;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod is null || _interceptor is null)
            {
                throw new InvalidOperationException();
            }

            return _interceptor(targetMethod, args);
        }
    }
}
