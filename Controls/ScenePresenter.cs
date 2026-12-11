using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Eremex.AvaloniaUI.Controls3D;
using RengaStdlEditor.Models;
using RengaStdlEditor.Services;
using RengaStdlEditor.ViewModels;

namespace RengaStdlEditor.Controls;

/// <summary>
/// Связывает фигуры с Graphics3DControl: сетки, рабочая плоскость и клики.
/// Камеру, оси и сетку рисует сам контрол.
/// </summary>
public sealed class ScenePresenter
{
    private const string PlaneHint = "work-plane";
    private readonly Graphics3DControl _view;
    private readonly Border _prompt;
    private readonly SnapService _snap = new();
    private readonly List<Shape> _hooked = new();
    private readonly EventHandler<KeyEventArgs> _keyDown;
    private readonly EventHandler<TextInputEventArgs> _textInput;
    private MainWindowViewModel? _vm;
    private INotifyCollectionChanged? _shapes;
    private InputElement? _root;
    private bool _cameraPlaced;
    private Point? _press;

    public ScenePresenter(Graphics3DControl view, Border prompt)
    {
        _view = view;
        _prompt = prompt;
        _keyDown = OnKeyDown;
        _textInput = OnTextInput;
        _view.ShowAxes = true;
        _view.ShowGrid = true;
        _view.CoordinateSystem = CoordinateSystem.RightHanded;
        _view.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        _view.AddHandler(InputElement.PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
        _view.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        _view.AttachedToVisualTree += OnAttached;
        _view.DetachedFromVisualTree += OnDetached;
        EnsureMaterials();
        EnsurePlane();
    }

    public void Attach(MainWindowViewModel vm)
    {
        if (ReferenceEquals(_vm, vm))
            return;

        DetachShapes();
        _vm = vm;
        _vm.PropertyChanged += OnViewModelChanged;
        AttachShapes(vm.Shapes);
        Rebuild();
    }

    private void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (TopLevel.GetTopLevel(_view) is not InputElement root)
            return;

        _root = root;
        root.AddHandler(InputElement.KeyDownEvent, _keyDown, RoutingStrategies.Tunnel);
        root.AddHandler(InputElement.TextInputEvent, _textInput, RoutingStrategies.Tunnel);
        PlaceCamera();
    }

    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (_root is null)
            return;

        _root.RemoveHandler(InputElement.KeyDownEvent, _keyDown);
        _root.RemoveHandler(InputElement.TextInputEvent, _textInput);
        _root = null;
    }

    private void PlaceCamera()
    {
        if (_cameraPlaced || _view.Camera is not Camera camera)
            return;

        _cameraPlaced = true;
        camera.UpDirection = new Vector3(0, 1, 0);
        camera.Target = Vector3.Zero;
        camera.Position = new Vector3(700, 560, 700);
    }

    private void EnsureMaterials()
    {
        _view.Materials.Add(new SimplePbrMaterial(Color.Parse("#D0D5DD"), PlaneHint) { Alpha = 0.01f, Roughness = 1 });
        _view.Materials.Add(new SimplePbrMaterial(Color.Parse("#1F2933"), "stroke"));
        _view.Materials.Add(new SimplePbrMaterial(Color.Parse("#1D4E89"), "selected"));
        _view.Materials.Add(new SimplePbrMaterial(Color.Parse("#16A34A"), "snap"));
    }

    private void EnsurePlane()
    {
        var plane = new GeometryModel3D { Hint = PlaneHint };
        var mesh = ShapeMeshBuilder.WorkPlane(5000);
        mesh.MaterialKey = PlaneHint;
        mesh.Hint = PlaneHint;
        plane.Meshes.Add(mesh);
        _view.Models.Add(plane);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.Shapes))
        {
            DetachShapes();
            if (_vm is not null)
                AttachShapes(_vm.Shapes);
            Rebuild();
        }
        else if (e.PropertyName is nameof(MainWindowViewModel.SelectedShape) or nameof(MainWindowViewModel.ActiveDraft))
        {
            Rebuild();
        }
    }

    private void AttachShapes(IEnumerable<Shape> shapes)
    {
        if (shapes is INotifyCollectionChanged changed)
        {
            _shapes = changed;
            changed.CollectionChanged += OnCollectionChanged;
        }

        foreach (var shape in shapes)
            Hook(shape);
    }

    private void DetachShapes()
    {
        if (_shapes is not null)
            _shapes.CollectionChanged -= OnCollectionChanged;
        _shapes = null;
        foreach (var shape in _hooked.ToList())
            Unhook(shape);
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (Shape shape in e.OldItems)
                Unhook(shape);
        }

        if (e.NewItems is not null)
        {
            foreach (Shape shape in e.NewItems)
                Hook(shape);
        }

        Rebuild();
    }

    private void Hook(Shape shape)
    {
        shape.PropertyChanged += OnShapeChanged;
        _hooked.Add(shape);
    }

    private void Unhook(Shape shape)
    {
        shape.PropertyChanged -= OnShapeChanged;
        _hooked.Remove(shape);
    }

    private void OnShapeChanged(object? sender, PropertyChangedEventArgs e) => Rebuild();

    private void Rebuild()
    {
        var plane = _view.Models.FirstOrDefault(model => model.Hint == PlaneHint);
        _view.Models.Clear();
        if (plane is not null)
            _view.Models.Add(plane);

        if (_vm is null)
            return;

        foreach (var shape in _vm.Shapes)
        {
            var model = new GeometryModel3D { Hint = shape.Id.ToString() };
            var mesh = ShapeMeshBuilder.Create(shape);
            mesh.MaterialKey = ReferenceEquals(shape, _vm.SelectedShape) ? "selected" : "stroke";
            model.Meshes.Add(mesh);
            _view.Models.Add(model);
        }
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_vm is null)
            return;

        var point = e.GetCurrentPoint(_view);
        if (!point.Properties.IsLeftButtonPressed)
            return;

        if (_vm.CurrentTool == DrawingTool.Select)
        {
            _press = point.Position;
            return;
        }

        if (e.Source is Visual source && IsInsideDynamicInput(source))
            return;

        if (!TryPick(point.Position, out var picked))
            return;

        e.Handled = true;
        if (_vm.ActiveDraft is not null)
            _vm.EndDrawCommand.Execute(picked);
        else
            _vm.BeginDrawCommand.Execute(picked);
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_vm is null || _vm.CurrentTool != DrawingTool.Select || _press is not Point press)
        {
            _press = null;
            return;
        }

        var position = e.GetPosition(_view);
        _press = null;
        if (Math.Abs(position.X - press.X) > 5 || Math.Abs(position.Y - press.Y) > 5)
            return;

        _vm.SelectShapeCommand.Execute(ShapeAt(position));
    }

    private Shape? ShapeAt(Point screen)
    {
        if (_vm is null)
            return null;

        foreach (var hit in _view.CalcHitInfo(screen))
        {
            if (hit.Model?.Hint is not string hint || !Guid.TryParse(hint, out var id))
                continue;

            return _vm.Shapes.FirstOrDefault(shape => shape.Id == id);
        }

        return null;
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_vm is null)
            return;

        var screen = e.GetPosition(_view);
        MovePrompt(screen);
        if (!TryPick(screen, out var picked))
            return;

        picked = Track(picked);
        UpdatePlaceholders(picked);
        if (_vm.CurrentTool != DrawingTool.Select && _vm.ActiveDraft is not null)
            _vm.UpdateDrawCommand.Execute(picked);
        ShowMarker(picked);
    }

    private CanvasPoint Track(CanvasPoint picked)
    {
        if (_vm is null)
            return picked;

        var tolerance = WorldTolerance();
        var snap = _snap.FindNearest(_vm.Shapes, picked.X, picked.Y, picked.Z, tolerance, _vm.ActiveDraft);
        if (snap.Found)
            return new CanvasPoint(snap.Point.X, snap.Point.Y, snap.Point.Z);

        if (_vm.ActiveDraft is LineShape line)
        {
            var locked = _snap.Lock(line.X1, line.Y1, line.Z1, picked.X, picked.Y, picked.Z);
            if (locked.Active)
                return new CanvasPoint(locked.X, locked.Y, locked.Z);
        }

        return picked;
    }

    private double WorldTolerance()
    {
        if (_view.Camera is not Camera camera)
            return EditorSettings.SnapRadius;

        var distance = Vector3.Distance(camera.Position, camera.Target);
        var height = Math.Max(1, _view.Bounds.Height);
        return Math.Max(1, distance * EditorSettings.SnapRadius / height);
    }

    private bool TryPick(Point screen, out CanvasPoint point)
    {
        point = default;
        foreach (var hit in _view.CalcHitInfo(screen))
        {
            if (hit.Model?.Hint != PlaneHint && hit.Geometry?.Hint != PlaneHint)
                continue;

            var shape = SceneSpace.ToShape(hit.HitPoint);
            point = new CanvasPoint(shape.X, shape.Y, shape.Z);
            return true;
        }

        return false;
    }

    private void ShowMarker(CanvasPoint point)
    {
        var existing = _view.Models.FirstOrDefault(model => model.Hint == "snap");
        if (existing is not null)
            _view.Models.Remove(existing);

        if (_vm is null || _vm.CurrentTool == DrawingTool.Select)
            return;

        var model = new GeometryModel3D { Hint = "snap" };
        var mesh = ShapeMeshBuilder.Marker(new SnapPoint(point.X, point.Y, SnapType.Endpoint, point.Z));
        mesh.MaterialKey = "snap";
        model.Meshes.Add(mesh);
        _view.Models.Add(model);
    }

    private void MovePrompt(Point cursor)
    {
        const double boxWidth = 320;
        const double boxHeight = 78;
        var x = cursor.X + 18;
        var y = cursor.Y + 22;
        if (x + boxWidth > _view.Bounds.Width)
            x = cursor.X - boxWidth - 12;
        if (y + boxHeight > _view.Bounds.Height)
            y = cursor.Y - boxHeight - 12;
        _prompt.Margin = new Thickness(Math.Max(0, x), Math.Max(0, y), 0, 0);
    }

    private void UpdatePlaceholders(CanvasPoint point)
    {
        if (_vm is null || _vm.CurrentTool == DrawingTool.Select)
            return;

        var boxes = InputBoxes();
        if (boxes.Count == 0)
            return;

        if (_vm.ActiveDraft is null)
        {
            SetPlaceholder(boxes, 0, point.X);
            SetPlaceholder(boxes, 1, point.Y);
            SetPlaceholder(boxes, 2, point.Z);
            return;
        }

        if (_vm.ActiveDraft is LineShape line && boxes.Count >= 2)
        {
            var dx = point.X - line.X1;
            var dy = point.Y - line.Y1;
            var dz = point.Z - line.Z1;
            SetPlaceholder(boxes, 0, Math.Sqrt(dx * dx + dy * dy + dz * dz));
            SetPlaceholder(boxes, 1, Math.Atan2(dy, dx) * 180.0 / Math.PI, "0.#");
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_vm is null)
            return;

        if (e.Key == Key.Delete && _vm.DeleteSelectedCommand.CanExecute(null))
        {
            _vm.DeleteSelectedCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (_vm.CurrentTool == DrawingTool.Select || e.Handled)
            return;

        var focused = FocusedVisual();
        if (IsInsideProperties(focused))
            return;

        if (e.Key == Key.Escape && IsInsideDynamicInput(focused))
        {
            foreach (var box in InputBoxes())
                box.Text = "";
            _view.Focus();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter && IsInsideDynamicInput(focused))
        {
            CommitDynamic();
            e.Handled = true;
            return;
        }

        if (e.Key != Key.Tab)
            return;

        var boxes = InputBoxes();
        if (boxes.Count == 0)
            return;

        var backward = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var index = boxes.FindIndex(box => box.IsFocused);
        var next = index < 0
            ? (backward ? boxes.Count - 1 : 0)
            : (index + (backward ? -1 : 1) + boxes.Count) % boxes.Count;
        FocusBox(boxes[next]);
        e.Handled = true;
    }

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        if (_vm is null || _vm.CurrentTool == DrawingTool.Select || e.Handled || string.IsNullOrEmpty(e.Text))
            return;

        var focused = FocusedVisual();
        if (focused is TextBox || IsInsideProperties(focused))
            return;

        var ch = e.Text[0];
        if (!char.IsDigit(ch) && ch is not ('.' or ',' or '-' or '+'))
            return;

        var boxes = InputBoxes();
        if (boxes.Count == 0)
            return;

        boxes[0].Text = e.Text;
        FocusBox(boxes[0], selectAll: false);
        e.Handled = true;
    }

    private void CommitDynamic()
    {
        var boxes = InputBoxes();
        if (boxes.Count == 0 || _vm is null)
            return;

        var focusedIndex = boxes.FindIndex(box => box.IsFocused);
        if (focusedIndex < 0)
            focusedIndex = 0;

        if (!DynamicNumber.TryParse(boxes[focusedIndex].Text, out _))
        {
            _vm.StatusText = "Не удалось прочитать число.";
            FocusBox(boxes[focusedIndex]);
            return;
        }

        if (focusedIndex < boxes.Count - 1)
        {
            FocusBox(boxes[focusedIndex + 1]);
            return;
        }

        var values = new double[boxes.Count];
        for (var i = 0; i < boxes.Count; i++)
        {
            if (!DynamicNumber.TryParse(boxes[i].Text, out values[i]))
            {
                _vm.StatusText = "Не удалось прочитать число.";
                FocusBox(boxes[i]);
                return;
            }
        }

        if (!_vm.TryApplyDynamic(values))
        {
            FocusBox(boxes[focusedIndex]);
            return;
        }

        Dispatcher.UIThread.Post(FocusFirstDynamicBox, DispatcherPriority.Loaded);
    }

    private void FocusFirstDynamicBox()
    {
        var first = InputBoxes().FirstOrDefault();
        if (first is not null)
            FocusBox(first);
    }

    private List<TextBox> InputBoxes()
    {
        var root = TopLevel.GetTopLevel(_view);
        if (root is null)
            return [];

        return root.GetVisualDescendants().OfType<TextBox>().Where(IsInsideDynamicInput).ToList();
    }

    private static void FocusBox(TextBox box, bool selectAll = true)
    {
        box.Focus();
        if (selectAll)
            box.SelectAll();
        else
            box.CaretIndex = box.Text?.Length ?? 0;
    }

    private static void SetPlaceholder(IReadOnlyList<TextBox> boxes, int index, double value, string format = "0.##")
    {
        if ((uint)index >= (uint)boxes.Count)
            return;

        boxes[index].PlaceholderText = value.ToString(format, CultureInfo.CurrentCulture);
    }

    private Visual? FocusedVisual()
        => TopLevel.GetTopLevel(_view)?.FocusManager?.GetFocusedElement() as Visual;

    private static bool IsInsideDynamicInput(Visual? visual)
    {
        while (visual is not null)
        {
            if (visual is Border border && border.Classes.Contains("dynamic-input"))
                return true;
            visual = visual.GetVisualParent();
        }

        return false;
    }

    private static bool IsInsideProperties(Visual? visual)
    {
        while (visual is not null)
        {
            if (visual is Border border && border.Classes.Contains("side-panel"))
                return true;
            visual = visual.GetVisualParent();
        }

        return false;
    }
}
