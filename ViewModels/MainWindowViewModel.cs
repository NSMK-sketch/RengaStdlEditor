using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RengaStdlEditor.Models;
using RengaStdlEditor.Services;

namespace RengaStdlEditor.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly IFolderPicker _folderPicker;
    private readonly StdlExportService _export;

    private Shape? _draftShape;
    private bool _arcAwaitingEnd;
    private bool _solidRaising;
    private SolidShape? _booleanFirst;
    private double _anchorX;
    private double _anchorY;

    public ObservableCollection<Shape> Shapes { get; } = new();

    [ObservableProperty]
    private Shape? _selectedShape;

    [ObservableProperty]
    private DrawingTool _currentTool = DrawingTool.Select;

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private Shape? _activeDraft;

    [ObservableProperty]
    private string _dynamicCaption = "";

    public ObservableCollection<DynamicField> DynamicFields { get; } = new();

    public bool ShowDynamicInput => CurrentTool != DrawingTool.Select;

    private Shape? Draft
    {
        get => _draftShape;
        set
        {
            _draftShape = value;
            ActiveDraft = value;
        }
    }

    public bool HasSelection => SelectedShape is not null;

    public bool IsSelectTool => CurrentTool == DrawingTool.Select;
    public bool IsLineTool => CurrentTool == DrawingTool.Line;
    public bool IsRectangleTool => CurrentTool == DrawingTool.Rectangle;
    public bool IsCircleTool => CurrentTool == DrawingTool.Circle;
    public bool IsArcTool => CurrentTool == DrawingTool.Arc;
    public bool IsBlockTool => CurrentTool == DrawingTool.Block;
    public bool IsCylinderTool => CurrentTool == DrawingTool.Cylinder;
    public bool IsEllipticCylinderTool => CurrentTool == DrawingTool.EllipticCylinder;
    public bool IsPrismTool => CurrentTool == DrawingTool.Prism;
    public bool IsSphereTool => CurrentTool == DrawingTool.Sphere;
    public bool IsConeTool => CurrentTool == DrawingTool.Cone;
    public bool IsPyramidTool => CurrentTool == DrawingTool.Pyramid;
    public bool IsSweptDiskTool => CurrentTool == DrawingTool.SweptDisk;
    public bool IsExtrudeTool => CurrentTool == DrawingTool.Extrude;
    public bool IsLoftTool => CurrentTool == DrawingTool.Loft;
    public bool IsEvolveTool => CurrentTool == DrawingTool.Evolve;
    public bool IsRevolveTool => CurrentTool == DrawingTool.Revolve;
    public bool IsUniteTool => CurrentTool == DrawingTool.Unite;
    public bool IsSubtractTool => CurrentTool == DrawingTool.Subtract;
    public bool IsIntersectTool => CurrentTool == DrawingTool.Intersect;

    public MainWindowViewModel(IFolderPicker folderPicker, StdlExportService export)
    {
        _folderPicker = folderPicker;
        _export = export;
        UpdateToolStatus();
    }

    /// <summary>Конструктор для предпросмотра окна в дизайнере.</summary>
    public MainWindowViewModel()
        : this(new DesignTimeFolderPicker(), new StdlExportService())
    {
    }

    partial void OnCurrentToolChanged(DrawingTool value)
    {
        OnPropertyChanged(nameof(IsSelectTool));
        OnPropertyChanged(nameof(IsLineTool));
        OnPropertyChanged(nameof(IsRectangleTool));
        OnPropertyChanged(nameof(IsCircleTool));
        OnPropertyChanged(nameof(IsArcTool));
        OnPropertyChanged(nameof(IsBlockTool));
        OnPropertyChanged(nameof(IsCylinderTool));
        OnPropertyChanged(nameof(IsEllipticCylinderTool));
        OnPropertyChanged(nameof(IsPrismTool));
        OnPropertyChanged(nameof(IsSphereTool));
        OnPropertyChanged(nameof(IsConeTool));
        OnPropertyChanged(nameof(IsPyramidTool));
        OnPropertyChanged(nameof(IsSweptDiskTool));
        OnPropertyChanged(nameof(IsExtrudeTool));
        OnPropertyChanged(nameof(IsLoftTool));
        OnPropertyChanged(nameof(IsEvolveTool));
        OnPropertyChanged(nameof(IsRevolveTool));
        OnPropertyChanged(nameof(IsUniteTool));
        OnPropertyChanged(nameof(IsSubtractTool));
        OnPropertyChanged(nameof(IsIntersectTool));
        CancelGesture();
        OnPropertyChanged(nameof(ShowDynamicInput));
        UpdateToolStatus();
    }

    partial void OnSelectedShapeChanged(Shape? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        DeleteSelectedCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void SetTool(DrawingTool tool) => CurrentTool = tool;

    /// <summary>Холст сообщает начало жеста. Фигуру создаёт только ViewModel.</summary>
    [RelayCommand]
    private void BeginDraw(CanvasPoint point)
    {
        if (CurrentTool == DrawingTool.Select)
        {
            SyncDynamicInput();
            return;
        }

        if (IsBooleanTool(CurrentTool))
        {
            PickBooleanOperand(point);
            return;
        }

        if (CurrentTool == DrawingTool.Arc && _arcAwaitingEnd && Draft is ArcShape arc)
        {
            ApplyArcEnd(arc, point.X, point.Y);
            SyncDynamicInput();
            return;
        }

        _anchorX = point.X;
        _anchorY = point.Y;
        Draft = CurrentTool switch
        {
            DrawingTool.Line => new LineShape { X1 = point.X, Y1 = point.Y, Z1 = point.Z, X2 = point.X, Y2 = point.Y, Z2 = point.Z },
            DrawingTool.Rectangle => new RectShape { X = point.X, Y = point.Y, Z = point.Z },
            DrawingTool.Circle => new CircleShape { CenterX = point.X, CenterY = point.Y, Z = point.Z },
            DrawingTool.Arc => new ArcShape { CenterX = point.X, CenterY = point.Y, Z = point.Z, EndAngle = 90 },
            _ when IsSolidTool(CurrentTool) => CreateSolid(CurrentTool, point),
            _ => null
        };

        if (Draft is null)
        {
            SyncDynamicInput();
            return;
        }

        _arcAwaitingEnd = false;
        _solidRaising = false;
        Shapes.Add(Draft);
        SelectedShape = Draft;
        SyncDynamicInput();
    }

    [RelayCommand]
    private void UpdateDraw(CanvasPoint point)
    {
        switch (Draft)
        {
            case LineShape line:
                line.X2 = point.X;
                line.Y2 = point.Y;
                line.Z2 = point.Z;
                break;
            case RectShape rect:
                rect.X = Math.Min(_anchorX, point.X);
                rect.Y = Math.Min(_anchorY, point.Y);
                rect.Width = Math.Abs(point.X - _anchorX);
                rect.Height = Math.Abs(point.Y - _anchorY);
                break;
            case CircleShape circle:
                circle.Radius = GeometryMath.Hypot(point.X - circle.CenterX, point.Y - circle.CenterY);
                break;
            case ArcShape arc when !_arcAwaitingEnd:
                ApplyArcStart(arc, point.X, point.Y);
                break;
            case ArcShape arc:
                ApplyArcEnd(arc, point.X, point.Y);
                break;
            case SolidShape solid:
                ApplySolid(solid, point.X, point.Y);
                break;
        }
    }

    [RelayCommand]
    private void EndDraw(CanvasPoint point)
    {
        if (Draft is null)
            return;

        UpdateDraw(point);

        if (CurrentTool == DrawingTool.Arc && !_arcAwaitingEnd && Draft is ArcShape)
        {
            if (IsDegenerate(Draft))
            {
                RemoveDraft();
                StatusText = "Дуга отменена: слишком маленький радиус.";
                SyncDynamicInput();
                return;
            }

            _arcAwaitingEnd = true;
            StatusText = "Кликните ещё раз или введите конечный угол.";
            SyncDynamicInput();
            return;
        }

        if (CurrentTool == DrawingTool.Arc && _arcAwaitingEnd)
        {
            _arcAwaitingEnd = false;
            Draft = null;
            StatusText = "Дуга добавлена. Углы можно поправить на панели свойств.";
            SyncDynamicInput();
            return;
        }

        if (Draft is SolidShape solid)
        {
            if (!_solidRaising && solid.Kind != SolidKind.Sphere)
            {
                if (IsDegenerate(solid))
                {
                    RemoveDraft();
                    StatusText = "Тело отменено: размер слишком мал.";
                    SyncDynamicInput();
                    return;
                }

                if (solid.Kind == SolidKind.Loft && solid.Radius2 < 1)
                    solid.Radius2 = Math.Max(1, solid.Radius * 0.6);

                _solidRaising = true;
                StatusText = solid.IsPath
                    ? "Задайте радиус трубы кликом или числом."
                    : "Задайте высоту кликом или числом.";
                SyncDynamicInput();
                return;
            }

            if (IsDegenerate(solid))
            {
                RemoveDraft();
                StatusText = "Тело отменено: размер слишком мал.";
                SyncDynamicInput();
                return;
            }

            _solidRaising = false;
            Draft = null;
            StatusText = $"{solid.DisplayName} добавлено.";
            SyncDynamicInput();
            return;
        }

        if (IsDegenerate(Draft))
        {
            RemoveDraft();
            StatusText = "Фигура отменена: размер слишком мал.";
            SyncDynamicInput();
            return;
        }

        Draft = null;
        StatusText = "Фигура добавлена.";
        SyncDynamicInput();
    }

    /// <summary>
    /// Принимает уже разобранные числа динамического ввода для текущего шага фигуры.
    /// </summary>
    public bool TryApplyDynamic(IReadOnlyList<double> values)
    {
        if (CurrentTool == DrawingTool.Select || values.Count == 0)
            return false;

        if (Draft is null)
        {
            if (values.Count < 2)
                return false;

            var elevation = values.Count >= 3 ? values[2] : 0;
            BeginDraw(new CanvasPoint(values[0], values[1], elevation));
            if (Draft is null)
                return false;

            StatusText = CurrentTool switch
            {
                DrawingTool.Line => "Первая точка задана. Введите длину и угол или кликните вторую точку.",
                DrawingTool.Rectangle => "Угол задан. Введите ширину и высоту или кликните противоположный угол.",
                DrawingTool.Circle => "Центр задан. Введите радиус или кликните точку на окружности.",
                DrawingTool.Arc => "Центр задан. Введите радиус и начальный угол или укажите их мышью.",
                _ when IsSolidTool(CurrentTool) => "Точка задана. Введите размер или укажите его мышью.",
                _ => StatusText
            };
            return true;
        }

        switch (CurrentTool)
        {
            case DrawingTool.Line when Draft is LineShape line && values.Count >= 2:
                if (values[0] < 1)
                {
                    StatusText = "Длина слишком мала.";
                    return false;
                }

                var lineRadians = values[1] * Math.PI / 180.0;
                EndDraw(new CanvasPoint(
                    line.X1 + values[0] * Math.Cos(lineRadians),
                    line.Y1 + values[0] * Math.Sin(lineRadians)));
                return true;
            case DrawingTool.Rectangle when values.Count >= 2:
                EndDraw(new CanvasPoint(_anchorX + values[0], _anchorY + values[1]));
                return true;
            case DrawingTool.Circle when Draft is CircleShape circle && values.Count >= 1:
                if (values[0] < 1)
                {
                    StatusText = "Радиус слишком мал.";
                    return false;
                }

                EndDraw(new CanvasPoint(circle.CenterX + values[0], circle.CenterY));
                return true;
            case DrawingTool.Arc when Draft is ArcShape arc && !_arcAwaitingEnd && values.Count >= 2:
                if (values[0] < 1)
                {
                    StatusText = "Радиус слишком мал.";
                    return false;
                }

                var startRadians = values[1] * Math.PI / 180.0;
                EndDraw(new CanvasPoint(
                    arc.CenterX + values[0] * Math.Cos(startRadians),
                    arc.CenterY + values[0] * Math.Sin(startRadians)));
                return true;
            case DrawingTool.Arc when Draft is ArcShape arc && values.Count >= 1:
                var endRadians = values[0] * Math.PI / 180.0;
                EndDraw(new CanvasPoint(
                    arc.CenterX + Math.Max(arc.Radius, 1) * Math.Cos(endRadians),
                    arc.CenterY + Math.Max(arc.Radius, 1) * Math.Sin(endRadians)));
                return true;
            case var tool when IsSolidTool(tool) && Draft is SolidShape solid:
                return ApplySolidNumbers(solid, values);
            default:
                return false;
        }
    }

    [RelayCommand]
    private void SelectShape(Shape? shape) => SelectedShape = shape;

    [RelayCommand]
    private void TranslateSelected(CanvasPoint delta)
    {
        if (CurrentTool != DrawingTool.Select || SelectedShape is null)
            return;

        if (Math.Abs(delta.X) < double.Epsilon && Math.Abs(delta.Y) < double.Epsilon)
            return;

        SelectedShape.Translate(delta.X, delta.Y);
    }

    [RelayCommand(CanExecute = nameof(CanDeleteSelected))]
    private void DeleteSelected()
    {
        if (SelectedShape is null)
            return;

        if (ReferenceEquals(Draft, SelectedShape))
        {
            Draft = null;
            _arcAwaitingEnd = false;
            _solidRaising = false;
            if (ReferenceEquals(_booleanFirst, SelectedShape))
                _booleanFirst = null;
        }

        Shapes.Remove(SelectedShape);
        SelectedShape = null;
        StatusText = "Фигура удалена.";
        SyncDynamicInput();
    }

    private bool CanDeleteSelected() => SelectedShape is not null;

    [RelayCommand]
    private async Task ExportStdlAsync()
    {
        var folder = await _folderPicker.PickFolderAsync();
        if (string.IsNullOrWhiteSpace(folder))
        {
            StatusText = "Экспорт отменён.";
            return;
        }

        try
        {
            StatusText = _export.Export(folder, Shapes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            StatusText = $"Ошибка экспорта: {ex.Message}";
        }
    }

    private void SyncDynamicInput()
    {
        DynamicFields.Clear();
        if (CurrentTool == DrawingTool.Select)
        {
            DynamicCaption = "";
            return;
        }

        if (IsBooleanTool(CurrentTool))
        {
            DynamicCaption = _booleanFirst is null ? "Первое тело" : "Второе тело";
            return;
        }

        if (Draft is null)
        {
            var center = CurrentTool is DrawingTool.Circle or DrawingTool.Arc
                or DrawingTool.Cylinder or DrawingTool.EllipticCylinder or DrawingTool.Sphere
                or DrawingTool.Cone or DrawingTool.Loft or DrawingTool.Revolve;
            DynamicCaption = center ? "Центр" : "Точка";
            DynamicFields.Add(new DynamicField(center ? "Центр X" : "X"));
            DynamicFields.Add(new DynamicField(center ? "Центр Y" : "Y"));
            DynamicFields.Add(new DynamicField("Z"));
            return;
        }

        switch (CurrentTool)
        {
            case DrawingTool.Line:
                DynamicCaption = "Отрезок";
                DynamicFields.Add(new DynamicField("Длина"));
                DynamicFields.Add(new DynamicField("Угол"));
                break;
            case DrawingTool.Rectangle:
                DynamicCaption = "Размер";
                DynamicFields.Add(new DynamicField("Ширина"));
                DynamicFields.Add(new DynamicField("Высота"));
                break;
            case DrawingTool.Circle:
                DynamicCaption = "Радиус";
                DynamicFields.Add(new DynamicField("Радиус"));
                break;
            case DrawingTool.Arc when !_arcAwaitingEnd:
                DynamicCaption = "Начало дуги";
                DynamicFields.Add(new DynamicField("Радиус"));
                DynamicFields.Add(new DynamicField("Начальный угол"));
                break;
            case DrawingTool.Arc:
                DynamicCaption = "Конец дуги";
                DynamicFields.Add(new DynamicField("Конечный угол"));
                break;
            case var tool when IsSolidTool(tool) && Draft is SolidShape solid:
                FillSolidFields(solid);
                break;
        }
    }

    private void FillSolidFields(SolidShape solid)
    {
        if (_solidRaising)
        {
            if (solid.IsPath)
            {
                DynamicCaption = "Радиус";
                DynamicFields.Add(new DynamicField("Радиус"));
                return;
            }

            DynamicCaption = "Высота";
            DynamicFields.Add(new DynamicField("Высота"));
            if (solid.Kind == SolidKind.Loft)
                DynamicFields.Add(new DynamicField("Верхний радиус"));
            return;
        }

        if (solid.IsBox)
        {
            DynamicCaption = "Основание";
            DynamicFields.Add(new DynamicField("Ширина"));
            DynamicFields.Add(new DynamicField("Глубина"));
            return;
        }

        if (solid.Kind == SolidKind.EllipticCylinder)
        {
            DynamicCaption = "Эллипс";
            DynamicFields.Add(new DynamicField("Радиус X"));
            DynamicFields.Add(new DynamicField("Радиус Y"));
            return;
        }

        if (solid.IsPath || solid.Kind == SolidKind.Revolve)
        {
            DynamicCaption = solid.Kind == SolidKind.Revolve ? "Профиль" : "Трасса";
            DynamicFields.Add(new DynamicField("Длина"));
            DynamicFields.Add(new DynamicField("Угол"));
            return;
        }

        DynamicCaption = "Радиус";
        DynamicFields.Add(new DynamicField("Радиус"));
    }

    private static SolidShape CreateSolid(DrawingTool tool, CanvasPoint point) => new()
    {
        Kind = tool switch
        {
            DrawingTool.Cylinder => SolidKind.Cylinder,
            DrawingTool.EllipticCylinder => SolidKind.EllipticCylinder,
            DrawingTool.Prism => SolidKind.Prism,
            DrawingTool.Sphere => SolidKind.Sphere,
            DrawingTool.Cone => SolidKind.Cone,
            DrawingTool.Pyramid => SolidKind.Pyramid,
            DrawingTool.SweptDisk => SolidKind.SweptDisk,
            DrawingTool.Extrude => SolidKind.Extrude,
            DrawingTool.Loft => SolidKind.Loft,
            DrawingTool.Evolve => SolidKind.Evolve,
            DrawingTool.Revolve => SolidKind.Revolve,
            _ => SolidKind.Block
        },
        X = point.X,
        Y = point.Y,
        Z = point.Z,
        X2 = point.X,
        Y2 = point.Y
    };

    private void ApplySolid(SolidShape solid, double x, double y)
    {
        if (_solidRaising)
        {
            var distance = solid.IsPath
                ? GeometryMath.Hypot(x - solid.X2, y - solid.Y2)
                : GeometryMath.Hypot(x - solid.X, y - solid.Y);
            if (solid.IsPath)
                solid.Radius = Math.Max(1, distance);
            else
                solid.Height = Math.Max(1, distance);
            return;
        }

        if (solid.IsBox)
        {
            solid.X = Math.Min(_anchorX, x);
            solid.Y = Math.Min(_anchorY, y);
            solid.Width = Math.Abs(x - _anchorX);
            solid.Depth = Math.Abs(y - _anchorY);
            solid.Height = Math.Max(20, Math.Min(solid.Width, solid.Depth) * 0.35);
            return;
        }

        if (solid.Kind == SolidKind.EllipticCylinder)
        {
            solid.Radius = Math.Abs(x - solid.X);
            solid.Radius2 = Math.Abs(y - solid.Y);
            solid.Height = Math.Max(20, Math.Max(solid.Radius, solid.Radius2));
            return;
        }

        if (solid.IsPath || solid.Kind == SolidKind.Revolve)
        {
            solid.X2 = x;
            solid.Y2 = y;
            if (solid.Kind == SolidKind.Revolve)
            {
                solid.Radius = GeometryMath.Hypot(x - solid.X, y - solid.Y);
                solid.Height = Math.Max(20, Math.Abs(y - solid.Y));
            }

            return;
        }

        solid.Radius = GeometryMath.Hypot(x - solid.X, y - solid.Y);
        if (solid.Kind != SolidKind.Sphere)
            solid.Height = Math.Max(20, solid.Radius);
    }

    private bool ApplySolidNumbers(SolidShape solid, IReadOnlyList<double> values)
    {
        if (!_solidRaising)
        {
            if (solid.IsBox && values.Count >= 2)
            {
                EndDraw(new CanvasPoint(_anchorX + values[0], _anchorY + values[1]));
                if (values.Count >= 3 && Draft is SolidShape raised)
                {
                    EndDraw(new CanvasPoint(raised.X + Math.Abs(values[2]), raised.Y));
                }

                return true;
            }

            if (solid.Kind == SolidKind.EllipticCylinder && values.Count >= 2)
            {
                EndDraw(new CanvasPoint(solid.X + Math.Abs(values[0]), solid.Y + Math.Abs(values[1])));
                return true;
            }

            if ((solid.IsPath || solid.Kind == SolidKind.Revolve) && values.Count >= 2)
            {
                var radians = values[1] * Math.PI / 180.0;
                EndDraw(new CanvasPoint(
                    solid.X + values[0] * Math.Cos(radians),
                    solid.Y + values[0] * Math.Sin(radians)));
                return true;
            }

            if (values.Count >= 1)
            {
                EndDraw(new CanvasPoint(solid.X + values[0], solid.Y));
                return true;
            }

            return false;
        }

        if (values.Count < 1 || Math.Abs(values[0]) < 1)
        {
            StatusText = "Значение слишком мало.";
            return false;
        }

        if (solid.Kind == SolidKind.Loft && values.Count >= 2)
            solid.Radius2 = Math.Abs(values[1]);

        EndDraw(solid.IsPath
            ? new CanvasPoint(solid.X2 + Math.Abs(values[0]), solid.Y2)
            : new CanvasPoint(solid.X + Math.Abs(values[0]), solid.Y));
        return true;
    }

    private void PickBooleanOperand(CanvasPoint point)
    {
        var hit = Shapes.OfType<SolidShape>().LastOrDefault(shape => shape.ContainsPoint(point.X, point.Y, 8));
        if (hit is null || ReferenceEquals(hit, _booleanFirst))
        {
            StatusText = _booleanFirst is null
                ? "Кликните первое тело."
                : "Кликните второе тело.";
            return;
        }

        if (_booleanFirst is null)
        {
            _booleanFirst = hit;
            SelectedShape = hit;
            StatusText = "Первое тело выбрано. Кликните второе.";
            SyncDynamicInput();
            return;
        }

        var result = new SolidShape
        {
            Kind = CurrentTool switch
            {
                DrawingTool.Subtract => SolidKind.Subtract,
                DrawingTool.Intersect => SolidKind.Intersect,
                _ => SolidKind.Unite
            },
            OperandA = _booleanFirst.Clone(),
            OperandB = hit.Clone()
        };
        Shapes.Remove(_booleanFirst);
        Shapes.Remove(hit);
        Shapes.Add(result);
        SelectedShape = result;
        _booleanFirst = null;
        StatusText = $"{result.DisplayName} готово. В шаблоне это одна операция над двумя телами.";
        SyncDynamicInput();
    }

    private static bool IsSolidTool(DrawingTool tool) => tool is
        DrawingTool.Block or DrawingTool.Cylinder or DrawingTool.EllipticCylinder or DrawingTool.Prism
        or DrawingTool.Sphere or DrawingTool.Cone or DrawingTool.Pyramid or DrawingTool.SweptDisk
        or DrawingTool.Extrude or DrawingTool.Loft or DrawingTool.Evolve or DrawingTool.Revolve;

    private static bool IsBooleanTool(DrawingTool tool) =>
        tool is DrawingTool.Unite or DrawingTool.Subtract or DrawingTool.Intersect;

    private static void ApplyArcStart(ArcShape arc, double x, double y)
    {
        arc.Radius = GeometryMath.Hypot(x - arc.CenterX, y - arc.CenterY);
        arc.StartAngle = GeometryMath.DegreesFromVector(x - arc.CenterX, y - arc.CenterY);
        // Пока конечный угол не задан вторым жестом, дуга видна как четверть окружности.
        arc.EndAngle = GeometryMath.Normalize(arc.StartAngle + 90);
    }

    private static void ApplyArcEnd(ArcShape arc, double x, double y)
        => arc.EndAngle = GeometryMath.DegreesFromVector(x - arc.CenterX, y - arc.CenterY);

    private void CancelGesture()
    {
        _arcAwaitingEnd = false;
        _solidRaising = false;
        _booleanFirst = null;
        if (IsDegenerate(Draft))
            RemoveDraft();
        Draft = null;
        SyncDynamicInput();
    }

    private void RemoveDraft()
    {
        if (Draft is null)
            return;

        Shapes.Remove(Draft);
        if (ReferenceEquals(SelectedShape, Draft))
            SelectedShape = null;

        Draft = null;
        _arcAwaitingEnd = false;
        _solidRaising = false;
    }

    private static bool IsDegenerate(Shape? shape) => shape switch
    {
        null => true,
        LineShape line => GeometryMath.Hypot(line.X2 - line.X1, line.Y2 - line.Y1) < 1,
        RectShape rect => rect.Width < 1 && rect.Height < 1,
        CircleShape circle => circle.Radius < 1,
        ArcShape arc => arc.Radius < 1,
        SolidShape solid when solid.IsBox => solid.Width < 1 || solid.Depth < 1,
        SolidShape solid when solid.IsPath => GeometryMath.Hypot(solid.X2 - solid.X, solid.Y2 - solid.Y) < 1,
        SolidShape solid when solid.Kind == SolidKind.EllipticCylinder => solid.Radius < 1 || solid.Radius2 < 1,
        SolidShape solid when solid.Kind == SolidKind.Revolve => solid.Radius < 1,
        SolidShape solid => solid.Radius < 1,
        _ => false
    };

    private void UpdateToolStatus()
    {
        StatusText = CurrentTool switch
        {
            DrawingTool.Select => "Выбор: нажмите фигуру.",
            DrawingTool.Line => "Линия: два клика или Tab — X, Y, затем длина и угол. Enter принимает значение.",
            DrawingTool.Rectangle => "Прямоугольник: два клика или Tab — X, Y, затем ширина и высота.",
            DrawingTool.Circle => "Окружность: два клика или Tab — X, Y, затем радиус.",
            DrawingTool.Arc => "Дуга: клики или Tab — центр, затем радиус и углы. Клик прерывает ввод.",
            DrawingTool.Block => "Параллелепипед: основание двумя кликами, затем высота. В шаблоне это CreateBlock.",
            DrawingTool.Cylinder => "Цилиндр: центр, радиус, затем высота. CreateRightCircularCylinder.",
            DrawingTool.EllipticCylinder => "Эллиптический цилиндр: центр, два радиуса, затем высота.",
            DrawingTool.Prism => "Призма: прямоугольное основание и высота. CreateRightPrism.",
            DrawingTool.Sphere => "Сфера: центр и радиус. CreateSphere.",
            DrawingTool.Cone => "Конус: центр, радиус основания, затем высота.",
            DrawingTool.Pyramid => "Пирамида: прямоугольное основание и высота.",
            DrawingTool.SweptDisk => "Труба: трасса двумя кликами, затем радиус. CreateSweptDiskSolid.",
            DrawingTool.Extrude => "Выдавливание: контур-прямоугольник и высота. Extrude.",
            DrawingTool.Loft => "По сечениям: нижний радиус, высота и верхний радиус. Loft.",
            DrawingTool.Evolve => "Заметание: трасса и радиус профиля. Evolve.",
            DrawingTool.Revolve => "Вращение: ось, радиус профиля и высота. Revolve.",
            DrawingTool.Unite => "Объединение: кликните два тела. Unite.",
            DrawingTool.Subtract => "Вычитание: сначала тело, из которого вычитаем, затем вычитаемое. Subtract.",
            DrawingTool.Intersect => "Пересечение: кликните два тела. Intersect.",
            _ => StatusText
        };
    }

    private sealed class DesignTimeFolderPicker : IFolderPicker
    {
        public Task<string?> PickFolderAsync() => Task.FromResult<string?>(null);
    }
}
