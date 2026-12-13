using System.Text.RegularExpressions;

namespace api.Auth;

public static partial class PhoneNumbers
{
    // 012-345 6789 and +60 12 345 6789 will become +60123456789
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrEmpty(input)) return null;

        var number = Separators().Replace(input, "");
        if (number.StartsWith('0')) number = "+6" + number;
        if (number.StartsWith("60")) number = "+" + number;

        return Valid().IsMatch(number) ? number : null;
    }

    [GeneratedRegex(@"[\s\-()]")]
    private static partial Regex Separators();

    [GeneratedRegex(@"^\+\d{9,15}$")]
    private static partial Regex Valid();
}
