namespace Apix.Core;

/// <summary>
/// Desktop side of the «Взрывоопасный» mechanic. The addon (Config.lua, A.Explosive)
/// draws an opaque marker over the nameplate of the «Взрывчатка скверны» target;
/// this class locates that marker inside a captured client frame so the shell can
/// click the nameplate coordinates. Pure and fail-closed: no marker, a shape that
/// is not a confident square, or a colour clash with the profile palette means no
/// target and therefore no click. Names/colour mirror Config.lua (tests cross-check).
/// </summary>
public static class ExplosiveTargeting
{
    public const string AffixName = "Взрывоопасный";
    public const string ObjectName = "Взрывчатка скверны";
    public const string MarkerHex = "#80FF00";
    public const int Tolerance = 10;
    // Confidence bounds for the marker square in client pixels.
    public const int MinSide = 4, MaxSide = 96, MinPixels = 16, MaxPixels = 40_000;

    public static Rgb Marker { get; } =
        Rgb.TryParse(MarkerHex, out var color) ? color : throw new InvalidOperationException("Invalid marker colour.");

    public readonly record struct Hit(int CenterX, int CenterY, int Pixels);

    /// <summary>The marker must stay clear of every colour the profile can read as a signal.</summary>
    public static bool ConflictsWith(IEnumerable<Rgb> reserved, int tolerance = Tolerance)
    {
        if (tolerance is < 0 or > 50) throw new ArgumentOutOfRangeException(nameof(tolerance));
        foreach (var color in reserved)
            if (color.Distance(Marker) <= 2 * tolerance) return true;
        return false;
    }

    /// <summary>Largest confident marker square, or null. Never guesses.</summary>
    public static Hit? Find(PixelFrame frame, IReadOnlyList<Rgb> reserved, int tolerance = Tolerance)
    {
        if (frame is null || tolerance is < 0 or > 50) return null;
        if (ConflictsWith(reserved, tolerance)) return null;
        var marker = Marker;
        bool Similar(int x, int y) => frame.Pixel(x, y).Distance(marker) <= tolerance;
        int width0 = frame.Width, height0 = frame.Height;
        Hit? best = null;
        for (int y = 0; y < height0; y++)
        {
            int x = 0;
            while (x < width0)
            {
                if (!Similar(x, y)) { x++; continue; }
                int left = x;
                while (x < width0 && Similar(x, y)) x++;
                int width = x - left;
                if (width < MinSide || width > MaxSide) continue;
                int cx = left + width / 2;
                // Only the top edge of a solid block starts a candidate.
                if (y > 0 && Similar(cx, y - 1)) continue;
                int bottom = y;
                while (bottom < height0 && bottom - y <= MaxSide && Similar(cx, bottom)) bottom++;
                int height = bottom - y;
                if (height < MinSide || height > MaxSide) continue;
                if (Math.Abs(width - height) > Math.Max(width, height) / 2) continue;
                bool solid = true;
                for (int iy = 1; iy <= 3 && solid; iy++)
                    for (int ix = 1; ix <= 3; ix++)
                    {
                        int px = left + (width - 1) * ix / 4, py = y + (height - 1) * iy / 4;
                        if (!Similar(px, py)) { solid = false; break; }
                    }
                if (!solid) continue;
                int pixels = 0;
                for (int py = y; py < y + height; py++)
                    for (int px = left; px < left + width; px++)
                        if (Similar(px, py)) pixels++;
                if (pixels < MinPixels || pixels > MaxPixels) continue;
                if (pixels * 2 < width * height) continue;
                int centerX = left + width / 2, centerY = y + height / 2;
                if (best is null || pixels > best.Value.Pixels) best = new(centerX, centerY, pixels);
            }
        }
        return best;
    }
}
