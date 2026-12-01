using System.Globalization;

namespace JobFinder.Infrastructure.Persistence.Queries;

public static class ThresholdSetting
{
    public const int Default = 50;
    private const string Key = "threshold";

    public static async Task<int> GetThresholdAsync(this JobFinderDbContext db, CancellationToken ct) =>
        await db.GetSettingAsync(Key, ct) is { } value ? int.Parse(value, CultureInfo.InvariantCulture) : Default;

    public static Task SetThresholdAsync(this JobFinderDbContext db, int threshold, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(threshold, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(threshold, 100);
        return db.SetSettingAsync(Key, threshold.ToString(CultureInfo.InvariantCulture), ct);
    }
}
