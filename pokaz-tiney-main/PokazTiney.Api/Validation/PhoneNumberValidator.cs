using System.Text.RegularExpressions;

namespace PokazTiney.Api.Validation;

public static partial class PhoneNumberValidator
{
    [GeneratedRegex(@"\A\+380 \d{2} \d{3} \d{2} \d{2}\z", RegexOptions.CultureInvariant)]
    private static partial Regex UkrainianPhoneFormat();

    public static bool IsValidUkrainianNumber(string? phone) =>
        !string.IsNullOrWhiteSpace(phone) && UkrainianPhoneFormat().IsMatch(phone);
}
