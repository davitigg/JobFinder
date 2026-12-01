namespace JobFinder.Domain;

public sealed class StoredSetting
{
    public required string Key { get; init; }

    public required string Value { get; set; }
}
