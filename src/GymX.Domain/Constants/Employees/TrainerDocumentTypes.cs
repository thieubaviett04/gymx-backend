namespace GymX.Domain.Constants;

public static class TrainerDocumentTypes
{
    public const string PtCertificate = "PT_CERT";
    public const string Nutrition = "NUTRITION";
    public const string FirstAid = "FIRST_AID";
    public const string Specialized = "SPECIALIZED";
    public const string Degree = "DEGREE";
    public const string Other = "OTHER";

    public static readonly IReadOnlyList<string> All =
    [
        PtCertificate,
        Nutrition,
        FirstAid,
        Specialized,
        Degree,
        Other
    ];

    public static string GetDisplayLabel(string? documentType) => documentType?.ToUpperInvariant() switch
    {
        PtCertificate => "Chứng chỉ huấn luyện viên chuyên môn",
        Nutrition => "Dinh dưỡng thể thao",
        FirstAid => "Sơ cấp cứu & CPR",
        Specialized => "Chứng chỉ chuyên sâu",
        Degree => "Bằng cấp TDTT",
        Other => "Chứng chỉ khác",
        _ => string.IsNullOrWhiteSpace(documentType) ? "Chứng chỉ" : documentType
    };
}
