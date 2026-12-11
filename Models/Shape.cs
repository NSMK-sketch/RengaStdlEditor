using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace RengaStdlEditor.Models;

/// <summary>
/// Базовая фигура шаблона. Дискриминатор type нужен для полиморфного JSON:
/// line, rect, circle, arc.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(LineShape), "line")]
[JsonDerivedType(typeof(RectShape), "rect")]
[JsonDerivedType(typeof(CircleShape), "circle")]
[JsonDerivedType(typeof(ArcShape), "arc")]
public abstract partial class Shape : ObservableObject
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [ObservableProperty]
    private string _strokeColor = "#1F2933";

    [ObservableProperty]
    private double _strokeThickness = 2;

    /// <summary>Подпись для панели свойств. В JSON не пишется.</summary>
    [JsonIgnore]
    public abstract string DisplayName { get; }

    public abstract void Translate(double dx, double dy);

    /// <summary>Попадание точки в фигуру с допуском в пикселях.</summary>
    public abstract bool ContainsPoint(double x, double y, double tolerance);

    /// <summary>Характерные точки для объектной привязки. В JSON не пишется.</summary>
    public abstract IReadOnlyList<SnapPoint> GetSnapPoints();
}

/// <summary>
/// Общая геометрия без типов Avalonia, чтобы модель не зависела от UI.
/// Углы: 0° вправо, положительное направление по часовой (ось Y холста вниз).
/// </summary>
internal static class GeometryMath
{
    public static double Hypot(double x, double y) => Math.Sqrt(x * x + y * y);

    public static double DegreesFromVector(double x, double y)
    {
        var degrees = Math.Atan2(y, x) * 180.0 / Math.PI;
        return Normalize(degrees);
    }

    public static double Normalize(double degrees)
    {
        var angle = degrees % 360.0;
        if (angle < 0)
            angle += 360.0;
        return angle;
    }

    /// <summary>Длина дуги по часовой от start до end, в градусах, диапазон [0, 360).</summary>
    public static double ClockwiseSweep(double start, double end)
    {
        var raw = end - start;
        if (Math.Abs(Math.Abs(raw) - 360.0) < 0.01)
            return 359.99;

        return (Normalize(end) - Normalize(start) + 360.0) % 360.0;
    }

    public static bool IsOnClockwiseSweep(double angle, double start, double end)
    {
        var sweep = ClockwiseSweep(start, end);
        if (sweep < 0.05)
            return false;

        return ClockwiseSweep(start, angle) <= sweep + 0.8;
    }

    public static double DistanceToSegment(
        double x, double y,
        double x1, double y1,
        double x2, double y2)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var lengthSquared = dx * dx + dy * dy;
        if (lengthSquared < 1e-6)
            return Hypot(x - x1, y - y1);

        var t = Math.Clamp(((x - x1) * dx + (y - y1) * dy) / lengthSquared, 0, 1);
        var px = x1 + t * dx;
        var py = y1 + t * dy;
        return Hypot(x - px, y - py);
    }
}
