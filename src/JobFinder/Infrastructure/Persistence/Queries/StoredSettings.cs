using JobFinder.Domain;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Infrastructure.Persistence.Queries;

public static class StoredSettings
{
    public static async Task<string?> GetSettingAsync(this JobFinderDbContext db, string key, CancellationToken ct) =>
        (await db.Settings.AsNoTracking().SingleOrDefaultAsync(s => s.Key == key, ct))?.Value;

    public static async Task SetSettingAsync(this JobFinderDbContext db, string key, string value, CancellationToken ct)
    {
        var setting = await db.Settings.SingleOrDefaultAsync(s => s.Key == key, ct);
        if (setting is null)
            db.Settings.Add(new StoredSetting { Key = key, Value = value });
        else
            setting.Value = value;

        await db.SaveChangesAsync(ct);
    }
}
