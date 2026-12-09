namespace GymX.Domain.Constants.Common;

public static class FileUploadLimits
{
    public const long MaxImageFileSizeBytes = 5 * 1024 * 1024;
    public static readonly string[] AllowedImageContentTypes = ["image/jpeg", "image/jpg", "image/png", "image/webp"];
    public static readonly string[] AllowedImageExtensions = [".jpg", ".jpeg", ".png", ".webp"];
}
