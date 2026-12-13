namespace PokazTiney.Api.Validation;

public static class CorporateRequestDateValidator
{
    private static readonly TimeZoneInfo KyivTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv");

    public static bool IsInFuture(DateTime desiredDate, DateTime utcNow)
    {
        var desiredKyiv = desiredDate.Kind switch
        {
            DateTimeKind.Utc => TimeZoneInfo.ConvertTimeFromUtc(desiredDate, KyivTimeZone),
            DateTimeKind.Local => TimeZoneInfo.ConvertTime(desiredDate, KyivTimeZone),
            _ => desiredDate
        };
        var nowKyiv = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), KyivTimeZone);

        return desiredKyiv > nowKyiv;
    }
}
