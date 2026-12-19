namespace Apix.Core;

// Trained calibration points are stored as pixels of the client area that was
// captured during training. Keeping a size-independent form lets the same
// training describe the same logical place at a different window size.
public readonly record struct NormalizedPoint(double X,double Y)
{
    public static NormalizedPoint? From(ScreenPoint point,int width,int height)
    {
        if(width<1 || height<1 || point.X<0 || point.Y<0 || point.X>=width || point.Y>=height) return null;
        return new((double)point.X/width,(double)point.Y/height);
    }
    public ScreenPoint? To(int width,int height)
    {
        if(width<1 || height<1 || double.IsNaN(X) || double.IsNaN(Y) || X<0 || X>1 || Y<0 || Y>1) return null;
        int x=(int)Math.Clamp(Math.Round(X*width),0,width-1);
        int y=(int)Math.Clamp(Math.Round(Y*height),0,height-1);
        return new(x,y);
    }
}

public readonly record struct GeometryRect(int XMin,int XMax,int YMin,int YMax);

public static class CalibrationGeometry
{
    public const double MinScale=0.4;
    public const double MaxScale=2.5;
    // A wider window at the same UI scale is fine; a genuinely different layout is not.
    public const double MaxAspectDrift=0.35;
    private const int MaxCandidates=64;

    public static (double X,double Y)? Scales(int trainedWidth,int trainedHeight,int currentWidth,int currentHeight)
    {
        if(trainedWidth<1 || trainedHeight<1 || currentWidth<1 || currentHeight<1) return null;
        double sx=(double)currentWidth/trainedWidth, sy=(double)currentHeight/trainedHeight;
        if(sx<MinScale || sx>MaxScale || sy<MinScale || sy>MaxScale) return null;
        if(Math.Abs(sx-sy)/Math.Max(sx,sy)>MaxAspectDrift) return null;
        return (sx,sy);
    }

    // Proportional clicking is only allowed for a near-uniform resize. Anything
    // else must be resolved through a matched visual anchor before any click.
    public static ScreenPoint? MapProportional(ScreenPoint point,int trainedWidth,int trainedHeight,int currentWidth,int currentHeight)
    {
        var normalized=NormalizedPoint.From(point,trainedWidth,trainedHeight);
        var scales=Scales(trainedWidth,trainedHeight,currentWidth,currentHeight);
        if(normalized is null || scales is null) return null;
        if(Math.Abs(scales.Value.X-scales.Value.Y)/Math.Max(scales.Value.X,scales.Value.Y)>0.02) return null;
        return normalized.Value.To(currentWidth,currentHeight);
    }

    // Bounded, deterministic list of scales to try. Ratio-derived candidates come
    // first (they win on the usual resize), then a coarse global grid covers a
    // changed UI scale that is not a simple fraction of the window ratio.
    public static IReadOnlyList<double> CandidateScales(int trainedWidth,int trainedHeight,int currentWidth,int currentHeight)
    {
        var list=new List<double>(); var seen=new HashSet<double>();
        void Add(double value)
        {
            if(list.Count>=MaxCandidates || double.IsNaN(value) || double.IsInfinity(value) || value<MinScale || value>MaxScale) return;
            double rounded=Math.Round(value,4);
            if(seen.Add(rounded)) list.Add(rounded);
        }
        if(trainedWidth>0 && trainedHeight>0 && currentWidth>0 && currentHeight>0)
        {
            double[] bases=[(double)currentHeight/trainedHeight,(double)currentWidth/trainedWidth,1.0];
            foreach(double b in bases) foreach(double e in new[]{1.0,0.95,1.05,0.9,1.1,0.85,1.15,0.8,1.2,0.75,1.25}) Add(b*e);
        }
        for(double s=MinScale;s<=MaxScale+1e-9;s+=0.1) Add(s);
        return list.AsReadOnly();
    }

    // Where to look for the trained anchor after a resize. Uses the normalized
    // position of the anchor, not a fixed pixel radius, so large resolution
    // changes stay inside the search area.
    public static GeometryRect SearchRect(ScreenPoint trainedAnchor,int trainedWidth,int trainedHeight,
        int currentWidth,int currentHeight,int patchWidth,int patchHeight)
    {
        var normalized=NormalizedPoint.From(trainedAnchor,trainedWidth,trainedHeight);
        ScreenPoint? mapped=normalized is null ? null : normalized.Value.To(currentWidth,currentHeight);
        int cx=mapped?.X ?? currentWidth/2, cy=mapped?.Y ?? currentHeight/2;
        int rx=Math.Clamp(currentWidth/4,40,400), ry=Math.Clamp(currentHeight/4,40,300);
        return new(Math.Max(0,cx-rx),Math.Min(currentWidth-patchWidth,cx+rx),
                   Math.Max(0,cy-ry),Math.Min(currentHeight-patchHeight,cy+ry));
    }
}
