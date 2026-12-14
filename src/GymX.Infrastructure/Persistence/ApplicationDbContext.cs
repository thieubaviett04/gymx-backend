using GymX.Application.Common.Interfaces;
using GymX.Domain.Entities.Identity;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Packages;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Attendance;
using GymX.Domain.Entities.Training;
using GymX.Domain.Entities.Payroll;
using GymX.Domain.Entities.Contracts;
using GymX.Domain.Entities.Notifications;
using GymX.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace GymX.Infrastructure.Persistence
{
    public class ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options,
        AuditableEntityInterceptor auditableEntityInterceptor,
        SoftDeleteInterceptor softDeleteInterceptor,
        UniqueConstraintInterceptor uniqueConstraintInterceptor) : DbContext(options), IApplicationDbContext
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
            base.OnModelCreating(modelBuilder);
        }
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.AddInterceptors(auditableEntityInterceptor, softDeleteInterceptor, uniqueConstraintInterceptor);
            base.OnConfiguring(optionsBuilder);
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<Role> Roles => Set<Role>();
        public DbSet<UserRole> UserRoles => Set<UserRole>();
        public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
        public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
        public DbSet<FaceData> FaceData => Set<FaceData>();

        public DbSet<Member> Members => Set<Member>();
        public DbSet<ConsultationRequest> ConsultationRequests => Set<ConsultationRequest>();
        public DbSet<MemberViolation> MemberViolations => Set<MemberViolation>();
        public DbSet<MemberPackage> MemberPackages => Set<MemberPackage>();
        public DbSet<MemberPackageFreezeHistory> MemberPackageFreezeHistories => Set<MemberPackageFreezeHistory>();
        public DbSet<MemberPackageRenewalHistory> MemberPackageRenewalHistories => Set<MemberPackageRenewalHistory>();
        public DbSet<MemberPackageTransferHistory> MemberPackageTransferHistories => Set<MemberPackageTransferHistory>();
        public DbSet<MemberPackageCancellationHistory> MemberPackageCancellationHistories => Set<MemberPackageCancellationHistory>();
        public DbSet<MemberPackageTrainer> MemberPackageTrainers => Set<MemberPackageTrainer>();
        public DbSet<MemberCheckin> MemberCheckins => Set<MemberCheckin>();
        public DbSet<DayTicket> DayTickets => Set<DayTicket>();

        public DbSet<PackageCategory> PackageCategories => Set<PackageCategory>();
        public DbSet<Package> Packages => Set<Package>();

        public DbSet<Employee> Employees => Set<Employee>();
        public DbSet<Specialization> Specializations => Set<Specialization>();
        public DbSet<Trainer> Trainers => Set<Trainer>();
        public DbSet<TrainerDocument> TrainerDocuments => Set<TrainerDocument>();
        public DbSet<TrainingService> TrainingServices => Set<TrainingService>();

        public DbSet<ShiftDefinition> ShiftDefinitions => Set<ShiftDefinition>();
        public DbSet<EmployeeWorkSchedule> EmployeeWorkSchedules => Set<EmployeeWorkSchedule>();
        public DbSet<EmployeeAttendanceRecord> EmployeeAttendanceRecords => Set<EmployeeAttendanceRecord>();

        public DbSet<TrainingSession> TrainingSessions => Set<TrainingSession>();
        public DbSet<TrainingProgress> TrainingProgresses => Set<TrainingProgress>();
        public DbSet<TrainerReview> TrainerReviews => Set<TrainerReview>();

        public DbSet<Invoice> Invoices => Set<Invoice>();
        public DbSet<Payment> Payments => Set<Payment>();
        public DbSet<Expense> Expenses => Set<Expense>();

        public DbSet<PenaltyRule> PenaltyRules => Set<PenaltyRule>();
        public DbSet<Violation> Violations => Set<Violation>();
        public DbSet<SalaryFormula> SalaryFormulas => Set<SalaryFormula>();
        public DbSet<PayrollPeriod> PayrollPeriods => Set<PayrollPeriod>();
        public DbSet<Payslip> Payslips => Set<Payslip>();
        public DbSet<PayrollBonus> PayrollBonuses => Set<PayrollBonus>();
        public DbSet<KpiTemplate> KpiTemplates => Set<KpiTemplate>();
        public DbSet<EmployeeKpi> EmployeeKpis => Set<EmployeeKpi>();

        public DbSet<Notification> Notifications => Set<Notification>();
        public DbSet<ElectronicContract> ElectronicContracts => Set<ElectronicContract>();
    }
 }
