namespace GymX.Domain.Constants;

public static class NotificationRolePolicy
{
    private static readonly string[] AdminTypes =
    [
        NotificationType.Schedule,
        NotificationType.Payment,
        NotificationType.Payroll,
        NotificationType.Document,
        NotificationType.Consultation,
        NotificationType.System
    ];

    private static readonly string[] DeskReceptionistTypes =
    [
        NotificationType.Consultation,
        NotificationType.Payment,
        NotificationType.Document,
        NotificationType.System
    ];

    private static readonly string[] PersonalReceptionistTypes =
    [
        NotificationType.Schedule,
        NotificationType.Payroll,
        NotificationType.System
    ];

    private static readonly string[] TrainerTypes =
    [
        NotificationType.Schedule,
        NotificationType.Payroll,
        NotificationType.Document,
        NotificationType.System
    ];

    private static readonly string[] MemberTypes =
    [
        NotificationType.Payment,
        NotificationType.Document,
        NotificationType.System
    ];

    private static readonly string[] FallbackTypes =
    [
        NotificationType.System
    ];

    public static IReadOnlyCollection<string> GetAllowedTypes(
        IReadOnlyCollection<string>? roles,
        bool hasEmployeeProfile)
    {
        if (roles is null || roles.Count == 0)
        {
            return FallbackTypes;
        }

        if (roles.Contains(RoleCode.Admin, StringComparer.OrdinalIgnoreCase))
        {
            return AdminTypes;
        }

        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (roles.Contains(RoleCode.Receptionist, StringComparer.OrdinalIgnoreCase))
        {
            var recTypes = hasEmployeeProfile ? PersonalReceptionistTypes : DeskReceptionistTypes;
            foreach (var t in recTypes)
            {
                allowed.Add(t);
            }
        }

        if (roles.Contains(RoleCode.Trainer, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var t in TrainerTypes)
            {
                allowed.Add(t);
            }
        }

        if (roles.Contains(RoleCode.Member, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var t in MemberTypes)
            {
                allowed.Add(t);
            }
        }

        return allowed.Count > 0 ? allowed.ToArray() : FallbackTypes;
    }

    public static bool CanReceive(
        IReadOnlyCollection<string>? roles,
        bool hasEmployeeProfile,
        string? notificationType)
    {
        var normalized = string.IsNullOrWhiteSpace(notificationType)
            ? NotificationType.System
            : notificationType.Trim().ToUpperInvariant();

        var allowed = GetAllowedTypes(roles, hasEmployeeProfile);
        return allowed.Contains(normalized, StringComparer.OrdinalIgnoreCase);
    }
}
