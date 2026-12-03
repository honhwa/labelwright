namespace Labelwright;

public enum FontRegistrationStatus
{
    Registered,
    InvalidName,
    Empty,
    TooLarge,
    TooManyFonts,
    TooManyGlyphs,
    UnsupportedCollection,
    UnsupportedOutlines,
    Malformed,
    InvalidMetrics,
}
