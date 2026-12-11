using System.Numerics;

namespace RengaStdlEditor.Services;

/// <summary>
/// Оси контрола: X вправо, Y вверх, Z на наблюдателя.
/// План фигуры — X и Y холста, высота фигуры — её Z и становится мировой Y.
/// </summary>
public static class SceneSpace
{
    public static Vector3 ToWorld(double x, double y, double z)
        => new((float)x, (float)z, (float)y);

    public static (double X, double Y, double Z) ToShape(Vector3 world)
        => (world.X, world.Z, world.Y);
}
