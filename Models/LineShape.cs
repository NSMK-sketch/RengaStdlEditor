using CommunityToolkit.Mvvm.ComponentModel;

namespace RengaStdlEditor.Models;

public partial class LineShape : Shape
{
    [ObservableProperty]
    private double _x1;

    [ObservableProperty]
    private double _y1;

    [ObservableProperty]
    private double _x2;

    [ObservableProperty]
    private double _y2;

    [ObservableProperty]
    private double _z1;

    [ObservableProperty]
    private double _z2;

    public override string DisplayName => "Линия";

    public override void Translate(double dx, double dy)
    {
        X1 += dx;
        Y1 += dy;
        X2 += dx;
        Y2 += dy;
    }

    public override bool ContainsPoint(double x, double y, double tolerance)
        => GeometryMath.DistanceToSegment(x, y, X1, Y1, X2, Y2) <= tolerance;

    public override IReadOnlyList<SnapPoint> GetSnapPoints() =>
    [
        new(X1, Y1, SnapType.Endpoint, Z1),
        new(X2, Y2, SnapType.Endpoint, Z2),
        new((X1 + X2) / 2, (Y1 + Y2) / 2, SnapType.Midpoint, (Z1 + Z2) / 2)
    ];
}
