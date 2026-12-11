using CommunityToolkit.Mvvm.ComponentModel;

namespace RengaStdlEditor.Models;

public partial class RectShape : Shape
{
    [ObservableProperty]
    private double _x;

    [ObservableProperty]
    private double _y;

    [ObservableProperty]
    private double _width;

    [ObservableProperty]
    private double _height;

    [ObservableProperty]
    private double _z;

    public override string DisplayName => "Прямоугольник";

    public override void Translate(double dx, double dy)
    {
        X += dx;
        Y += dy;
    }

    public override bool ContainsPoint(double x, double y, double tolerance)
        => x >= X - tolerance
           && y >= Y - tolerance
           && x <= X + Width + tolerance
           && y <= Y + Height + tolerance;

    public override IReadOnlyList<SnapPoint> GetSnapPoints()
    {
        var right = X + Width;
        var bottom = Y + Height;
        var midX = X + Width / 2;
        var midY = Y + Height / 2;
        return
        [
            new(X, Y, SnapType.Endpoint, Z),
            new(right, Y, SnapType.Endpoint, Z),
            new(right, bottom, SnapType.Endpoint, Z),
            new(X, bottom, SnapType.Endpoint, Z),
            new(midX, Y, SnapType.Midpoint, Z),
            new(right, midY, SnapType.Midpoint, Z),
            new(midX, bottom, SnapType.Midpoint, Z),
            new(X, midY, SnapType.Midpoint, Z)
        ];
    }
}
