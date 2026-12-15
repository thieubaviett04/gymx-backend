using System.Reflection;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractCancellations.Commands.CreateCancellationTicket;
using GymX.Application.Modules.ContractRenewals.Commands.CancelRenewalTicket;
using GymX.Application.Modules.ContractRenewals.Commands.PayRenewalTicket;
using GymX.Application.Modules.ContractRenewals.Commands.RenewMemberPackage;
using GymX.Application.Modules.ContractRenewals.Commands.UpdateRenewalTicket;
using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Application.Modules.ContractTransfers.Commands.CancelTransferTicket;
using GymX.Application.Modules.ContractTransfers.Commands.TransferMemberPackage;
using GymX.Application.Modules.ContractTransfers.Commands.UpdateTransferTicket;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Application.Modules.Contracts.Commands.ActivateMemberPackage;
using GymX.Application.Modules.Contracts.Commands.PayContractTicket;
using GymX.Application.Modules.Contracts.Commands.PayMemberPackage;
using GymX.Application.Modules.Contracts.Commands.UpdateMemberPackage;
using GymX.Application.Modules.Contracts.DTOs.Request;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ElectronicContracts.Commands.RefreshPendingElectronicContract;
using GymX.Application.Modules.ElectronicContracts.Commands.RequestContractOtp;
using GymX.Application.Modules.ElectronicContracts.Commands.SendSigningLink;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Contracts;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Packages;
using GymX.Domain.Errors;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;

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
    public async Task RequestContractOtp_IssuesOtpForValidToken()
    {
        var contract = ElectronicContract.Create(
            ElectronicContractDocumentType.Registration,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "HD-TEST-001",
            "an.nguyen@example.com",
            ElectronicContractDefaults.CurrentTemplateVersion,
            "{}",
            "hashed-token",
            DateTime.UtcNow.AddHours(48));

        var eContractRepo = MethodStubProxy<IElectronicContractRepository>.Create((method, _) =>
            method.Name == nameof(IElectronicContractRepository.GetBySigningTokenHashAsync)
                ? Task.FromResult<ElectronicContract?>(contract)
                : throw new NotImplementedException(method.Name));

        var tokenService = MethodStubProxy<IElectronicContractTokenService>.Create((method, _) =>
            method.Name == nameof(IElectronicContractTokenService.HashToken)
                ? "hashed-token"
                : throw new NotImplementedException(method.Name));

        var templateBuilder = MethodStubProxy<IElectronicContractTemplateBuilder>.Create((method, _) =>
            method.Name == nameof(IElectronicContractTemplateBuilder.DeserializeSnapshot)
                ? null
                : throw new NotImplementedException(method.Name));

        var otpService = MethodStubProxy<IContractOtpService>.Create((method, _) =>
            method.Name == nameof(IContractOtpService.IssueOtpAsync)
                ? Task.FromResult(Result.Success(new ContractOtpDispatchResult("an***@example.com", DateTime.UtcNow.AddMinutes(5), 60)))
                : throw new NotImplementedException(method.Name));

        var dateTimeProvider = MethodStubProxy<IDateTimeProvider>.Create((method, _) =>
            method.Name == "get_UtcNow" ? DateTime.UtcNow : throw new NotImplementedException(method.Name));

        var otpHandler = new RequestContractOtpCommandHandler(
            eContractRepo, tokenService, templateBuilder, otpService, unitOfWork: null!, dateTimeProvider);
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
            method.Name == nameof(IMemberPackageRepository.ResolveRenewalTargetAsync)
                ? Task.FromResult<MemberPackage?>(memberPackage)
                : throw new NotImplementedException(method.Name));

        var handler = new RenewMemberPackageCommandHandler(
            memberRepository: memberRepository,
            memberPackageRepository: memberPackageRepository,
            packageRepository: null!,
            renewalHistoryRepository: null!,
            currentUserService: null!,
            notificationService: null!,
            unitOfWork: null!,
            employeeRepository: null!,
            electronicContractRepository: null!,
            snapshotRepository: null!,
            templateBuilder: null!,
            tokenService: null!,
            resendCooldownStore: null!,
            notificationDispatcher: null!,
            dateTimeProvider: null!);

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

        var sender = MethodStubProxy<ISender>.Create((method, args) =>
        {
            if (method.Name == nameof(ISender.Send) && args?[0] is RefreshPendingElectronicContractCommand)
            {
                refreshCalled = true;
                return Task.FromResult(Result.Success(new ElectronicContractSummaryDto { Status = "PENDING_SIGNATURE" }));
            }
            throw new NotImplementedException(method.Name);
        });

        var unitOfWork = MethodStubProxy<IUnitOfWork>.Create((method, args) =>
        {
            if (method.Name == nameof(IUnitOfWork.SaveChangesAsync))
                return Task.FromResult(1);
            if (method.Name == nameof(IUnitOfWork.ExecuteInTransactionAsync))
                return ((Func<Task>)args![0]!)();
            throw new NotImplementedException(method.Name);
        });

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
            sender: sender,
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
            method.Name == nameof(IInvoiceRepository.GetPaidCoreAmountByPackageIdAsync)
                ? Task.FromResult(6000000m)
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

    [Fact]
    public async Task PayContractTicket_BlocksPayment_WhenRenewalTicketIsPendingSignature()
    {
        var ticket = MemberPackageRenewalHistory.Create(
            "GH-20261215-0001",
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            "FROM_OLD_EXPIRY",
            new DateOnly(2026, 12, 15),
            new DateOnly(2026, 11, 15),
            new DateOnly(2026, 11, 15),
            new DateOnly(2026, 12, 15),
            new DateOnly(2027, 1, 15),
            1,
            0,
            0,
            1000000m,
            0m,
            0m,
            false,
            0m,
            0m,
            false,
            1000000m,
            0m,
            PaymentMethodType.Cash,
            Guid.NewGuid(),
            null,
            "INV-001",
            null,
            MemberPackageStatus.Active,
            RenewalTicketStatus.PendingSignature);

        var renewalRepo = MethodStubProxy<IContractRenewalRepository>.Create((method, _) =>
            method.Name == nameof(IContractRenewalRepository.GetByIdAsync)
                ? Task.FromResult<MemberPackageRenewalHistory?>(ticket)
                : throw new NotImplementedException(method.Name));

        var handler = new PayRenewalTicketCommandHandler(
            memberRepository: null!,
            memberPackageRepository: null!,
            renewalRepository: renewalRepo,
            invoiceRepository: null!,
            lifecycleService: null!,
            paymentService: null!,
            currentUserService: null!,
            notificationService: null!,
            unitOfWork: null!,
            electronicContractRepository: null!,
            dateTimeProvider: null!,
            sender: null!,
            logger: NullLogger<PayRenewalTicketCommandHandler>.Instance);

        var result = await handler.Handle(
            new PayRenewalTicketCommand(ticket.Id, PaymentMethodType.Cash, 1000000m),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ElectronicContractErrors.SignatureRequiredBeforePayment.Code, result.Error.Code);
    }

    [Fact]
    public async Task UpdateTransferTicket_BlocksEdit_WhenElectronicContractIsPartiallySigned()
    {
        var transferTicket = MemberPackageTransferHistory.Create(
            "CN-20261215-0001",
            Guid.NewGuid(),
            null,
            null,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateOnly(2026, 12, 15),
            "HD-NEW-001",
            30,
            null,
            1000000m,
            0m,
            1000000m,
            0m,
            new DateOnly(2026, 12, 15),
            new DateOnly(2027, 1, 14),
            200000m,
            "RECIPIENT",
            false,
            0m,
            0m,
            false,
            200000m,
            0m,
            PaymentMethodType.Cash,
            Guid.NewGuid(),
            null,
            true,
            null,
            null,
            TransferTicketStatus.PendingSignature);

        var eContract = ElectronicContract.Create(
            ElectronicContractDocumentType.Transfer,
            transferTicket.Id,
            transferTicket.SourceMemberId,
            transferTicket.TicketCode,
            "sender@example.com",
            ElectronicContractDefaults.CurrentTemplateVersion,
            "{}",
            "primary-hash",
            DateTime.UtcNow.AddHours(48),
            transferTicket.TargetMemberId,
            "recipient@example.com",
            "secondary-hash",
            DateTime.UtcNow.AddHours(48));

        eContract.RecordPrimarySignature(
            DateTime.UtcNow,
            DateTime.UtcNow,
            "contracts/signatures/primary.png",
            "127.0.0.1",
            "test-agent");

        Assert.Equal(ElectronicContractStatus.PartiallySigned, eContract.Status);

        var transferRepo = MethodStubProxy<IContractTransferRepository>.Create((method, _) =>
            method.Name == nameof(IContractTransferRepository.GetByIdAsync)
                ? Task.FromResult<MemberPackageTransferHistory?>(transferTicket)
                : throw new NotImplementedException(method.Name));

        var eContractRepo = MethodStubProxy<IElectronicContractRepository>.Create((method, _) =>
            method.Name == nameof(IElectronicContractRepository.GetByReferenceAsync)
                ? Task.FromResult<ElectronicContract?>(eContract)
                : throw new NotImplementedException(method.Name));

        var handler = new UpdateTransferTicketCommandHandler(
            transferRepo,
            notificationService: null!,
            unitOfWork: null!,
            electronicContractRepository: eContractRepo,
            sender: null!);

        var result = await handler.Handle(new UpdateTransferTicketCommand(transferTicket.Id, "SENDER"), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ElectronicContractErrors.ContractLockedAfterSigning.Code, result.Error.Code);
    }

    [Fact]
    public async Task CancelTransferTicket_RevokesPartiallySignedElectronicContract()
    {
        var transferTicket = MemberPackageTransferHistory.Create(
            "CN-20261215-0002",
            Guid.NewGuid(),
            null,
            null,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateOnly(2026, 12, 15),
            "HD-NEW-002",
            30,
            null,
            1000000m,
            0m,
            1000000m,
            0m,
            new DateOnly(2026, 12, 15),
            new DateOnly(2027, 1, 14),
            200000m,
            "RECIPIENT",
            false,
            0m,
            0m,
            false,
            200000m,
            0m,
            PaymentMethodType.Cash,
            null,
            null,
            true,
            null,
            null,
            TransferTicketStatus.PendingSignature);

        var eContract = ElectronicContract.Create(
            ElectronicContractDocumentType.Transfer,
            transferTicket.Id,
            transferTicket.SourceMemberId,
            transferTicket.TicketCode,
            "sender@example.com",
            ElectronicContractDefaults.CurrentTemplateVersion,
            "{}",
            "primary-hash-2",
            DateTime.UtcNow.AddHours(48),
            transferTicket.TargetMemberId,
            "recipient@example.com",
            "secondary-hash-2",
            DateTime.UtcNow.AddHours(48));

        eContract.RecordPrimarySignature(
            DateTime.UtcNow,
            DateTime.UtcNow,
            "contracts/signatures/primary2.png",
            "127.0.0.1",
            "test-agent");

        var transferRepo = MethodStubProxy<IContractTransferRepository>.Create((method, _) =>
        {
            if (method.Name == nameof(IContractTransferRepository.GetByIdAsync))
                return Task.FromResult<MemberPackageTransferHistory?>(transferTicket);
            if (method.Name == nameof(IContractTransferRepository.GetTransferTicketDetailAsync))
                return Task.FromResult<TransferTicketDetailDto?>(new TransferTicketDetailDto
                {
                    Id = transferTicket.Id,
                    TicketCode = transferTicket.TicketCode,
                    Status = TransferTicketStatus.Cancelled
                });
            throw new NotImplementedException(method.Name);
        });

        var eContractRepo = MethodStubProxy<IElectronicContractRepository>.Create((method, _) =>
        {
            if (method.Name == nameof(IElectronicContractRepository.GetByReferenceAsync))
                return Task.FromResult<ElectronicContract?>(eContract);
            if (method.Name == nameof(IElectronicContractRepository.Update))
                return null;
            throw new NotImplementedException(method.Name);
        });

        var lifecycleService = MethodStubProxy<IContractTicketLifecycleService>.Create((method, _) =>
        {
            if (method.Name == nameof(IContractTicketLifecycleService.RevertTransferOnCancelAsync))
            {
                transferTicket.Cancel("Ben nhan huy", "admin@gymx.vn");
                return Task.CompletedTask;
            }
            throw new NotImplementedException(method.Name);
        });

        var currentUser = MethodStubProxy<ICurrentUserService>.Create((method, _) =>
            method.Name == "get_Email" ? "admin@gymx.vn" : null);

        var notification = MethodStubProxy<INotificationService>.Create((method, _) =>
            method.Name == nameof(INotificationService.NotifyActivityAsync)
                ? Task.CompletedTask
                : throw new NotImplementedException(method.Name));

        var unitOfWork = MethodStubProxy<IUnitOfWork>.Create((method, args) =>
        {
            if (method.Name == nameof(IUnitOfWork.SaveChangesAsync))
                return Task.FromResult(1);
            if (method.Name == nameof(IUnitOfWork.ExecuteInTransactionAsync))
                return ((Func<Task>)args![0]!)();
            throw new NotImplementedException(method.Name);
        });

        var handler = new CancelTransferTicketCommandHandler(
            transferRepo,
            invoiceRepository: null!,
            lifecycleService,
            currentUser,
            notification,
            unitOfWork,
            electronicContractRepository: eContractRepo);

        var result = await handler.Handle(new CancelTransferTicketCommand(transferTicket.Id, "Ben nhan huy"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(TransferTicketStatus.Cancelled, transferTicket.Status);
        Assert.Equal(ElectronicContractStatus.Cancelled, eContract.Status);
    }

    [Fact]
    public async Task RenewMemberPackage_BlocksDuplicate_WhenPendingSignatureRenewalExists()
    {
        var member = Member.Create(Guid.NewGuid(), "MEM-301", new DateOnly(2026, 12, 1));
        var memberPackage = MemberPackage.Create(
            member.Id,
            Guid.NewGuid(),
            3000000m,
            new DateOnly(2026, 12, 1),
            new DateOnly(2027, 6, 1),
            null,
            Guid.NewGuid());
        memberPackage.Activate();

        var existingPending = MemberPackageRenewalHistory.Create(
            "GH-20261215-0099",
            memberPackage.Id,
            member.Id,
            1,
            "FROM_OLD_EXPIRY",
            new DateOnly(2026, 12, 15),
            memberPackage.StartDate,
            memberPackage.StartDate,
            memberPackage.EndDate,
            memberPackage.EndDate.AddMonths(1),
            1,
            0,
            0,
            1000000m,
            0m,
            0m,
            false,
            0m,
            0m,
            false,
            1000000m,
            0m,
            PaymentMethodType.Cash,
            null,
            null,
            null,
            null,
            MemberPackageStatus.Active,
            RenewalTicketStatus.PendingSignature);

        var memberRepo = MethodStubProxy<IMemberRepository>.Create((method, _) =>
            method.Name == nameof(IMemberRepository.GetByIdAsync)
                ? Task.FromResult<Member?>(member)
                : throw new NotImplementedException(method.Name));

        var packageRepo = MethodStubProxy<IMemberPackageRepository>.Create((method, _) =>
            method.Name == nameof(IMemberPackageRepository.ResolveRenewalTargetAsync)
                ? Task.FromResult<MemberPackage?>(memberPackage)
                : throw new NotImplementedException(method.Name));

        var renewalRepo = MethodStubProxy<IContractRenewalRepository>.Create((method, _) =>
            method.Name == nameof(IContractRenewalRepository.GetPendingByPackageIdAsync)
                ? Task.FromResult(new List<MemberPackageRenewalHistory> { existingPending })
                : throw new NotImplementedException(method.Name));

        var electronicContractRepo = MethodStubProxy<IElectronicContractRepository>.Create((method, _) =>
            method.Name == nameof(IElectronicContractRepository.HasUnsignedRegistrationContractAsync)
                ? Task.FromResult(false)
                : throw new NotImplementedException(method.Name));

        var handler = new RenewMemberPackageCommandHandler(
            memberRepo,
            packageRepo,
            packageRepository: null!,
            renewalHistoryRepository: renewalRepo,
            currentUserService: null!,
            notificationService: null!,
            unitOfWork: null!,
            employeeRepository: null!,
            electronicContractRepository: electronicContractRepo,
            snapshotRepository: null!,
            templateBuilder: null!,
            tokenService: null!,
            resendCooldownStore: null!,
            notificationDispatcher: null!,
            dateTimeProvider: null!);

        var result = await handler.Handle(
            new RenewMemberPackageCommand(
                MemberId: member.Id,
                PackageId: memberPackage.Id,
                Price: 1000000m,
                ExtensionMonths: 1,
                ExtensionDays: null,
                AdditionalSessions: null,
                PaymentMethod: PaymentMethodType.Cash,
                Note: null),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ElectronicContractErrors.PendingRenewalTicketExists.Code, result.Error.Code);
    }

    [Fact]
    public async Task TransferMemberPackage_BlocksDuplicate_WhenPendingSignatureTransferExists()
    {
        var sourceMemberId = Guid.NewGuid();
        var targetMemberId = Guid.NewGuid();
        var sourcePackage = MemberPackage.Create(
            sourceMemberId,
            Guid.NewGuid(),
            3000000m,
            new DateOnly(2026, 12, 1),
            new DateOnly(2027, 6, 1),
            null,
            Guid.NewGuid());
        sourcePackage.Activate();

        var existingPendingTransfer = MemberPackageTransferHistory.Create(
            "CN-20261215-0099",
            sourcePackage.Id,
            null,
            null,
            sourceMemberId,
            targetMemberId,
            new DateOnly(2026, 12, 15),
            "HD-NEW-099",
            90,
            null,
            3000000m,
            0m,
            3000000m,
            0m,
            new DateOnly(2026, 12, 15),
            new DateOnly(2027, 3, 15),
            200000m,
            "RECIPIENT",
            false,
            0m,
            0m,
            false,
            200000m,
            0m,
            PaymentMethodType.Cash,
            null,
            null,
            true,
            null,
            null,
            TransferTicketStatus.PendingSignature);

        var packageRepo = MethodStubProxy<IMemberPackageRepository>.Create((method, _) =>
            method.Name == nameof(IMemberPackageRepository.GetByIdAndMemberIdAsync)
                ? Task.FromResult<MemberPackage?>(sourcePackage)
                : throw new NotImplementedException(method.Name));

        var transferRepo = MethodStubProxy<IContractTransferRepository>.Create((method, _) =>
            method.Name == nameof(IContractTransferRepository.GetPendingBySourcePackageIdAsync)
                ? Task.FromResult(new List<MemberPackageTransferHistory> { existingPendingTransfer })
                : throw new NotImplementedException(method.Name));

        var electronicContractRepo = MethodStubProxy<IElectronicContractRepository>.Create((method, _) =>
            method.Name == nameof(IElectronicContractRepository.HasUnsignedRegistrationContractAsync)
                ? Task.FromResult(false)
                : throw new NotImplementedException(method.Name));

        var handler = new TransferMemberPackageCommandHandler(
            memberRepository: null!,
            memberPackageRepository: packageRepo,
            packageRepository: null!,
            trainerRepository: null!,
            invoiceRepository: null!,
            transferHistoryRepository: transferRepo,
            currentUserService: null!,
            notificationService: null!,
            unitOfWork: null!,
            employeeRepository: null!,
            electronicContractRepository: electronicContractRepo,
            snapshotRepository: null!,
            templateBuilder: null!,
            tokenService: null!,
            resendCooldownStore: null!,
            notificationDispatcher: null!,
            dateTimeProvider: null!);

        var result = await handler.Handle(
            new TransferMemberPackageCommand(sourceMemberId, sourcePackage.Id, targetMemberId, 200000m, "RECIPIENT"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ElectronicContractErrors.PendingTransferTicketExists.Code, result.Error.Code);
    }

    [Fact]
    public async Task CancelRenewalTicket_RevokesPendingElectronicContract_AndRevertsViaLifecycleService()
    {
        var memberPackage = MemberPackage.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            2000000m,
            new DateOnly(2026, 12, 1),
            new DateOnly(2027, 3, 1),
            null,
            Guid.NewGuid());
        memberPackage.Activate();

        var renewalTicket = MemberPackageRenewalHistory.Create(
            "GH-20261215-0010",
            memberPackage.Id,
            memberPackage.MemberId,
            1,
            RenewalTypeConstants.FromOldExpiry,
            new DateOnly(2026, 12, 15),
            memberPackage.StartDate,
            memberPackage.StartDate,
            memberPackage.EndDate,
            memberPackage.EndDate.AddMonths(1),
            1,
            0,
            0,
            1000000m,
            0m,
            0m,
            false,
            0m,
            0m,
            false,
            1000000m,
            0m,
            PaymentMethodType.Cash,
            null,
            null,
            null,
            null,
            MemberPackageStatus.Active,
            RenewalTicketStatus.PendingSignature);

        var electronicContract = ElectronicContract.Create(
            ElectronicContractDocumentType.Renewal,
            renewalTicket.Id,
            renewalTicket.MemberId,
            renewalTicket.TicketCode,
            "member@example.com",
            ElectronicContractDefaults.CurrentTemplateVersion,
            "{}",
            "renewal-hash-10",
            DateTime.UtcNow.AddHours(48));

        var revertCalled = false;

        var memberPackageRepo = MethodStubProxy<IMemberPackageRepository>.Create((method, _) =>
            method.Name == nameof(IMemberPackageRepository.GetByIdAsync)
                ? Task.FromResult<MemberPackage?>(memberPackage)
                : throw new NotImplementedException(method.Name));

        var renewalRepo = MethodStubProxy<IContractRenewalRepository>.Create((method, _) =>
        {
            if (method.Name == nameof(IContractRenewalRepository.GetByIdAsync))
                return Task.FromResult<MemberPackageRenewalHistory?>(renewalTicket);
            if (method.Name == nameof(IContractRenewalRepository.GetRenewalTicketDetailAsync))
                return Task.FromResult<RenewalTicketDetailDto?>(new RenewalTicketDetailDto
                {
                    Id = renewalTicket.Id,
                    TicketCode = renewalTicket.TicketCode,
                    Status = RenewalTicketStatus.Cancelled
                });
            throw new NotImplementedException(method.Name);
        });

        var electronicContractRepo = MethodStubProxy<IElectronicContractRepository>.Create((method, _) =>
        {
            if (method.Name == nameof(IElectronicContractRepository.GetByReferenceAsync))
                return Task.FromResult<ElectronicContract?>(electronicContract);
            if (method.Name == nameof(IElectronicContractRepository.Update))
                return null;
            throw new NotImplementedException(method.Name);
        });

        var lifecycleService = MethodStubProxy<IContractTicketLifecycleService>.Create((method, _) =>
        {
            if (method.Name == nameof(IContractTicketLifecycleService.RevertRenewalOnCancel))
            {
                revertCalled = true;
                renewalTicket.Cancel("Khach huy gia han", "admin@gymx.vn");
                return null;
            }
            throw new NotImplementedException(method.Name);
        });

        var currentUser = MethodStubProxy<ICurrentUserService>.Create((method, _) =>
            method.Name == "get_Email" ? "admin@gymx.vn" : null);

        var notification = MethodStubProxy<INotificationService>.Create((method, _) =>
            method.Name == nameof(INotificationService.NotifyActivityAsync)
                ? Task.CompletedTask
                : throw new NotImplementedException(method.Name));

        var unitOfWork = MethodStubProxy<IUnitOfWork>.Create((method, args) =>
        {
            if (method.Name == nameof(IUnitOfWork.SaveChangesAsync))
                return Task.FromResult(1);
            if (method.Name == nameof(IUnitOfWork.ExecuteInTransactionAsync))
                return ((Func<Task>)args![0]!)();
            throw new NotImplementedException(method.Name);
        });

        var handler = new CancelRenewalTicketCommandHandler(
            memberPackageRepo,
            renewalRepo,
            invoiceRepository: null!,
            lifecycleService,
            currentUser,
            notification,
            unitOfWork,
            electronicContractRepo);

        var result = await handler.Handle(
            new CancelRenewalTicketCommand(renewalTicket.Id, "Khach huy gia han"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(revertCalled);
        Assert.Equal(RenewalTicketStatus.Cancelled, renewalTicket.Status);
        Assert.Equal(ElectronicContractStatus.Cancelled, electronicContract.Status);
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
