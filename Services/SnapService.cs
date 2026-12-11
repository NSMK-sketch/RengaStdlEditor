using RengaStdlEditor.Models;

namespace RengaStdlEditor.Services;

/// <summary>
/// Ближайшая характерная точка. Координаты — пространство фигур, не экран.
/// </summary>
public readonly record struct SnapResult(bool Found, SnapPoint Point, SnapType Type)
{
    public static SnapResult None => new(false, default, default);
}

/// <summary>
/// Блокировка смещения по ближайшей оси X, Y или Z.
/// </summary>
public readonly record struct AxisLock(bool Active, double X, double Y, double Z, string Axis);

/// <summary>
/// Поиск привязки и осевая блокировка. Не знает про контролы и камеру.
/// Допуск привязки передаёт вызывающий код уже в единицах модели.
/// </summary>
public sealed class SnapService
{
    public SnapResult FindNearest(
        IEnumerable<Shape> shapes,
        double x,
        double y,
        double z,
        double tolerance,
        Shape? ignore = null)
    {
        var radiusSq = tolerance * tolerance;
        var bestDistance = double.MaxValue;
        var best = default(SnapPoint);
        var found = false;

        foreach (var shape in shapes)
        {
            if (ReferenceEquals(shape, ignore))
                continue;

            foreach (var point in shape.GetSnapPoints())
            {
                var dx = point.X - x;
                var dy = point.Y - y;
                var dz = point.Z - z;
                var distanceSq = dx * dx + dy * dy + dz * dz;
                if (distanceSq > radiusSq || distanceSq >= bestDistance)
                    continue;

                bestDistance = distanceSq;
                best = point;
                found = true;
            }
        }

        return found ? new SnapResult(true, best, best.Type) : SnapResult.None;
    }

    public AxisLock Lock(double originX, double originY, double originZ, double x, double y, double z)
    {
        var dx = x - originX;
        var dy = y - originY;
        var dz = z - originZ;
        var length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (length < 1e-6)
            return new AxisLock(false, x, y, z, "");

        var ax = Math.Abs(dx);
        var ay = Math.Abs(dy);
        var az = Math.Abs(dz);
        double along;
        string name;
        double lockedX = originX;
        double lockedY = originY;
        double lockedZ = originZ;
        if (ax >= ay && ax >= az)
        {
            along = ax;
            name = "X";
            lockedX = x;
        }
        else if (ay >= ax && ay >= az)
        {
            along = ay;
            name = "Y";
            lockedY = y;
        }
        else
        {
            along = az;
            name = "Z";
            lockedZ = z;
        }

        var degrees = Math.Acos(Math.Clamp(along / length, 0, 1)) * 180.0 / Math.PI;
        if (degrees > EditorSettings.AngleTolerance)
            return new AxisLock(false, x, y, z, "");

        return new AxisLock(true, lockedX, lockedY, lockedZ, name);
    }
}
