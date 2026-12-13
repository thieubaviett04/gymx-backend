using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace GymX.Infrastructure.Services.Ai;

public static class AiTextSimilarity
{
    public static double ComputeCosineSimilarity(float[] vectorA, float[] vectorB)
    {
        if (vectorA.Length == 0 || vectorA.Length != vectorB.Length)
        {
            return 0d;
        }

        double dot = 0d;
        double normA = 0d;
        double normB = 0d;

        for (var index = 0; index < vectorA.Length; index++)
        {
            var valA = vectorA[index];
            var valB = vectorB[index];
            dot += valA * valB;
            normA += valA * valA;
            normB += valB * valB;
        }

        var denominator = Math.Sqrt(normA) * Math.Sqrt(normB);
        return denominator <= 1e-12 ? 0d : Math.Clamp(dot / denominator, -1d, 1d);
    }

    public static double ComputeLexicalOverlap(HashSet<string> queryTokens, string documentText)
    {
        if (queryTokens.Count == 0 || string.IsNullOrWhiteSpace(documentText))
        {
            return 0d;
        }

        var docTokens = TokenizeNormalized(documentText);
        if (docTokens.Count == 0)
        {
            return 0d;
        }

        var matches = queryTokens.Count(token => docTokens.Contains(token));
        return Math.Clamp((double)matches / Math.Min(queryTokens.Count, 6), 0d, 1d);
    }

    public static double ComputeCategoryIntentBoost(HashSet<string> queryTokens, string category)
    {
        var wantsPackage = queryTokens.Contains("goi") || queryTokens.Contains("gia") || queryTokens.Contains("tien") || queryTokens.Contains("tap");
        var wantsTrainer = queryTokens.Contains("hlv") || queryTokens.Contains("pt") || queryTokens.Contains("chung") || queryTokens.Contains("chi");

        return category switch
        {
            "PACKAGE_OVERVIEW" or "PACKAGE" when wantsPackage => 0.35d,
            "TRAINER_OVERVIEW" or "TRAINER" when wantsTrainer => 0.35d,
            "GYM_RULES" => -0.15d,
            _ => 0d
        };
    }

    public static HashSet<string> TokenizeNormalized(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return [];
        }

        var decomposed = input.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(ch == 'đ' ? 'd' : ch == 'Đ' ? 'd' : char.ToLowerInvariant(ch));
            }
        }

        var tokens = new HashSet<string>(StringComparer.Ordinal);
        var current = new StringBuilder();

        foreach (var ch in builder.ToString())
        {
            if (char.IsLetterOrDigit(ch))
            {
                current.Append(ch);
            }
            else if (current.Length > 0)
            {
                if (current.Length >= 2)
                {
                    tokens.Add(current.ToString());
                }
                current.Clear();
            }
        }

        if (current.Length >= 2)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }

    public static string ComputeSha256Hex(string input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();
}
