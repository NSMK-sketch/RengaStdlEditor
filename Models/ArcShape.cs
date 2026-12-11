using CommunityToolkit.Mvvm.ComponentModel;

namespace RengaStdlEditor.Models;

/// <summary>
/// Дуга по центру, радиусу и двум углам.
/// StartAngle и EndAngle — градусы: 0° вправо, далее по часовой на холсте.
/// Полный круг здесь не строится: для него есть окружность.
/// </summary>
public partial class ArcShape : Shape
{
    [ObservableProperty]
    private double _centerX;

    [ObservableProperty]
    private double _centerY;

    [ObservableProperty]
    private double _radius;

    [ObservableProperty]
    private double _startAngle;

    [ObservableProperty]
    private double _endAngle;

    [ObservableProperty]
    private double _z;

    public override string DisplayName => "Дуга";

    public override void Translate(double dx, double dy)
    {
        CenterX += dx;
        CenterY += dy;
    }

    public override bool ContainsPoint(double x, double y, double tolerance)
    {
        if (Radius < 0.5)
            return false;

        var distance = GeometryMath.Hypot(x - CenterX, y - CenterY);
        if (Math.Abs(distance - Radius) > tolerance)
            return false;

        var angle = GeometryMath.DegreesFromVector(x - CenterX, y - CenterY);
        return GeometryMath.IsOnClockwiseSweep(angle, StartAngle, EndAngle);
    }

    public override IReadOnlyList<SnapPoint> GetSnapPoints() =>
        [new(CenterX, CenterY, SnapType.Center, Z)];
}
