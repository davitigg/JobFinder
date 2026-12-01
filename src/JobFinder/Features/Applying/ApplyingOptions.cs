using System.ComponentModel.DataAnnotations;

namespace JobFinder.Features.Applying;

public sealed class ApplyingOptions : IValidatableObject
{
    public const string Section = "Applying";

    // Attached to every application. Relative paths are taken from the working directory, the repo root.
    [Required]
    public string CvPath { get; set; } = "";

    // What the scoring model knows about you. person.name is also the sender name of application emails.
    [Required]
    public string ProfilePath { get; set; } = "";

    // Email bodies by language code, e.g. "en". The scorer tags each ad with one of these codes, so they are
    // also the languages it can tell apart. {position} is replaced with the position as the ad names it.
    public Dictionary<string, string> Templates { get; set; } = [];

    // The template for ads written in a language that has none.
    [Required]
    public string DefaultLanguage { get; set; } = "";

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Templates.Count == 0)
            yield return new ValidationResult("Set at least one email template in Applying:Templates.", [nameof(Templates)]);
        else if (!Templates.ContainsKey(DefaultLanguage))
            yield return new ValidationResult($"Applying:DefaultLanguage \"{DefaultLanguage}\" has no template in Applying:Templates.", [nameof(DefaultLanguage)]);
    }
}
