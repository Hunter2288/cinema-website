using PokazTiney.Api.Validation;

namespace PokazTiney.UnitTests;

public class EmailAddressValidatorTests
{
    [Theory]
    [InlineData("person@example.com")]
    [InlineData("first.last+tag@sub.example.co.uk")]
    [InlineData("PERSON@EXAMPLE.COM")]
    public void IsValid_AcceptsValidEmail(string email) => Assert.True(EmailAddressValidator.IsValid(email));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("person@example")]
    [InlineData("person@.com")]
    [InlineData("person@example.com extra")]
    public void IsValid_RejectsInvalidEmail(string? email) => Assert.False(EmailAddressValidator.IsValid(email));
}
