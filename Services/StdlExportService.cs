using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using RengaStdlEditor.Models;

namespace RengaStdlEditor.Services;

/// <summary>
/// Собирает шаблон стиля объекта инженерной системы: configuration.json и run.lua.
/// Линии, прямоугольники, окружности и дуги холста становятся кривыми GeometrySet2D
/// символьной и условной геометрии. RstBuilder, если найден рядом с проектом, пишет drawing.rst.
/// </summary>
public sealed class StdlExportService
{
    public const string StdlVersion = "4.4";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public string Export(string folderPath, IEnumerable<Shape> shapes)
    {
        Directory.CreateDirectory(folderPath);
        var list = shapes.ToList();
        var configurationPath = Path.Combine(folderPath, "configuration.json");
        var luaPath = Path.Combine(folderPath, "run.lua");
        var rstPath = Path.Combine(folderPath, "drawing.rst");

        File.WriteAllText(configurationPath, JsonSerializer.Serialize(CreateConfiguration(), JsonOptions), Utf8);
        File.WriteAllText(luaPath, CreateLua(list), Utf8);

        var builder = FindRstBuilder();
        if (builder is null)
            return $"Сохранено: {folderPath}. RstBuilder не найден, drawing.rst не собран.";

        BuildRst(builder, configurationPath, luaPath, rstPath);
        return $"Сохранено: {folderPath}";
    }

    private static object CreateConfiguration() => new
    {
        metadata = new
        {
            defaultName = "Чертёж",
            description = "Символ из линий, прямоугольников, окружностей и дуг",
            version = "1.0.0",
            author = "RengaStdlEditor"
        },
        styleParameters = new object[]
        {
            new
            {
                name = "General",
                text = "Общие",
                @params = new object[]
                {
                    new
                    {
                        name = "Material",
                        text = "Материал",
                        type = "Id",
                        entityTypeId = "0abcb18f-0aaf-4509-bf89-5c5fad9d5d8b"
                    }
                }
            },
            new
            {
                name = "Port",
                text = "Порт",
                @params = new object[]
                {
                    new
                    {
                        name = "ConnectionType",
                        text = "Тип соединения",
                        type = "CoreEnum",
                        coreEnumType = "PipeConnectorType",
                        @default = "Weld"
                    },
                    new
                    {
                        name = "NominalDiameter",
                        text = "Условный диаметр",
                        type = "Length",
                        @default = 20,
                        min = 1,
                        max = 1000000
                    }
                }
            }
        },
        ports = new object[]
        {
            new
            {
                name = "Port",
                text = "Порт",
                flowDirection = "InletAndOutlet",
                systemCategories = new[] { "OtherPipeSystem" }
            }
        }
    };

    private static string CreateLua(IReadOnlyList<Shape> shapes)
    {
        var points = shapes.SelectMany(SamplePoints).ToList();
        foreach (var solid in shapes.OfType<SolidShape>())
            solid.CollectPlanPoints(points);
        var midX = 0.0;
        var midY = 0.0;
        var width = 10.0;
        var height = 10.0;
        if (points.Count > 0)
        {
            var minX = points.Min(point => point.X);
            var maxX = points.Max(point => point.X);
            var minY = points.Min(point => point.Y);
            var maxY = points.Max(point => point.Y);
            midX = (minX + maxX) / 2;
            midY = (minY + maxY) / 2;
            width = Math.Max(1, maxX - minX);
            height = Math.Max(1, maxY - minY);
        }

        var curves = new StringBuilder();
        foreach (var shape in shapes)
            AppendCurve(curves, shape, midX, midY);

        var hasCurves = curves.Length > 0;
        if (!hasCurves)
            curves.AppendLine("  -- На холсте нет плоских фигур.");

        var solids = new StringBuilder();
        foreach (var solid in shapes.OfType<SolidShape>())
        {
            solids.Append("  detailedGeometry:AddSolid(")
                .Append(SolidLua(solid, midX, midY))
                .AppendLine(")");
        }

        var hasSolids = solids.Length > 0;
        var thickness = hasSolids
            ? shapes.OfType<SolidShape>().Select(PeakHeight).DefaultIfEmpty(10).Max()
            : 10;
        var body = hasSolids
            ? solids.ToString().TrimEnd()
            : $"  detailedGeometry:AddSolid(CreateBlock({N(width)}, {N(height)}, thickness))";
        var onFace = hasCurves
            ? "  detailedGeometry:AddGeometrySet2D(MakeDrawing(), face)"
            : "  -- Плоских фигур нет.";

        return $$"""
            -- Шаблон стиля объекта инженерной системы.
            -- 1 пиксель холста = 1 мм. Ось Y холста смотрит вниз, в STDL — вверх.
            -- Чертёж сдвинут так, чтобы его центр оказался в начале координат.
            -- В модели линии лежат на верхней грани пластины.
            -- Сборка: RstBuilder.exe configuration.json run.lua -s {{StdlVersion}} -o drawing.rst

            local parameters = Style.GetParameterValues()
            local thickness = {{N(thickness)}}

            local function MakeDrawing()
              local geometry = GeometrySet2D()
            {{curves.ToString().TrimEnd()}}
              return geometry
            end

            local function MakeModel()
              local model = ModelGeometry()
              model:AddGeometrySet2D(MakeDrawing())
              return model
            end

            Style.SetSymbolGeometry(MakeModel())
            Style.SetSymbolicGeometry(MakeModel())

            -- Пластина в плоскости XY, чертёж на верхней грани: нормаль вверх, ось X вправо.
            local face = Placement3D(Point3D(0, 0, thickness), Vector3D(0, 0, 1), Vector3D(1, 0, 0))
            local detailedGeometry = ModelGeometry()
            {{body}}
            {{onFace}}
            Style.SetDetailedGeometry(detailedGeometry)

            local port = Style.GetPort("Port")
            port:SetPlacement(Placement3D(Point3D(0, 0, 0), Vector3D(-1, 0, 0), Vector3D(0, 1, 0)))
            port:SetPipeParameters(parameters.Port.ConnectionType, parameters.Port.NominalDiameter)
            """;
    }

    private static double PeakHeight(SolidShape solid)
    {
        if (solid.IsBoolean)
        {
            var left = solid.OperandA is null ? 0 : PeakHeight(solid.OperandA);
            var right = solid.OperandB is null ? 0 : PeakHeight(solid.OperandB);
            return Math.Max(1, Math.Max(left, right));
        }

        if (solid.Kind == SolidKind.Sphere)
            return Math.Max(1, solid.Radius * 2);

        return Math.Max(1, solid.Height);
    }

    private static string SolidLua(SolidShape solid, double midX, double midY)
    {
        if (solid.IsBoolean)
        {
            var operation = solid.Kind switch
            {
                SolidKind.Subtract => "Subtract",
                SolidKind.Intersect => "Intersect",
                _ => "Unite"
            };
            var left = solid.OperandA is null ? "CreateBlock(1, 1, 1)" : SolidLua(solid.OperandA, midX, midY);
            var right = solid.OperandB is null ? "CreateBlock(1, 1, 1)" : SolidLua(solid.OperandB, midX, midY);
            return operation + "(" + left + ", " + right + ")";
        }

        var height = Math.Max(1, solid.Height);
        if (solid.IsBox)
        {
            var boxWidth = Math.Max(1, Math.Abs(solid.Width));
            var boxDepth = Math.Max(1, Math.Abs(solid.Depth));
            var place = Placement(solid.X + solid.Width / 2, solid.Y + solid.Depth / 2, solid.Z, midX, midY);
            return solid.Kind switch
            {
                SolidKind.Prism => "CreateRightPrism({"
                    + Point2( -boxWidth / 2, -boxDepth / 2)
                    + ", " + Point2(boxWidth / 2, -boxDepth / 2)
                    + ", " + Point2(boxWidth / 2, boxDepth / 2)
                    + ", " + Point2(-boxWidth / 2, boxDepth / 2)
                    + "}, " + N(height) + ", " + place + ")",
                SolidKind.Pyramid => "CreateRectangularPyramid(" + N(boxWidth) + ", " + N(boxDepth) + ", " + N(height) + ", " + place + ")",
                SolidKind.Extrude => "Extrude(CreateRectangle2D(Point2D(0, 0), 0, " + N(boxWidth) + ", " + N(boxDepth) + "), ExtrusionParameters(" + N(height) + "), " + place + ")",
                _ => "CreateBlock(" + N(boxWidth) + ", " + N(boxDepth) + ", " + N(height) + ", " + place + ")"
            };
        }

        var radius = Math.Max(1, solid.Radius);
        var placeAtBase = Placement(solid.X, solid.Y, solid.Z, midX, midY);
        return solid.Kind switch
        {
            SolidKind.Cylinder => "CreateRightCircularCylinder(" + N(radius) + ", " + N(height) + ", " + placeAtBase + ")",
            SolidKind.EllipticCylinder => "CreateRightEllipticalCylinder(" + N(radius) + ", " + N(Math.Max(1, solid.Radius2)) + ", " + N(height) + ", " + placeAtBase + ")",
            SolidKind.Sphere => "CreateSphere(" + N(radius) + ", " + Point3(solid.X, solid.Y, radius + solid.Z, midX, midY) + ")",
            SolidKind.Cone => "CreateRightCircularCone(" + N(radius) + ", " + N(height) + ", " + placeAtBase + ")",
            SolidKind.Loft => LoftLua(solid, midX, midY, radius, height),
            SolidKind.SweptDisk => "CreateSweptDiskSolid(" + N(radius) + ", " + N(Math.Max(0, solid.Radius2)) + ", CreateLineSegment3D("
                + Point3(solid.X, solid.Y, solid.Z, midX, midY) + ", " + Point3(solid.X2, solid.Y2, solid.Z, midX, midY) + "))",
            SolidKind.Evolve => EvolveLua(solid, midX, midY, radius),
            SolidKind.Revolve => RevolveLua(solid, midX, midY, radius, height),
            _ => "CreateBlock(10, 10, 10)"
        };
    }

    private static string LoftLua(SolidShape solid, double midX, double midY, double radius, double height)
    {
        var top = Math.Max(1, solid.Radius2);
        return "Loft({CreateCircle2D(Point2D(0, 0), " + N(radius) + "), CreateCircle2D(Point2D(0, 0), " + N(top) + ")}, {"
            + Placement(solid.X, solid.Y, solid.Z, midX, midY) + ", "
            + Placement(solid.X, solid.Y, height + solid.Z, midX, midY) + "})";
    }

    private static string EvolveLua(SolidShape solid, double midX, double midY, double radius)
    {
        var rise = Math.Max(0, solid.Height);
        var dx = solid.X2 - solid.X;
        var dy = solid.Y - solid.Y2;
        var length = Math.Sqrt(dx * dx + dy * dy + rise * rise);
        if (length < 1e-6)
            length = 1;

        var zx = dx / length;
        var zy = dy / length;
        var zz = rise / length;
        var flat = Math.Sqrt(zx * zx + zy * zy);
        var xx = flat < 1e-6 ? 1 : -zy / flat;
        var xy = flat < 1e-6 ? 0 : zx / flat;
        var start = Point3(solid.X, solid.Y, solid.Z, midX, midY);
        var end = Point3(solid.X2, solid.Y2, rise + solid.Z, midX, midY);
        return "Evolve(CreateCircle2D(Point2D(0, 0), " + N(radius) + "), Placement3D(" + start
            + ", Vector3D(" + N(zx) + ", " + N(zy) + ", " + N(zz) + "), Vector3D(" + N(xx) + ", " + N(xy) + ", 0)), CreateLineSegment3D("
            + start + ", " + end + "))";
    }

    private static string RevolveLua(SolidShape solid, double midX, double midY, double radius, double height)
    {
        var radians = solid.Angle * Math.PI / 180.0;
        if (radians < 0.05)
            radians = Math.PI * 2;

        return "Revolve(CreateLineSegment2D(Point2D(" + N(radius) + ", 0), Point2D(" + N(radius) + ", " + N(height)
            + ")), Placement3D(Point3D(0, 0, 0), Vector3D(1, 0, 0), Vector3D(0, 1, 0)), CreateZAxis3D(), RevolutionParameters("
            + N(radians) + ")):Shift(" + N(solid.X - midX) + ", " + N(midY - solid.Y) + ", " + N(solid.Z) + ")";
    }

    private static string Placement(double x, double y, double z, double midX, double midY)
        => "Placement3D(" + Point3(x, y, z, midX, midY) + ", Vector3D(0, 0, 1), Vector3D(1, 0, 0))";

    private static string Point2(double x, double y)
        => "Point2D(" + N(x) + ", " + N(y) + ")";

    private static string Point3(double x, double y, double z, double midX, double midY)
        => "Point3D(" + N(x - midX) + ", " + N(midY - y) + ", " + N(z) + ")";

    private static void AppendCurve(StringBuilder lua, Shape shape, double midX, double midY)
    {
        switch (shape)
        {
            case LineShape line:
                lua.Append("  geometry:AddCurve(CreateLineSegment2D(")
                    .Append(Point(line.X1, line.Y1, midX, midY))
                    .Append(", ")
                    .Append(Point(line.X2, line.Y2, midX, midY))
                    .AppendLine("))");
                break;
            case RectShape rect:
                var rectWidth = Math.Abs(rect.Width);
                var rectHeight = Math.Abs(rect.Height);
                if (rectWidth < 1e-6 || rectHeight < 1e-6)
                    return;

                lua.Append("  geometry:AddCurve(CreateRectangle2D(")
                    .Append(Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2, midX, midY))
                    .Append(", 0, ")
                    .Append(N(rectWidth))
                    .Append(", ")
                    .Append(N(rectHeight))
                    .AppendLine("))");
                break;
            case CircleShape circle:
                if (circle.Radius < 1e-6)
                    return;

                lua.Append("  geometry:AddCurve(CreateCircle2D(")
                    .Append(Point(circle.CenterX, circle.CenterY, midX, midY))
                    .Append(", ")
                    .Append(N(circle.Radius))
                    .AppendLine("))");
                break;
            case ArcShape arc:
                if (arc.Radius < 1e-6 || GeometryMath.ClockwiseSweep(arc.StartAngle, arc.EndAngle) < 0.05)
                    return;

                var start = PointOnArc(arc, arc.StartAngle);
                var end = PointOnArc(arc, arc.EndAngle);
                lua.Append("  geometry:AddCurve(CreateArc2DByCenterStartEndPoints(")
                    .Append(Point(arc.CenterX, arc.CenterY, midX, midY))
                    .Append(", ")
                    .Append(Point(start.X, start.Y, midX, midY))
                    .Append(", ")
                    .Append(Point(end.X, end.Y, midX, midY))
                    .AppendLine(", false))");
                break;
        }
    }

    private static IEnumerable<(double X, double Y)> SamplePoints(Shape shape)
    {
        switch (shape)
        {
            case LineShape line:
                yield return (line.X1, line.Y1);
                yield return (line.X2, line.Y2);
                yield break;
            case RectShape rect:
                yield return (rect.X, rect.Y);
                yield return (rect.X + rect.Width, rect.Y + rect.Height);
                yield break;
            case CircleShape circle:
                yield return (circle.CenterX - circle.Radius, circle.CenterY - circle.Radius);
                yield return (circle.CenterX + circle.Radius, circle.CenterY + circle.Radius);
                yield break;
            case ArcShape arc:
                yield return (arc.CenterX - arc.Radius, arc.CenterY - arc.Radius);
                yield return (arc.CenterX + arc.Radius, arc.CenterY + arc.Radius);
                yield break;
        }
    }

    private static (double X, double Y) PointOnArc(ArcShape arc, double degrees)
    {
        var radians = degrees * Math.PI / 180.0;
        return (
            arc.CenterX + arc.Radius * Math.Cos(radians),
            arc.CenterY + arc.Radius * Math.Sin(radians));
    }

    private static string Point(double x, double y, double midX, double midY)
        => $"Point2D({N(x - midX)}, {N(midY - y)})";

    private static string N(double value)
        => value.ToString("0.######", CultureInfo.InvariantCulture);

    private static string? FindRstBuilder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "RengaSTDLSDK", "RstBuilder", "RstBuilder.exe");
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private static void BuildRst(string builderPath, string configurationPath, string luaPath, string rstPath)
    {
        var start = new ProcessStartInfo
        {
            FileName = builderPath,
            WorkingDirectory = Path.GetDirectoryName(builderPath),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add(configurationPath);
        start.ArgumentList.Add(luaPath);
        start.ArgumentList.Add("-s");
        start.ArgumentList.Add(StdlVersion);
        start.ArgumentList.Add("-o");
        start.ArgumentList.Add(rstPath);

        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("Не удалось запустить RstBuilder.");
        var errorTask = process.StandardError.ReadToEndAsync();
        var outputTask = process.StandardOutput.ReadToEndAsync();
        process.WaitForExit();
        var error = errorTask.GetAwaiter().GetResult();
        var output = outputTask.GetAwaiter().GetResult();
        if (process.ExitCode == 0)
            return;

        var message = string.IsNullOrWhiteSpace(error) ? output : error;
        throw new InvalidOperationException(
            string.IsNullOrWhiteSpace(message) ? "RstBuilder не собрал шаблон." : message.Trim());
    }
}
