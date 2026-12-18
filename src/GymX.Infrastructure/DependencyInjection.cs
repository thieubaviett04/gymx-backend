using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Ai;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Infrastructure.Options;
using GymX.Infrastructure.Persistence;
using GymX.Infrastructure.Persistence.Interceptors;
using GymX.Infrastructure.Services;
using GymX.Infrastructure.Services.Ai;
using GymX.Infrastructure.Services.ElectronicContracts;
using GymX.Infrastructure.Services.ElectronicContracts.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using GymX.Application.Common.Interfaces.Authencation;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Infrastructure.Repositories;
using GymX.Infrastructure.Services.Authentication;
using Microsoft.Extensions.Options;
using PayOS;
using StackExchange.Redis;

namespace GymX.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
            services.Configure<RedisOptions>(configuration.GetSection(RedisOptions.SectionName));
            services.Configure<MailOptions>(configuration.GetSection(MailOptions.SectionName));
            services.Configure<DigitalSigningOptions>(configuration.GetSection(DigitalSigningOptions.SectionName));
            services.AddMemoryCache();
            services.AddDistributedMemoryCache();
            services.AddHttpContextAccessor();
            services.AddScoped<ICurrentUserService, CurrentUserService>();
            services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
            services.AddScoped<AuditableEntityInterceptor>();
            services.AddScoped<SoftDeleteInterceptor>();
            services.AddScoped<UniqueConstraintInterceptor>();
            services.AddDbContext<ApplicationDbContext>((sp, options) =>
            {
                var connectionString = configuration.GetConnectionString("DefaultConnection")
                    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
                options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
                    npgsql.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null);
                });
                options.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
            });

            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IRoleRepository, RoleRepository>();
            services.AddScoped<IMemberRepository, MemberRepository>();
            services.AddScoped<IConsultationRequestRepository, ConsultationRequestRepository>();
            services.AddScoped<IMemberViolationRepository, MemberViolationRepository>();
            services.AddScoped<IMemberPackageRepository, MemberPackageRepository>();
            services.AddScoped<IContractRenewalRepository, ContractRenewalRepository>();
            services.AddScoped<IContractFreezeRepository, ContractFreezeRepository>();
            services.AddScoped<IContractTransferRepository, ContractTransferRepository>();
            services.AddScoped<IContractCancellationRepository, ContractCancellationRepository>();
            services.AddScoped<IDayTicketRepository, DayTicketRepository>();
            services.AddScoped<IWorkScheduleRepository, WorkScheduleRepository>();
            services.AddScoped<IEmployeeRepository, EmployeeRepository>();
            services.AddScoped<IFaceDataRepository, FaceDataRepository>();
            services.AddScoped<ITrainerRepository, TrainerRepository>();
            services.AddScoped<IPackageCategoryRepository, PackageCategoryRepository>();
            services.AddScoped<IPackageRepository, PackageRepository>();
            services.AddScoped<IPromotionRepository, PromotionRepository>();
            services.AddScoped<IPenaltyRuleRepository, PenaltyRuleRepository>();
            services.AddScoped<IViolationRepository, ViolationRepository>();
            services.AddScoped<IExpenseRepository, ExpenseRepository>();
            services.AddScoped<IInvoiceRepository, InvoiceRepository>();
            services.AddScoped<ISalaryFormulaRepository, SalaryFormulaRepository>();
            services.AddScoped<IPayrollRepository, PayrollRepository>();
            services.AddScoped<IPayrollBonusRepository, PayrollBonusRepository>();
            services.AddScoped<IKpiTemplateRepository, KpiTemplateRepository>();
            services.AddScoped<IEmployeeKpiRepository, EmployeeKpiRepository>();
            services.AddScoped<IFinancialAnalyticsRepository, FinancialAnalyticsRepository>();
            services.AddScoped<IAnalyticsRealtimeNotifier, SignalRAnalyticsRealtimeNotifier>();
            services.AddScoped<INotificationRepository, NotificationRepository>();
            services.AddScoped<IElectronicContractRepository, ElectronicContractRepository>();
            services.AddScoped<IElectronicContractSnapshotRepository, ElectronicContractSnapshotRepository>();
            services.AddScoped<IPrivateContractStorage, PrivateContractStorage>();
            services.AddScoped<IElectronicContractTokenService, ElectronicContractTokenService>();
            services.AddScoped<IElectronicContractTemplateBuilder, ElectronicContractTemplateBuilder>();
            services.AddScoped<IElectronicContractPdfGenerator, ElectronicContractPdfGenerator>();
            services.AddSingleton<IPdfDigitalSigner, PdfDigitalSigner>();
            services.AddScoped<IContractPdfSealingService, ContractPdfSealingService>();
            services.AddScoped<IElectronicContractEmailComposer, ElectronicContractEmailComposer>();
            services.AddSingleton<IContractLockProvider, ElectronicContractLockRegistry>();
            services.AddScoped<IContractResendCooldownStore, ElectronicContractResendCooldown>();
            services.AddScoped<IContractNotificationDispatcher, ElectronicContractNotificationDispatcher>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<IGoogleAuthService, GoogleAuthService>();    
            services.AddScoped<IJwtService, JwtService>();
            services.AddScoped<IPasswordHasher, PasswordHasher>();
            services.AddScoped<IEmailService, EmailService>();
            services.AddScoped<IConsultationEmailNotificationService, ConsultationEmailNotificationService>();
            services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
            services.AddScoped<IFileStorageService, LocalFileStorageService>();

            services.Configure<FacePlusPlusOptions>(configuration.GetSection(FacePlusPlusOptions.SectionName));
            services.AddHttpClient<IFaceRecognitionService, FaceRecognitionService>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(30);
            });
            services.AddScoped<IFaceEnrollmentService, FaceEnrollmentService>();

            var payOsSection = configuration.GetSection(GymX.Infrastructure.Options.PayOSOptions.SectionName);
            services.Configure<GymX.Infrastructure.Options.PayOSOptions>(payOsSection);
            services.AddSingleton<PayOSClient>(sp =>
            {
                var opts = sp.GetRequiredService<IOptions<GymX.Infrastructure.Options.PayOSOptions>>().Value;
                return new PayOSClient(opts.ClientId, opts.ApiKey, opts.ChecksumKey);
            });
            services.AddScoped<IPaymentService, PaymentService>();
            services.AddScoped<IContractTicketLifecycleService, ContractTicketLifecycleService>();
            services.AddScoped<IMemberViolationEnforcementService, MemberViolationEnforcementService>();
            services.AddScoped<IAttendanceCheckService, AttendanceCheckService>();

            services.AddHostedService<ExpiredPaymentCleanupService>();
            services.AddHostedService<ViolationSuspensionExpiryService>();
            services.AddHostedService<ScheduledContractTicketService>();

            services.Configure<GeminiOptions>(configuration.GetSection(GeminiOptions.SectionName));
            var redisConnStr = configuration.GetSection(RedisOptions.SectionName).GetValue<string>("ConnectionString");
            if (!string.IsNullOrWhiteSpace(redisConnStr))
            {
                services.AddSingleton<IConnectionMultiplexer>(_ =>
                {
                    var configOptions = ConfigurationOptions.Parse(redisConnStr);
                    configOptions.AbortOnConnectFail = false;
                    configOptions.ConnectTimeout = 1500;
                    configOptions.SyncTimeout = 1500;
                    return ConnectionMultiplexer.Connect(configOptions);
                });
            }

            services.AddSingleton<IAiCacheStore, ResilientRedisCacheStore>();
            services.AddSingleton<IAiTraceRecorder, FileAndRedisTraceRecorder>();
            services.AddSingleton<IAiRateLimiter, AiRateLimiter>();
            services.AddSingleton<IPromptInjectionGuard, PromptInjectionGuard>();
            services.AddSingleton<IAiModelRouter, AiModelRouter>();
            services.AddSingleton<IAiSystemPromptBuilder, AiSystemPromptBuilder>();
            services.AddSingleton<IAiResponseBuilder, AiResponseBuilder>();
            services.AddScoped<IAiKnowledgeIndexBuilder, AiKnowledgeIndexBuilder>();
            services.AddScoped<IAiKnowledgeRetriever, AiKnowledgeRetriever>();
            services.AddScoped<IAiToolExecutor, AiConsultationToolExecutor>();
            services.AddScoped<AiConsultationContextCoordinator>();
            services.AddScoped<AiConsultationStreamRunner>();
            services.AddScoped<IAiConsultationOrchestrator, AiConsultationOrchestrator>();
            services.AddHttpClient<IGeminiClient, GeminiClient>((serviceProvider, client) =>
            {
                var geminiOptions = serviceProvider.GetRequiredService<IOptions<GeminiOptions>>().Value;
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(geminiOptions.TimeoutSeconds, 5, 60));
            });

            return services;
        }
    }
}
