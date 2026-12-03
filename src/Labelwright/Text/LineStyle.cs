namespace Labelwright.Text;

internal readonly record struct LineStyle(
    TrueTypeFont? Font,
    float ScaleX,
    float ScaleY,
    float FixedAdvance,
    int CellHeight,
    float BaselineRatio,
    float CoverageThreshold = 0.42f);
