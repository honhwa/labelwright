using System;

namespace Labelwright.Drawing;

internal readonly struct LocalSpace
{
    private readonly MonoCanvas canvas;
    private readonly long originX;
    private readonly long originY;
    private readonly long anchorU;
    private readonly long anchorV;
    private readonly Rotation rotation;

    public LocalSpace(MonoCanvas canvas, long originX, long originY, long anchorU, long anchorV, Rotation rotation)
    {
        this.canvas = canvas;
        this.originX = originX;
        this.originY = originY;
        this.anchorU = anchorU;
        this.anchorV = anchorV;
        this.rotation = rotation;
    }

    public void FillRect(long u, long v, long width, long height, DrawMode mode)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        Map(u, v, out long firstX, out long firstY);
        Map(u + width, v + height, out long secondX, out long secondY);
        canvas.FillRect(Math.Min(firstX, secondX), Math.Min(firstY, secondY), Math.Abs(secondX - firstX), Math.Abs(secondY - firstY), mode);
    }

    public void Blit(MonoMask mask, long u, long v, DrawMode mode)
    {
        Map(u, v, out long firstX, out long firstY);
        Map(u + mask.Width, v + mask.Height, out long secondX, out long secondY);
        canvas.Blit(mask, Math.Min(firstX, secondX), Math.Min(firstY, secondY), rotation, mode);
    }

    private void Map(long u, long v, out long x, out long y)
    {
        long deltaU = u - anchorU;
        long deltaV = v - anchorV;
        switch (rotation)
        {
            case Rotation.Clockwise90:
                x = originX - deltaV;
                y = originY + deltaU;
                break;
            case Rotation.Rotate180:
                x = originX - deltaU;
                y = originY - deltaV;
                break;
            case Rotation.Clockwise270:
                x = originX + deltaV;
                y = originY - deltaU;
                break;
            default:
                x = originX + deltaU;
                y = originY + deltaV;
                break;
        }
    }
}
