using System.Text;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public static class VietnameseNumberToWordsConverter
{
    private static readonly string[] Digits =
    [
        "không", "một", "hai", "ba", "bốn", "năm", "sáu", "bảy", "tám", "chín"
    ];

    private static readonly string[] ScaleUnits =
    [
        "", "nghìn", "triệu", "tỷ", "nghìn tỷ", "triệu tỷ"
    ];

    public static string ConvertCurrencyToWords(decimal amount)
    {
        var rounded = (long)Math.Round(Math.Abs(amount), MidpointRounding.AwayFromZero);
        if (rounded == 0)
        {
            return "Không đồng";
        }

        var groups = new List<int>();
        var remaining = rounded;
        while (remaining > 0)
        {
            groups.Add((int)(remaining % 1000));
            remaining /= 1000;
        }

        var builder = new StringBuilder();
        for (var index = groups.Count - 1; index >= 0; index--)
        {
            var groupValue = groups[index];
            if (groupValue == 0)
            {
                continue;
            }

            var isFullRead = index < groups.Count - 1;
            var groupWords = ReadThreeDigits(groupValue, isFullRead);
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(groupWords);
            if (index < ScaleUnits.Length && !string.IsNullOrEmpty(ScaleUnits[index]))
            {
                builder.Append(' ').Append(ScaleUnits[index]);
            }
        }

        var sentence = builder.ToString().Trim();
        if (sentence.Length == 0)
        {
            return "Không đồng";
        }

        var capitalized = char.ToUpperInvariant(sentence[0]) + sentence[1..];
        return $"{capitalized} đồng chẵn";
    }

    private static string ReadThreeDigits(int number, bool readZeroHundreds)
    {
        var hundreds = number / 100;
        var tens = (number % 100) / 10;
        var ones = number % 10;
        var parts = new List<string>();

        if (hundreds > 0 || readZeroHundreds)
        {
            parts.Add($"{Digits[hundreds]} trăm");
            if (tens == 0 && ones > 0)
            {
                parts.Add("linh");
            }
        }

        if (tens > 1)
        {
            parts.Add($"{Digits[tens]} mươi");
            if (ones == 1)
            {
                parts.Add("mốt");
            }
            else if (ones == 4)
            {
                parts.Add("tư");
            }
            else if (ones == 5)
            {
                parts.Add("lăm");
            }
            else if (ones > 0)
            {
                parts.Add(Digits[ones]);
            }
        }
        else if (tens == 1)
        {
            parts.Add("mười");
            if (ones == 5)
            {
                parts.Add("lăm");
            }
            else if (ones > 0)
            {
                parts.Add(Digits[ones]);
            }
        }
        else if (ones > 0)
        {
            parts.Add(Digits[ones]);
        }

        return string.Join(" ", parts);
    }
}
