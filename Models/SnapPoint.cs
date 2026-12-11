namespace RengaStdlEditor.Models;

public enum SnapType
{
    Endpoint,
    Midpoint,
    Center
}

/// <summary>
/// Характерная точка фигуры в координатах холста. Не зависит от Avalonia.
/// </summary>
public readonly record struct SnapPoint(double X, double Y, SnapType Type, double Z = 0);
