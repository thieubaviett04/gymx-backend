namespace GymX.Domain.Constants.Identity;

public static class FaceRecognitionDefaults
{
    public const string ImageTemplatePrefix = "IMG_B64:";
    public const double DuplicateConfidenceThreshold = 75.0;
    public const double HighConfidenceShortCircuitThreshold = 85.0;
    public const int TokenFreshnessHours = 48;
}
