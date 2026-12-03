namespace Labelwright.Text.Encodings;

internal static class NationalVariants
{
    private const string Positions = "#$@[\\]^`{|}~";

    private static readonly string[] Replacements =
    {
        "\0\0\0\0\0\0\0\0\0\0\0\0",
        "\0\0\0\0\0\0\0\0\0\0\0\0",
        "£\0\0\0\0\0\0\0\0\0\0\0",
        "£\0¾ĳ½|\0\0¨ƒ¼´",
        "\0\0\0ÆØÅ\0\0æøå\0",
        "\0¤ÉÄÖÅÜéäöåü",
        "\0\0§ÄÖÜ\0\0äöüß",
        "£\0à°ç§\0µéùè¨",
        "£\0àâçêîôéùèû",
        "£\0§°çé\0ùàòèì",
        "\0\0§¡Ñ¿\0\0¨ñç\0",
        "\0\0\0\0\0\0\0\0\0\0\0\0",
        "\0\0\0\0¥\0\0\0\0\0\0\0",
    };

    public static char Apply(int variantIndex, char ascii)
    {
        if (variantIndex < 0 || variantIndex >= Replacements.Length)
        {
            return ascii;
        }

        var position = Positions.IndexOf(ascii);
        if (position < 0)
        {
            return ascii;
        }

        var replacement = Replacements[variantIndex][position];
        return replacement == '\0' ? ascii : replacement;
    }
}
