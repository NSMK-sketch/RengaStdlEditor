using System.Numerics;
using Eremex.AvaloniaUI.Controls3D;
using RengaStdlEditor.Models;

namespace RengaStdlEditor.Services;

/// <summary>
/// Линейный каркас фигуры для Graphics3DControl. Своей проекции здесь нет.
/// </summary>
public static class ShapeMeshBuilder
{
    public static MeshGeometry3D Create(Shape shape)
    {
        var mesh = new MeshGeometry3D
        {
            FillType = MeshFillType.Lines,
            PrimitiveSize = (float)Math.Max(1, shape.StrokeThickness)
        };
        var vertices = new List<Vertex3D>();
        var indices = new List<uint>();

        switch (shape)
        {
            case LineShape line:
                Edge(vertices, indices, line.X1, line.Y1, line.Z1, line.X2, line.Y2, line.Z2);
                break;
            case RectShape rect:
                Rect(vertices, indices, rect.X, rect.Y, rect.Z, rect.Width, rect.Height, 0);
                break;
            case CircleShape circle:
                Ring(vertices, indices, circle.CenterX, circle.CenterY, circle.Z, circle.Radius, circle.Radius, 0, 360);
                break;
            case ArcShape arc:
                Ring(vertices, indices, arc.CenterX, arc.CenterY, arc.Z, arc.Radius, arc.Radius, arc.StartAngle, GeometryMath.ClockwiseSweep(arc.StartAngle, arc.EndAngle));
                break;
            case SolidShape solid:
                Solid(vertices, indices, solid);
                break;
        }

        mesh.Vertices = vertices.ToArray();
        mesh.Indices = indices.ToArray();
        return mesh;
    }

    public static MeshGeometry3D Marker(SnapPoint point)
    {
        var mesh = new MeshGeometry3D { FillType = MeshFillType.Lines, PrimitiveSize = 2 };
        var vertices = new List<Vertex3D>();
        var indices = new List<uint>();
        const double s = 8;
        Edge(vertices, indices, point.X - s, point.Y, point.Z, point.X + s, point.Y, point.Z);
        Edge(vertices, indices, point.X, point.Y - s, point.Z, point.X, point.Y + s, point.Z);
        Edge(vertices, indices, point.X, point.Y, point.Z - s, point.X, point.Y, point.Z + s);
        mesh.Vertices = vertices.ToArray();
        mesh.Indices = indices.ToArray();
        return mesh;
    }

    public static MeshGeometry3D WorkPlane(double size)
    {
        var mesh = new MeshGeometry3D { FillType = MeshFillType.Triangles };
        mesh.Vertices =
        [
            new Vertex3D(new Vector3((float)-size, 0, (float)-size)),
            new Vertex3D(new Vector3((float)size, 0, (float)-size)),
            new Vertex3D(new Vector3((float)size, 0, (float)size)),
            new Vertex3D(new Vector3((float)-size, 0, (float)size))
        ];
        mesh.Indices = [0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2];
        return mesh;
    }

    private static void Solid(List<Vertex3D> vertices, List<uint> indices, SolidShape solid)
    {
        if (solid.IsBoolean)
        {
            if (solid.OperandA is not null)
                Solid(vertices, indices, solid.OperandA);
            if (solid.OperandB is not null)
                Solid(vertices, indices, solid.OperandB);
            return;
        }

        if (solid.IsBox)
        {
            Box(vertices, indices, solid.X, solid.Y, solid.Z, solid.Width, solid.Depth, solid.Height, solid.Kind == SolidKind.Pyramid);
            return;
        }

        if (solid.IsPath)
        {
            var rise = solid.Kind == SolidKind.Evolve ? solid.Height : 0;
            Ring(vertices, indices, solid.X, solid.Y, solid.Z, solid.Radius, solid.Radius, 0, 360);
            Ring(vertices, indices, solid.X2, solid.Y2, solid.Z + rise, solid.Radius, solid.Radius, 0, 360);
            Edge(vertices, indices, solid.X, solid.Y, solid.Z, solid.X2, solid.Y2, solid.Z + rise);
            return;
        }

        var radius = Math.Max(solid.Radius, 1);
        if (solid.Kind == SolidKind.Sphere)
        {
            Ring(vertices, indices, solid.X, solid.Y, solid.Z + radius, radius, radius, 0, 360);
            return;
        }

        var ry = solid.Kind == SolidKind.EllipticCylinder ? Math.Max(solid.Radius2, 1) : radius;
        Ring(vertices, indices, solid.X, solid.Y, solid.Z, radius, ry, 0, 360);
        var top = solid.Kind == SolidKind.Cone ? 1 : (solid.Kind == SolidKind.Loft ? Math.Max(solid.Radius2, 1) : radius);
        var topY = solid.Kind == SolidKind.EllipticCylinder ? ry : top;
        Ring(vertices, indices, solid.X, solid.Y, solid.Z + solid.Height, top, topY, 0, 360);
    }

    private static void Box(
        List<Vertex3D> vertices,
        List<uint> indices,
        double x,
        double y,
        double z,
        double width,
        double depth,
        double height,
        bool pyramid)
    {
        Rect(vertices, indices, x, y, z, width, depth, 0);
        if (pyramid)
        {
            var apexX = x + width / 2;
            var apexY = y + depth / 2;
            Edge(vertices, indices, x, y, z, apexX, apexY, z + height);
            Edge(vertices, indices, x + width, y, z, apexX, apexY, z + height);
            Edge(vertices, indices, x + width, y + depth, z, apexX, apexY, z + height);
            Edge(vertices, indices, x, y + depth, z, apexX, apexY, z + height);
            return;
        }

        Rect(vertices, indices, x, y, z + height, width, depth, 0);
        Edge(vertices, indices, x, y, z, x, y, z + height);
        Edge(vertices, indices, x + width, y, z, x + width, y, z + height);
        Edge(vertices, indices, x + width, y + depth, z, x + width, y + depth, z + height);
        Edge(vertices, indices, x, y + depth, z, x, y + depth, z + height);
    }

    private static void Rect(
        List<Vertex3D> vertices,
        List<uint> indices,
        double x,
        double y,
        double z,
        double width,
        double depth,
        double _)
    {
        Edge(vertices, indices, x, y, z, x + width, y, z);
        Edge(vertices, indices, x + width, y, z, x + width, y + depth, z);
        Edge(vertices, indices, x + width, y + depth, z, x, y + depth, z);
        Edge(vertices, indices, x, y + depth, z, x, y, z);
    }

    private static void Ring(
        List<Vertex3D> vertices,
        List<uint> indices,
        double cx,
        double cy,
        double z,
        double radiusX,
        double radiusY,
        double startDegrees,
        double endDegrees)
    {
        if (radiusX < 1e-3 && radiusY < 1e-3)
            return;

        var sweep = endDegrees;
        if (sweep < 0.05)
            return;

        var closed = sweep > 359.9;
        var steps = Math.Max(8, (int)(sweep / 12));
        double previousX = 0, previousY = 0;
        var started = false;
        for (var i = 0; i <= steps; i++)
        {
            var degrees = startDegrees + sweep * i / steps;
            var radians = degrees * Math.PI / 180.0;
            var x = cx + radiusX * Math.Cos(radians);
            var y = cy + radiusY * Math.Sin(radians);
            if (started)
                Edge(vertices, indices, previousX, previousY, z, x, y, z);
            previousX = x;
            previousY = y;
            started = true;
        }

        if (closed)
            Edge(vertices, indices, previousX, previousY, z, cx + radiusX, cy, z);
    }

    private static void Edge(
        List<Vertex3D> vertices,
        List<uint> indices,
        double x1,
        double y1,
        double z1,
        double x2,
        double y2,
        double z2)
    {
        var start = (uint)vertices.Count;
        vertices.Add(new Vertex3D(SceneSpace.ToWorld(x1, y1, z1)));
        vertices.Add(new Vertex3D(SceneSpace.ToWorld(x2, y2, z2)));
        indices.Add(start);
        indices.Add(start + 1);
    }
}
