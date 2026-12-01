using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace JobFinder.Features.Applying;

// The part of the profile the app itself reads; the scoring model reads the whole file.
public sealed record CandidateProfile(string Name)
{
    public static async Task<CandidateProfile> LoadAsync(string path, CancellationToken ct)
    {
        var yaml = await File.ReadAllTextAsync(path, ct);
        ProfileFile? profile;
        try
        {
            profile = new DeserializerBuilder()
                .WithNamingConvention(UnderscoredNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build()
                .Deserialize<ProfileFile?>(yaml);
        }
        catch (YamlException ex)
        {
            throw new FormatException($"{path} is not valid YAML at line {ex.Start.Line}: {ex.Message}", ex);
        }

        return profile?.Person?.Name?.Trim() is { Length: > 0 } name
            ? new CandidateProfile(name)
            : throw new FormatException($"{path} has no person.name");
    }

    internal sealed class ProfileFile
    {
        public PersonSection? Person { get; set; }
    }

    internal sealed class PersonSection
    {
        public string? Name { get; set; }
    }
}
