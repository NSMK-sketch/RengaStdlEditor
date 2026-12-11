namespace RengaStdlEditor.ViewModels;

public enum DrawingTool
{
    Select,
    Line,
    Rectangle,
    Circle,
    Arc,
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

/// <summary>
/// Точка холста в пикселях. ViewModel не ссылается на Avalonia.Point.
/// </summary>
public readonly record struct CanvasPoint(double X, double Y, double Z = 0);
