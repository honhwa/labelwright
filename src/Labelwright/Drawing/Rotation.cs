namespace Labelwright.Drawing;

internal enum Rotation
{
    None,
    Clockwise90,
    Rotate180,
    Clockwise270,
}

internal static class RotationParser
{
    public static Rotation FromOrientation(char orientation)
    {
        return orientation switch
        {
            'R' => Rotation.Clockwise90,
            'I' => Rotation.Rotate180,
            'B' => Rotation.Clockwise270,
            _ => Rotation.None,
        };
    }
}
