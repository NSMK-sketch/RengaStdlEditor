using CommunityToolkit.Mvvm.ComponentModel;

namespace RengaStdlEditor.Models;

/// <summary>
/// Тело из трёхмерного раздела STDL. План строится на холсте, высота — отдельным шагом.
/// </summary>
public enum SolidKind
{
    Block,
    Cylinder,
    EllipticCylinder,
    Prism,
    Sphere,
    Cone,
    Pyramid,
    SweptDisk,
    Extrude,
    Loft,
    Evolve,
    Revolve,
    Unite,
    Subtract,
    Intersect
}

public partial class SolidShape : Shape
{
    public SolidKind Kind { get; set; }

    [ObservableProperty]
    private double _x;

    [ObservableProperty]
    private double _y;

    [ObservableProperty]
    private double _z;

    [ObservableProperty]
    private double _width;

    [ObservableProperty]
    private double _depth;

    [ObservableProperty]
    private double _height = 40;

    [ObservableProperty]
    private double _radius;

    [ObservableProperty]
    private double _radius2;

    [ObservableProperty]
    private double _x2;

    [ObservableProperty]
    private double _y2;

    /// <summary>Угол вращения в градусах. В Lua уходит в радианах, как в примере SDK.</summary>
    [ObservableProperty]
    private double _angle = 360;

    public SolidShape? OperandA { get; set; }

    public SolidShape? OperandB { get; set; }

    public override string DisplayName => Kind switch
    {
        SolidKind.Block => "Параллелепипед",
        SolidKind.Cylinder => "Цилиндр",
        SolidKind.EllipticCylinder => "Эллиптический цилиндр",
        SolidKind.Prism => "Призма",
        SolidKind.Sphere => "Сфера",
        SolidKind.Cone => "Конус",
        SolidKind.Pyramid => "Пирамида",
        SolidKind.SweptDisk => "Труба",
        SolidKind.Extrude => "Выдавливание",
        SolidKind.Loft => "Тело по сечениям",
        SolidKind.Evolve => "Заметание",
        SolidKind.Revolve => "Вращение",
        SolidKind.Unite => "Объединение",
        SolidKind.Subtract => "Вычитание",
        SolidKind.Intersect => "Пересечение",
        _ => "Тело"
    };

    public bool IsBoolean => Kind is SolidKind.Unite or SolidKind.Subtract or SolidKind.Intersect;

    public bool IsBox => Kind is SolidKind.Block or SolidKind.Prism or SolidKind.Pyramid or SolidKind.Extrude;

    public bool IsPath => Kind is SolidKind.SweptDisk or SolidKind.Evolve;

    public override void Translate(double dx, double dy)
    {
        X += dx;
        Y += dy;
        X2 += dx;
        Y2 += dy;
        OperandA?.Translate(dx, dy);
        OperandB?.Translate(dx, dy);
    }

    public override bool ContainsPoint(double x, double y, double tolerance)
    {
        if (IsBoolean)
            return (OperandA?.ContainsPoint(x, y, tolerance) ?? false)
                   || (OperandB?.ContainsPoint(x, y, tolerance) ?? false);

        if (IsPath || Kind == SolidKind.Revolve)
            return GeometryMath.DistanceToSegment(x, y, X, Y, X2, Y2) <= tolerance + Radius;

        if (IsBox)
        {
            var rise = Math.Max(0, Height) * 0.5;
            var minX = Math.Min(X, X + rise) - tolerance;
            var maxX = Math.Max(X + Width, X + Width + rise) + tolerance;
            var minY = Math.Min(Y - rise, Y) - tolerance;
            var maxY = Math.Max(Y + Depth, Y + Depth) + tolerance;
            return x >= minX && x <= maxX && y >= minY && y <= maxY;
        }

        var limit = Math.Max(Radius, Radius2) + tolerance;
        if (GeometryMath.Hypot(x - X, y - Y) <= limit)
            return true;

        var topX = X + Math.Max(0, Height) * 0.5;
        var topY = Y - Math.Max(0, Height) * 0.5;
        return GeometryMath.Hypot(x - topX, y - topY) <= limit;
    }

    public override IReadOnlyList<SnapPoint> GetSnapPoints()
    {
        if (IsBoolean)
            return (OperandA?.GetSnapPoints() ?? []).Concat(OperandB?.GetSnapPoints() ?? []).ToList();

        if (IsBox)
        {
            return
            [
                new(X, Y, SnapType.Endpoint, Z),
                new(X + Width, Y, SnapType.Endpoint, Z),
                new(X + Width, Y + Depth, SnapType.Endpoint, Z),
                new(X, Y + Depth, SnapType.Endpoint, Z),
                new(X + Width / 2, Y + Depth / 2, SnapType.Center, Z)
            ];
        }

        if (IsPath)
        {
            return
            [
                new(X, Y, SnapType.Endpoint, Z),
                new(X2, Y2, SnapType.Endpoint, Z),
                new((X + X2) / 2, (Y + Y2) / 2, SnapType.Midpoint, Z)
            ];
        }

        return [new(X, Y, SnapType.Center, Z)];
    }

    public SolidShape Clone()
    {
        var copy = new SolidShape
        {
            Kind = Kind,
            X = X,
            Y = Y,
            Z = Z,
            Width = Width,
            Depth = Depth,
            Height = Height,
            Radius = Radius,
            Radius2 = Radius2,
            X2 = X2,
            Y2 = Y2,
            Angle = Angle,
            StrokeColor = StrokeColor,
            StrokeThickness = StrokeThickness,
            OperandA = OperandA?.Clone(),
            OperandB = OperandB?.Clone()
        };
        return copy;
    }

    public void CollectPlanPoints(List<(double X, double Y)> points)
    {
        if (IsBoolean)
        {
            OperandA?.CollectPlanPoints(points);
            OperandB?.CollectPlanPoints(points);
            return;
        }

        if (IsBox)
        {
            points.Add((X, Y));
            points.Add((X + Width, Y + Depth));
            return;
        }

        if (IsPath || Kind == SolidKind.Revolve)
        {
            points.Add((X - Radius, Y - Radius));
            points.Add((X2 + Radius, Y2 + Radius));
            return;
        }

        var reach = Math.Max(Radius, Radius2);
        points.Add((X - reach, Y - reach));
        points.Add((X + reach, Y + reach));
    }
}
