namespace Labelwright.Text.UserFonts;

internal readonly record struct FontRegistrationResult(FontRegistrationStatus Status)
{
    public bool Succeeded => Status == FontRegistrationStatus.Registered;
}
