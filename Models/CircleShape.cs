using CommunityToolkit.Mvvm.ComponentModel;

namespace RengaStdlEditor.Models;

public partial class CircleShape : Shape
{
    [ObservableProperty]
    private double _centerX;

    [ObservableProperty]
    private double _centerY;

    [ObservableProperty]
    private double _radius;

    [ObservableProperty]
    private double _z;

    public override string DisplayName => "Окружность";

    public override void Translate(double dx, double dy)
    {
        CenterX += dx;
        CenterY += dy;
    }

    public override bool ContainsPoint(double x, double y, double tolerance)
        => Math.Abs(GeometryMath.Hypot(x - CenterX, y - CenterY) - Radius) <= tolerance;

    public override IReadOnlyList<SnapPoint> GetSnapPoints() =>
        [new(CenterX, CenterY, SnapType.Center, Z)];
}
