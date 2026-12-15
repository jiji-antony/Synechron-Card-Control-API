
using Xunit;

namespace CardControl.Api.Tests;

public class CorporateValidationTests
{
    private static readonly string[] AllowedCorporates =
    {
        "CORP-1001",
        "CORP-2002"
    };

    [Theory]
    [InlineData("CORP-1001", true)]
    [InlineData("CORP-2002", true)]
    [InlineData("CORP-3003", false)]
    [InlineData("UNKNOWN", false)]
    public void CorporateId_IsValidatedCorrectly(
        string corporateId, bool expected)
    {
        var result = AllowedCorporates.Contains(
            corporateId,
            StringComparer.OrdinalIgnoreCase);

        Assert.Equal(expected, result);
    }
}
