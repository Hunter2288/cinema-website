using System.Net.Mail;

namespace PokazTiney.Api.Validation;

public static class EmailAddressValidator
{
    public static bool IsValid(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;

        try
        {
            var address = new MailAddress(email);
            var separator = email.LastIndexOf('@');
            var domainDot = email.LastIndexOf('.');

            return string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase)
                && separator > 0
                && domainDot > separator + 1
                && domainDot < email.Length - 1;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
