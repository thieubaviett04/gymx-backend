using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Models;
using GymX.Application.Modules.ElectronicContracts.Commands.SendSigningLink;
using GymX.Application.Modules.ElectronicContracts.Commands.SignElectronicContract;
using GymX.Application.Modules.ElectronicContracts.EventHandlers;
using GymX.Application.Modules.Notifications.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using GymX.Domain.Events.Contracts;
using MediatR;
using GymX.Infrastructure.Options;
using GymX.Infrastructure.Services;
using GymX.Infrastructure.Services.ElectronicContracts;
using GymX.Infrastructure.Services.ElectronicContracts.Abstractions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GymX.Infrastructure.Tests.Services.ElectronicContracts;

public sealed class ElectronicContractPdfAndSigningTests : IDisposable
{
    private const string TinyValidPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

    private readonly string _tempDirectory;

    public ElectronicContractPdfAndSigningTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), $"gymx-econtract-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDirectory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void SignPdf_AndVerify_DetectsValidPdfAndSingleByteTampering()
    {
        var options = CreateSigningOptions();
        var templateBuilder = new ElectronicContractTemplateBuilder(options);
        var pdfGenerator = new ElectronicContractPdfGenerator();
        var digitalSigner = new PdfDigitalSigner(options);
        var certMeta = digitalSigner.GetActiveCertificateMetadata();

        var snapshot = templateBuilder.BuildRegistrationSnapshot(
            "HD-20261214-0001", new DateOnly(2026, 12, 14), "MEM-001", "Nguyễn Văn An", "an.nguyen@example.com",
            "0912345678", "001204012345", "47 Nguyễn Đức Cảnh, Tương Mai, Hà Nội", "Bình thường",
            "15/08/1998", "Nam", "Gói PT Thể Hình 30 Buổi", "PT-30", true, "Nguyễn Văn Hùng",
            new DateOnly(2026, 12, 15), new DateOnly(2027, 1, 14), 30, 0, 7, 2,
            9000000m, 10m, 0m, 8100000m, true, 10m, 810000m, 8910000m,
            "Ưu đãi tháng 12", "GYMX10", "Cam kết tập tối thiểu 3 buổi mỗi tuần.");

        var unsignedPdfBytes = pdfGenerator.GenerateContractPdf(new ElectronicContractPdfRenderRequest(
            snapshot, Convert.FromBase64String(TinyValidPngBase64), new DateTime(2026, 12, 14, 22, 30, 0),
            new DateTime(2026, 12, 14, 22, 29, 45), "127.0.0.1",
            "http://localhost:3000/vi/verify-contract?code=HD-20261214-0001",
            certMeta.CertificateSubject, certMeta.CertificateSerialNumber));

        AssertPdfSealingAndTamperDetection(digitalSigner, unsignedPdfBytes, snapshot.ContractNumber);
    }

    [Fact]
    public void SignRenewalPdf_AndVerify_DetectsValidPdfAndSingleByteTampering()
    {
        var options = CreateSigningOptions();
        var templateBuilder = new ElectronicContractTemplateBuilder(options);
        var pdfGenerator = new ElectronicContractPdfGenerator();
        var digitalSigner = new PdfDigitalSigner(options);
        var certMeta = digitalSigner.GetActiveCertificateMetadata();

        var snapshot = templateBuilder.BuildRenewalSnapshot(
            "GH-20261215-0001", "HD-20261115-0001", 1, new DateOnly(2026, 12, 15),
            "MEM-010", "Lê Minh Khoa", "khoa.le@example.com", "0912000111", "001200000010", "Hà Nội", "Tốt",
            "10/05/1995", "Nam", "Gói Tập Tiêu Chuẩn 3 Tháng", "STD-3M", false, null,
            new DateOnly(2026, 11, 15), new DateOnly(2027, 2, 15), new DateOnly(2026, 11, 15), new DateOnly(2027, 5, 15),
            3, 0, 0, 1800000m, 0m, 100000m, 1700000m, true, 10m, 170000m, 1870000m, "Gia hạn thêm 3 tháng");

        var unsignedPdfBytes = pdfGenerator.GenerateContractPdf(new ElectronicContractPdfRenderRequest(
            snapshot, Convert.FromBase64String(TinyValidPngBase64), new DateTime(2026, 12, 15, 9, 0, 0),
            new DateTime(2026, 12, 15, 8, 59, 0), "127.0.0.1",
            "http://localhost:3000/vi/verify-contract?code=GH-20261215-0001",
            certMeta.CertificateSubject, certMeta.CertificateSerialNumber));

        AssertPdfSealingAndTamperDetection(digitalSigner, unsignedPdfBytes, snapshot.ContractNumber);
    }

    [Fact]
    public void SignTransferThreePartyPdf_AndVerify_DetectsValidPdfAndSingleByteTampering()
    {
        var options = CreateSigningOptions();
        var templateBuilder = new ElectronicContractTemplateBuilder(options);
        var pdfGenerator = new ElectronicContractPdfGenerator();
        var digitalSigner = new PdfDigitalSigner(options);
        var certMeta = digitalSigner.GetActiveCertificateMetadata();

        var snapshot = BuildSampleTransferSnapshot(templateBuilder, "CN-20261215-0001");
        var signaturePng = Convert.FromBase64String(TinyValidPngBase64);

        var unsignedPdfBytes = pdfGenerator.GenerateContractPdf(new ElectronicContractPdfRenderRequest(
            snapshot, signaturePng, new DateTime(2026, 12, 15, 10, 30, 0),
            new DateTime(2026, 12, 15, 10, 25, 0), "127.0.0.1",
            "http://localhost:3000/vi/verify-contract?code=CN-20261215-0001",
            certMeta.CertificateSubject, certMeta.CertificateSerialNumber,
            signaturePng, new DateTime(2026, 12, 15, 10, 28, 0),
            new DateTime(2026, 12, 15, 10, 26, 0), new DateTime(2026, 12, 15, 10, 30, 0)));

        AssertPdfSealingAndTamperDetection(digitalSigner, unsignedPdfBytes, snapshot.ContractNumber);
    }

    [Fact]
    public async Task OtpService_InvalidatesAfterFiveFailedAttempts()
    {
        var cache = new MemoryDistributedCache(Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions()));
        var fakeComposer = new CapturingOtpEmailComposer();
        var otpService = new ContractOtpService(cache, fakeComposer, new FakeDateTimeProvider());
        var contractId = Guid.NewGuid();

        var issueResult = await otpService.IssueOtpAsync(contractId, "HD-20261214-0002", "Trần Minh Anh", "minhanh@example.com");
        Assert.True(issueResult.IsSuccess);
        Assert.Equal(6, fakeComposer.LastOtpCode?.Length);

        var cooldownResult = await otpService.IssueOtpAsync(contractId, "HD-20261214-0002", "Trần Minh Anh", "minhanh@example.com");
        Assert.False(cooldownResult.IsSuccess);
        Assert.Equal(ElectronicContractErrors.OtpCooldownActive.Code, cooldownResult.Error.Code);

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var wrongAttempt = await otpService.VerifyOtpAsync(contractId, "000000");
            Assert.False(wrongAttempt.IsSuccess);
            Assert.Equal(ElectronicContractErrors.OtpInvalid.Code, wrongAttempt.Error.Code);
        }

        var fifthWrongAttempt = await otpService.VerifyOtpAsync(contractId, "000000");
        Assert.False(fifthWrongAttempt.IsSuccess);
        Assert.Equal(ElectronicContractErrors.OtpMaxAttemptsExceeded.Code, fifthWrongAttempt.Error.Code);

        var afterLockout = await otpService.VerifyOtpAsync(contractId, fakeComposer.LastOtpCode!);
        Assert.False(afterLockout.IsSuccess);
        Assert.Equal(ElectronicContractErrors.OtpNotFoundOrExpired.Code, afterLockout.Error.Code);
    }

    [Fact]
    public async Task OtpService_IsolatesPrimaryAndSecondarySigners_ForSameContract()
    {
        var cache = new MemoryDistributedCache(Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions()));
        var fakeComposer = new CapturingOtpEmailComposer();
        var otpService = new ContractOtpService(cache, fakeComposer, new FakeDateTimeProvider());
        var contractId = Guid.NewGuid();

        var primaryIssue = await otpService.IssueOtpAsync(
            contractId, "CN-20261215-0002", "Bên Chuyển", "sender@example.com",
            CancellationToken.None, ElectronicContractSignerRole.Primary, ElectronicContractDocumentType.Transfer);
        var primaryOtp = fakeComposer.LastOtpCode!;

        var secondaryIssue = await otpService.IssueOtpAsync(
            contractId, "CN-20261215-0002", "Bên Nhận", "recipient@example.com",
            CancellationToken.None, ElectronicContractSignerRole.Secondary, ElectronicContractDocumentType.Transfer);
        var secondaryOtp = fakeComposer.LastOtpCode!;

        Assert.True(primaryIssue.IsSuccess);
        Assert.True(secondaryIssue.IsSuccess);

        var wrongRoleVerify = await otpService.VerifyOtpAsync(
            contractId, secondaryOtp == primaryOtp ? "000000" : secondaryOtp,
            CancellationToken.None, ElectronicContractSignerRole.Primary);
        Assert.False(wrongRoleVerify.IsSuccess);

        Assert.True((await otpService.VerifyOtpAsync(contractId, primaryOtp, CancellationToken.None, ElectronicContractSignerRole.Primary)).IsSuccess);
        Assert.True((await otpService.VerifyOtpAsync(contractId, secondaryOtp, CancellationToken.None, ElectronicContractSignerRole.Secondary)).IsSuccess);
    }

    [Fact]
    public async Task TransferDualSigning_ConcurrentRequests_SerializesCleanlyWithoutRaceCondition()
    {
        var options = CreateSigningOptions();
        var dateTimeProvider = new FakeDateTimeProvider();
        var templateBuilder = new ElectronicContractTemplateBuilder(options);
        var tokenService = new ElectronicContractTokenService(options);
        var pdfGenerator = new ElectronicContractPdfGenerator();
        var digitalSigner = new PdfDigitalSigner(options);
        var privateStorage = new PrivateContractStorage(options);
        var cache = new MemoryDistributedCache(Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions()));
        var emailComposer = new CapturingOtpEmailComposer();
        var otpService = new ContractOtpService(cache, emailComposer, dateTimeProvider);

        var transferTicket = CreateTransferTicket(totalAmount: 200000m);
        var snapshot = BuildSampleTransferSnapshot(templateBuilder, transferTicket.TicketCode);
        var primaryToken = tokenService.GenerateToken(dateTimeProvider.UtcNow);
        var secondaryToken = tokenService.GenerateToken(dateTimeProvider.UtcNow);

        var contract = ElectronicContract.Create(
            ElectronicContractDocumentType.Transfer, transferTicket.Id, transferTicket.SourceMemberId,
            snapshot.ContractNumber, "sender@example.com", snapshot.TemplateVersion,
            templateBuilder.SerializeSnapshot(snapshot), primaryToken.TokenHash, primaryToken.ExpiresAtUtc,
            transferTicket.TargetMemberId, "recipient@example.com", secondaryToken.TokenHash, secondaryToken.ExpiresAtUtc);

        await otpService.IssueOtpAsync(contract.Id, contract.ContractNumber, snapshot.MemberFullName, contract.MemberEmail,
            CancellationToken.None, ElectronicContractSignerRole.Primary, ElectronicContractDocumentType.Transfer);
        var primaryOtp = emailComposer.LastOtpCode!;

        await otpService.IssueOtpAsync(contract.Id, contract.ContractNumber, snapshot.SecondaryMemberFullName!, contract.SecondaryMemberEmail!,
            CancellationToken.None, ElectronicContractSignerRole.Secondary, ElectronicContractDocumentType.Transfer);
        var secondaryOtp = emailComposer.LastOtpCode!;

        var transferRepo = StubProxy<IContractTransferRepository>.Create((method, _) =>
            method.Name == nameof(IContractTransferRepository.GetByIdAsync)
                ? Task.FromResult<MemberPackageTransferHistory?>(transferTicket)
                : null);

        var contractRepo = new InMemoryElectronicContractRepository(contract);
        var unitOfWork = new InMemoryUnitOfWork(
            contract,
            new TransitionTransferTicketOnContractSignedHandler(transferRepo, null!, null!));
        var realtimeNotifier = new RecordingRealtimeNotifier();
        var serviceCollection = new ServiceCollection();
        serviceCollection.AddScoped<IElectronicContractEmailComposer, CapturingOtpEmailComposer>();
        using var serviceProvider = serviceCollection.BuildServiceProvider();

        var notificationDispatcher = new ElectronicContractNotificationDispatcher(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            realtimeNotifier,
            new NoOpNotificationService(),
            NullLogger<ElectronicContractNotificationDispatcher>.Instance);

        var lockProvider = new ElectronicContractLockRegistry();
        var pdfSealingService = new ContractPdfSealingService(pdfGenerator, digitalSigner, privateStorage, dateTimeProvider);
        var signHandler = new SignElectronicContractCommandHandler(
            contractRepo, templateBuilder, tokenService, privateStorage, pdfSealingService,
            otpService, lockProvider, notificationDispatcher, unitOfWork, dateTimeProvider);

        var dataUrlPng = $"data:image/png;base64,{TinyValidPngBase64}";
        var results = await Task.WhenAll(
            signHandler.Handle(new SignElectronicContractCommand(primaryToken.RawToken, primaryOtp, dataUrlPng, true, "127.0.0.1", "PrimaryBrowser"), CancellationToken.None),
            signHandler.Handle(new SignElectronicContractCommand(secondaryToken.RawToken, secondaryOtp, dataUrlPng, true, "127.0.0.2", "SecondaryBrowser"), CancellationToken.None));

        Assert.All(results, result => Assert.True(result.IsSuccess));
        Assert.Equal(ElectronicContractStatus.Signed, contract.Status);
        Assert.Equal(TransferTicketStatus.PendingPayment, transferTicket.Status);
        Assert.True(contract.HasPrimarySigned());
        Assert.True(contract.HasSecondarySigned());
        Assert.Equal(1, realtimeNotifier.PartialEvents);
        Assert.Equal(1, realtimeNotifier.SignedEvents);

        var savedPdfBytes = await privateStorage.ReadFileAsync(contract.SignedPdfStoragePath!);
        Assert.NotNull(savedPdfBytes);
        var verification = digitalSigner.VerifyPdf(savedPdfBytes!);
        Assert.True(verification.IsCryptographicallyValid);
        Assert.True(verification.MatchesConfiguredCertificate);
    }

    [Fact]
    public async Task TransferDualSigning_PartiallySignedResend_PreservesFirstSignerAndIsolatesSmtpFailureOnZeroFeeActivation()
    {
        var options = CreateSigningOptions();
        var dateTimeProvider = new FakeDateTimeProvider();
        var templateBuilder = new ElectronicContractTemplateBuilder(options);
        var tokenService = new ElectronicContractTokenService(options);
        var pdfGenerator = new ElectronicContractPdfGenerator();
        var digitalSigner = new PdfDigitalSigner(options);
        var privateStorage = new PrivateContractStorage(options);
        var cache = new MemoryDistributedCache(Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions()));
        var emailComposer = new CapturingOtpEmailComposer();
        var otpService = new ContractOtpService(cache, emailComposer, dateTimeProvider);

        var sourcePackage = MemberPackage.Create(
            Guid.NewGuid(), Guid.NewGuid(), 2000000m,
            new DateOnly(2026, 11, 1), new DateOnly(2027, 1, 29), null, Guid.NewGuid());
        sourcePackage.Activate();

        var transferTicket = CreateTransferTicket(totalAmount: 0m, sourcePackageId: sourcePackage.Id, sourceMemberId: sourcePackage.MemberId);
        var frozenSnapshot = BuildSampleTransferSnapshot(templateBuilder, transferTicket.TicketCode);
        var frozenSnapshotJson = templateBuilder.SerializeSnapshot(frozenSnapshot);
        var primaryToken = tokenService.GenerateToken(dateTimeProvider.UtcNow);
        var initialSecondaryToken = tokenService.GenerateToken(dateTimeProvider.UtcNow);

        var contract = ElectronicContract.Create(
            ElectronicContractDocumentType.Transfer, transferTicket.Id, transferTicket.SourceMemberId,
            transferTicket.TicketCode, "sender@example.com", frozenSnapshot.TemplateVersion,
            frozenSnapshotJson, primaryToken.TokenHash, primaryToken.ExpiresAtUtc,
            transferTicket.TargetMemberId, "recipient@example.com", initialSecondaryToken.TokenHash, initialSecondaryToken.ExpiresAtUtc);

        var contractRepo = new InMemoryElectronicContractRepository(contract);

        var serviceCollection = new ServiceCollection();
        serviceCollection.AddScoped<IElectronicContractEmailComposer, ThrowingPdfEmailComposer>();
        using var serviceProvider = serviceCollection.BuildServiceProvider();
        var notificationDispatcher = new ElectronicContractNotificationDispatcher(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            new RecordingRealtimeNotifier(),
            new NoOpNotificationService(),
            NullLogger<ElectronicContractNotificationDispatcher>.Instance);

        var createdPackages = new List<MemberPackage>();
        var memberPackageRepo = StubProxy<IMemberPackageRepository>.Create((method, args) =>
        {
            if (method.Name == nameof(IMemberPackageRepository.GetByIdAsync))
                return Task.FromResult<MemberPackage?>(sourcePackage);
            if (method.Name == nameof(IMemberPackageRepository.AddAsync))
            {
                createdPackages.Add((MemberPackage)args![0]!);
                return Task.CompletedTask;
            }
            if (method.Name == nameof(IMemberPackageRepository.Update))
                return null;
            throw new NotImplementedException(method.Name);
        });
        var freezeRepo = StubProxy<IContractFreezeRepository>.Create((method, _) =>
            method.Name == nameof(IContractFreezeRepository.GetPendingOrScheduledByPackageIdAsync)
                ? Task.FromResult(new List<MemberPackageFreezeHistory>())
                : throw new NotImplementedException(method.Name));
        var transferRepo = StubProxy<IContractTransferRepository>.Create((method, _) =>
            method.Name == nameof(IContractTransferRepository.GetByIdAsync)
                ? Task.FromResult<MemberPackageTransferHistory?>(transferTicket)
                : null);

        var lifecycleService = new ContractTicketLifecycleService(memberPackageRepo, freezeRepo, dateTimeProvider);
        var unitOfWork = new InMemoryUnitOfWork(
            contract,
            new TransitionTransferTicketOnContractSignedHandler(transferRepo, memberPackageRepo, lifecycleService));
        var lockProvider = new ElectronicContractLockRegistry();
        var pdfSealingService = new ContractPdfSealingService(pdfGenerator, digitalSigner, privateStorage, dateTimeProvider);
        var signHandler = new SignElectronicContractCommandHandler(
            contractRepo, templateBuilder, tokenService, privateStorage, pdfSealingService,
            otpService, lockProvider, notificationDispatcher, unitOfWork, dateTimeProvider);

        await otpService.IssueOtpAsync(contract.Id, contract.ContractNumber, frozenSnapshot.MemberFullName, contract.MemberEmail,
            CancellationToken.None, ElectronicContractSignerRole.Primary, ElectronicContractDocumentType.Transfer);
        var primaryOtp = emailComposer.LastOtpCode!;

        var firstSign = await signHandler.Handle(
            new SignElectronicContractCommand(primaryToken.RawToken, primaryOtp, $"data:image/png;base64,{TinyValidPngBase64}", true, "127.0.0.1", "Primary"),
            CancellationToken.None);
        Assert.True(firstSign.IsSuccess);
        Assert.Equal(ElectronicContractStatus.PartiallySigned, contract.Status);
        var preservedPrimaryHash = contract.SigningTokenHash;
        var preservedPrimarySignedAt = contract.PrimarySignedAtUtc;

        var stubSnapshotRepository = new StubSnapshotRepository(new LoadedContractTransferContext(
            transferTicket, sourcePackage,
            BuildSampleTransferSnapshot(templateBuilder, "CHANGED-SHOULD-NOT-OVERWRITE"),
            "sender@example.com", frozenSnapshot.MemberFullName, "MEM-B",
            "recipient@example.com", frozenSnapshot.SecondaryMemberFullName!, "MEM-C",
            frozenSnapshot.PackageName));

        var cooldown = new ElectronicContractResendCooldown(cache);
        var resendHandler = new SendSigningLinkCommandHandler(
            contractRepo, stubSnapshotRepository, templateBuilder, tokenService,
            lockProvider, cooldown, notificationDispatcher, unitOfWork, dateTimeProvider);

        var resendPrimary = await resendHandler.Handle(
            new SendSigningLinkCommand(transferTicket.Id, ElectronicContractDocumentType.Transfer, ElectronicContractSignerRole.Primary),
            CancellationToken.None);
        Assert.False(resendPrimary.IsSuccess);
        Assert.Equal(ElectronicContractErrors.SignerAlreadySigned.Code, resendPrimary.Error.Code);

        var resendSecondary = await resendHandler.Handle(
            new SendSigningLinkCommand(transferTicket.Id, ElectronicContractDocumentType.Transfer, ElectronicContractSignerRole.Secondary),
            CancellationToken.None);
        Assert.True(resendSecondary.IsSuccess);
        Assert.Equal(ElectronicContractStatus.PartiallySigned, contract.Status);
        Assert.Equal(preservedPrimaryHash, contract.SigningTokenHash);
        Assert.Equal(preservedPrimarySignedAt, contract.PrimarySignedAtUtc);
        Assert.Equal(frozenSnapshotJson, contract.ContractSnapshotJson);
        Assert.NotEqual(initialSecondaryToken.TokenHash, contract.SecondarySigningTokenHash);

        var newSecondaryToken = resendSecondary.Value.SecondarySigningUrl!.Split('/').Last();
        await otpService.IssueOtpAsync(contract.Id, contract.ContractNumber, frozenSnapshot.SecondaryMemberFullName!, contract.SecondaryMemberEmail!,
            CancellationToken.None, ElectronicContractSignerRole.Secondary, ElectronicContractDocumentType.Transfer);
        var secondaryOtp = emailComposer.LastOtpCode!;

        var secondSign = await signHandler.Handle(
            new SignElectronicContractCommand(newSecondaryToken, secondaryOtp, $"data:image/png;base64,{TinyValidPngBase64}", true, "127.0.0.2", "Secondary"),
            CancellationToken.None);

        Assert.True(secondSign.IsSuccess);
        Assert.True(secondSign.Value.IsFullySigned);
        Assert.Equal(ElectronicContractStatus.Signed, contract.Status);
        Assert.Equal(TransferTicketStatus.AutoApproved, transferTicket.Status);
        Assert.Equal(MemberPackageStatus.TransferredOut, sourcePackage.Status);
        Assert.Single(createdPackages);
        Assert.Equal(MemberPackageStatus.Active, createdPackages[0].Status);
    }

    private IOptions<DigitalSigningOptions> CreateSigningOptions() =>
        Microsoft.Extensions.Options.Options.Create(new DigitalSigningOptions
        {
            CertificatePath = Path.Combine(_tempDirectory, "test-signing.pfx"),
            CertificatePassword = "TestSigningPassword#2026",
            AutoGenerateDevCertificate = true,
            PrivateStorageRoot = Path.Combine(_tempDirectory, "storage")
        });

    private static MemberPackageTransferHistory CreateTransferTicket(
        decimal totalAmount,
        Guid? sourcePackageId = null,
        Guid? sourceMemberId = null) =>
        MemberPackageTransferHistory.Create(
            "CN-TEST-001", sourcePackageId ?? Guid.NewGuid(), null, null,
            sourceMemberId ?? Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 12, 15),
            "HD-NEW-001", 45, null, 2000000m, 500000m, 1500000m, 0m,
            new DateOnly(2026, 12, 15), new DateOnly(2027, 1, 29),
            totalAmount, TransferFeePayer.Recipient, false, 0m, 0m, false,
            totalAmount, 0m, PaymentMethodType.Cash, null, null, true, null, null,
            TransferTicketStatus.PendingSignature);

    private static ElectronicContractSnapshot BuildSampleTransferSnapshot(
        ElectronicContractTemplateBuilder templateBuilder,
        string ticketCode) =>
        templateBuilder.BuildTransferSnapshot(
            ticketCode, "HD-20261101-0001", "HD-20261215-0002", new DateOnly(2026, 12, 15),
            "MEM-B", "Nguyễn Văn B", "sender@example.com", "0912000222", "001200000002", "Hà Nội", "Bình thường",
            "MEM-C", "Trần Thị C", "recipient@example.com", "0912000333", "001200000003", "Hà Nội", "Bình thường",
            "Gói Tập Gold 6 Tháng", "GOLD-6M", false, null, null,
            new DateOnly(2026, 12, 15), new DateOnly(2027, 2, 15), 62, null,
            200000m, 0m, 0m, TransferFeePayer.Recipient, false, 0m, 0m, 200000m, "Chuyển nhượng 3 bên");

    private static void AssertPdfSealingAndTamperDetection(
        PdfDigitalSigner digitalSigner,
        byte[] unsignedPdfBytes,
        string contractNumber)
    {
        Assert.True(unsignedPdfBytes.Length > 1000);
        var unsignedHash = digitalSigner.ComputeSha256Hex(unsignedPdfBytes);
        var signedResult = digitalSigner.SignPdf(unsignedPdfBytes, contractNumber, "Ký số GymX", "Hà Nội");

        Assert.NotEqual(unsignedHash, signedResult.DocumentHashSha256);
        Assert.Equal(digitalSigner.ComputeSha256Hex(signedResult.SignedPdfBytes), signedResult.DocumentHashSha256);

        var validVerification = digitalSigner.VerifyPdf(signedResult.SignedPdfBytes);
        Assert.True(validVerification.HasDigitalSignature);
        Assert.True(validVerification.IsCryptographicallyValid);
        Assert.True(validVerification.MatchesConfiguredCertificate);

        var tamperedBytes = (byte[])signedResult.SignedPdfBytes.Clone();
        var streamIndex = Encoding.ASCII.GetString(tamperedBytes).IndexOf("stream", StringComparison.Ordinal);
        tamperedBytes[streamIndex > 0 ? streamIndex + 20 : tamperedBytes.Length / 2] ^= 0xFF;

        var tamperedVerification = digitalSigner.VerifyPdf(tamperedBytes);
        Assert.NotEqual(signedResult.DocumentHashSha256, tamperedVerification.ComputedHashSha256);
        Assert.False(tamperedVerification.IsCryptographicallyValid);
    }

    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        public DateTime UtcNow { get; set; } = DateTime.UtcNow;
    }

    private sealed class CapturingOtpEmailComposer : IElectronicContractEmailComposer
    {
        public string? LastOtpCode { get; private set; }

        public Task<bool> SendSigningInvitationAsync(string memberEmail, string memberFullName, string contractNumber, string packageName, decimal finalTotalAmount, string signingUrl, DateTime expiresAtUtc, CancellationToken cancellationToken = default, string documentType = ElectronicContractDocumentType.Registration, string? signerRoleLabel = null) =>
            Task.FromResult(true);

        public Task<bool> SendOtpEmailAsync(string memberEmail, string memberFullName, string contractNumber, string otpCode, DateTime expiresAtUtc, CancellationToken cancellationToken = default, string documentType = ElectronicContractDocumentType.Registration)
        {
            LastOtpCode = otpCode;
            return Task.FromResult(true);
        }

        public Task<bool> SendSignedContractPdfAsync(string memberEmail, string memberFullName, string contractNumber, string packageName, DateTime signedAtUtc, string documentHashSha256, string verifyUrl, byte[] signedPdfBytes, CancellationToken cancellationToken = default, string documentType = ElectronicContractDocumentType.Registration) =>
            Task.FromResult(true);
    }

    private sealed class ThrowingPdfEmailComposer : IElectronicContractEmailComposer
    {
        public Task<bool> SendSigningInvitationAsync(string memberEmail, string memberFullName, string contractNumber, string packageName, decimal finalTotalAmount, string signingUrl, DateTime expiresAtUtc, CancellationToken cancellationToken = default, string documentType = ElectronicContractDocumentType.Registration, string? signerRoleLabel = null) =>
            throw new InvalidOperationException("Simulated SMTP outage");

        public Task<bool> SendOtpEmailAsync(string memberEmail, string memberFullName, string contractNumber, string otpCode, DateTime expiresAtUtc, CancellationToken cancellationToken = default, string documentType = ElectronicContractDocumentType.Registration) =>
            Task.FromResult(true);

        public Task<bool> SendSignedContractPdfAsync(string memberEmail, string memberFullName, string contractNumber, string packageName, DateTime signedAtUtc, string documentHashSha256, string verifyUrl, byte[] signedPdfBytes, CancellationToken cancellationToken = default, string documentType = ElectronicContractDocumentType.Registration) =>
            throw new InvalidOperationException("Simulated SMTP failure after DB commit");
    }

    private sealed class InMemoryElectronicContractRepository(ElectronicContract initialContract) : IElectronicContractRepository
    {
        private readonly List<ElectronicContract> _contracts = [initialContract];

        public Task<ElectronicContract?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(_contracts.FirstOrDefault(c => c.Id == id));
        public Task<IReadOnlyList<ElectronicContract>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ElectronicContract>>(_contracts);
        public Task<IReadOnlyList<ElectronicContract>> FindAsync(Expression<Func<ElectronicContract, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ElectronicContract>>(_contracts.Where(predicate.Compile()).ToList());
        public Task<ElectronicContract?> FirstOrDefaultAsync(Expression<Func<ElectronicContract, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(_contracts.FirstOrDefault(predicate.Compile()));
        public Task<int> CountAsync(Expression<Func<ElectronicContract, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(_contracts.Count(predicate.Compile()));
        public Task<bool> AnyAsync(Expression<Func<ElectronicContract, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(_contracts.Any(predicate.Compile()));
        public Task AddAsync(ElectronicContract entity, CancellationToken cancellationToken = default) { _contracts.Add(entity); return Task.CompletedTask; }
        public Task AddRangeAsync(IEnumerable<ElectronicContract> entities, CancellationToken cancellationToken = default) { _contracts.AddRange(entities); return Task.CompletedTask; }
        public void Update(ElectronicContract entity) { }
        public void Delete(ElectronicContract entity) => _contracts.Remove(entity);
        public Task<ElectronicContract?> GetBySigningTokenHashAsync(string signingTokenHash, CancellationToken cancellationToken = default) =>
            Task.FromResult(_contracts.FirstOrDefault(c => c.SigningTokenHash == signingTokenHash || c.SecondarySigningTokenHash == signingTokenHash));
        public Task<ElectronicContract?> GetByReferenceAsync(string documentType, Guid referenceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_contracts.FirstOrDefault(c => c.DocumentType == documentType && c.ReferenceId == referenceId));
        public Task<ElectronicContract?> GetByContractNumberAsync(string contractNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult(_contracts.FirstOrDefault(c => c.ContractNumber == contractNumber));
        public Task<ElectronicContract?> GetByDocumentHashAsync(string documentHashSha256, CancellationToken cancellationToken = default) =>
            Task.FromResult(_contracts.FirstOrDefault(c => c.DocumentHashSha256 == documentHashSha256));
        public Task<bool> HasUnsignedRegistrationContractAsync(Guid memberPackageId, CancellationToken cancellationToken = default) =>
            HasUnsignedContractAsync(ElectronicContractDocumentType.Registration, memberPackageId, cancellationToken);
        public Task<bool> HasSignedRegistrationContractAsync(Guid memberPackageId, CancellationToken cancellationToken = default) =>
            HasSignedContractAsync(ElectronicContractDocumentType.Registration, memberPackageId, cancellationToken);
        public Task<bool> HasUnsignedContractAsync(string documentType, Guid referenceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_contracts.Any(c => c.DocumentType == documentType && c.ReferenceId == referenceId && !c.IsSigned() && !c.IsCancelled()));
        public Task<bool> HasSignedContractAsync(string documentType, Guid referenceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_contracts.Any(c => c.DocumentType == documentType && c.ReferenceId == referenceId && c.IsSigned()));
        public Task ReloadAsync(ElectronicContract contract, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class InMemoryUnitOfWork(
        AggregateRoot? trackedAggregate = null,
        params INotificationHandler<DomainEventNotification<ElectronicContractSignedDomainEvent>>[] handlers) : IUnitOfWork
    {
        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (trackedAggregate is not null && trackedAggregate.DomainEvents.Count > 0)
            {
                var events = trackedAggregate.DomainEvents.ToList();
                trackedAggregate.ClearDomainEvents();
                foreach (var domainEvent in events)
                {
                    if (domainEvent is ElectronicContractSignedDomainEvent signedEvent)
                    {
                        var notification = new DomainEventNotification<ElectronicContractSignedDomainEvent>(signedEvent);
                        foreach (var handler in handlers)
                            await handler.Handle(notification, cancellationToken);
                    }
                }
            }

            return 1;
        }
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default) => action();
    }

    private sealed class RecordingRealtimeNotifier : IContractRealtimeNotifier
    {
        public int PartialEvents { get; private set; }
        public int SignedEvents { get; private set; }

        public Task NotifyContractSigningRequestedAsync(ContractSigningDisplayPayload payload, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyContractPartiallySignedAsync(ContractSignedRealtimePayload payload, CancellationToken cancellationToken = default) { PartialEvents++; return Task.CompletedTask; }
        public Task NotifyContractSignedAsync(ContractSignedRealtimePayload payload, CancellationToken cancellationToken = default) { SignedEvents++; return Task.CompletedTask; }
    }

    private sealed class NoOpNotificationService : INotificationService
    {
        public Task<NotificationDto> SendNotificationAsync(Guid userId, string title, string content, string notificationType, CancellationToken cancellationToken = default) =>
            Task.FromResult(new NotificationDto());
        public Task<IReadOnlyList<NotificationDto>> SendBatchNotificationsAsync(IEnumerable<Guid> userIds, string title, string content, string notificationType, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NotificationDto>>([]);
        public Task<IReadOnlyList<NotificationDto>> SendToRoleAsync(string roleCode, string title, string content, string notificationType, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NotificationDto>>([]);
        public Task<IReadOnlyList<NotificationDto>> SendToAdminsAsync(string title, string content, string notificationType, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NotificationDto>>([]);
        public Task NotifyActivityAsync(string title, string actionDescription, string notificationType = NotificationType.System, IEnumerable<Guid>? additionalRecipientUserIds = null, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class StubSnapshotRepository(LoadedContractTransferContext transferContext)
        : IElectronicContractSnapshotRepository
    {
        public Task<Result<LoadedContractRegistrationContext>> LoadForMemberPackageAsync(Guid memberPackageId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
        public Task<Result<LoadedContractRenewalContext>> LoadForRenewalTicketAsync(Guid renewalTicketId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
        public Task<Result<LoadedContractRenewalContext>> LoadForRenewalEntityAsync(MemberPackageRenewalHistory renewalTicket, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
        public Task<Result<LoadedContractTransferContext>> LoadForTransferTicketAsync(Guid transferTicketId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(transferContext));
        public Task<Result<LoadedContractTransferContext>> LoadForTransferEntityAsync(MemberPackageTransferHistory transferTicket, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(transferContext));
    }

    public class StubProxy<TInterface> : DispatchProxy where TInterface : class
    {
        private Func<MethodInfo, object?[]?, object?>? _interceptor;

        public static TInterface Create(Func<MethodInfo, object?[]?, object?> interceptor)
        {
            var proxy = DispatchProxy.Create<TInterface, StubProxy<TInterface>>();
            ((StubProxy<TInterface>)(object)proxy)._interceptor = interceptor;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            _interceptor!(targetMethod!, args);
    }
}
