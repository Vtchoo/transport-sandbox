using Godot;
using System.Collections.Generic;
using System.Globalization;

namespace TransportSandbox;

/// <summary>Screen-sized altitude tags. Cached absolute anchors survive world-origin shifts.</summary>
public partial class TrackAltitudeTags : Control
{
    public TrackRenderer Tracks = null!;
    public TrackVector? PendingPoint;
    private bool _enabled;
    private readonly List<TrackVector> _anchors = new();
    private readonly List<Rect2> _placed = new();
    private readonly HashSet<TrackVector> _drawn = new();
    private bool _dirty = true;
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Hide();
        Tracks.Network.Changed += Changed;
    }
    public override void _ExitTree() => Tracks.Network.Changed -= Changed;
    private void Changed() => _dirty = true;
    public void SetAltitudesVisible(bool value) { _enabled = value; RefreshVisibility(); }
    private void RefreshVisibility() => Visible = _enabled;
    public override void _Process(double delta) { RefreshVisibility(); if (Visible) QueueRedraw(); }
    public override void _Draw()
    {
        if (!IsInstanceValid(Tracks.Camera) || !Tracks.IsVisibleInTree() || !Tracks.Camera.Current) return;
        if (_dirty && _enabled)
        {
            _dirty = false; _anchors.Clear();
            foreach (var node in Tracks.Network.Nodes.Values) _anchors.Add(node.WorldPosition);
            foreach (var edge in Tracks.Network.Edges.Values)
                _anchors.Add(new TrackCurve(Tracks.Network.WorldControls(edge)).PointAt(.5));
        }
        var camera = Tracks.Camera;
        var font = ThemeDB.FallbackFont;
        var viewport = GetViewportRect();
        _placed.Clear();
        _drawn.Clear();
        if (PendingPoint is { } pending) DrawAnchor(pending);
        if (Tracks.Preview.Visible)
            foreach (var child in Tracks.Preview.GetChildren())
                if (child is TrackVisual visual)
                {
                    var curve = visual.Geometry.Curve;
                    void PreviewAnchor(TrackVector point) => DrawAnchor(Tracks.Network.Space.ToWorld(visual.ToGlobal((point - curve.Controls[0]).Float())));
                    PreviewAnchor(curve.Controls[0]);
                    PreviewAnchor(curve.PointAt(.5));
                    PreviewAnchor(curve.Controls[3]);
                }
        if (_enabled) foreach (var anchor in _anchors) DrawAnchor(anchor);
        void DrawAnchor(TrackVector anchor)
        {
            if (!_drawn.Add(anchor)) return;
            var local = Tracks.Network.Space.ToLocal(anchor);
            if (camera.IsPositionBehind(local) || camera.GlobalPosition.DistanceSquaredTo(local) > 800 * 800) return;
            var point = camera.UnprojectPosition(local) - new Vector2(0, 20);
            if (!viewport.HasPoint(point)) return;
            string text = (anchor.Y - (Tracks.Generator?.SeaLevel ?? 0)).ToString("0.0", CultureInfo.InvariantCulture) + " m";
            var size = font.GetStringSize(text, fontSize: 13);
            var origin = point - new Vector2(size.X / 2, 0);
            var box = new Rect2(origin - new Vector2(4, size.Y - 2), size + new Vector2(8, 4));
            // Separate nearby parallel-track labels instead of drawing text over text.
            for (int attempt = 0; attempt < 8; attempt++)
            {
                bool overlaps = false;
                foreach (var previous in _placed) if (previous.Grow(2).Intersects(box)) { overlaps = true; break; }
                if (!overlaps) break;
                if (attempt == 7) return;
                var offset = new Vector2(0, size.Y + 6); origin -= offset; box.Position -= offset;
            }
            _placed.Add(box);
            DrawLine(point + new Vector2(0, 16), new Vector2(box.GetCenter().X, box.End.Y), new Color("e8eddf77"));
            DrawRect(box, new Color("203b32e8"));
            DrawString(font, origin, text, fontSize: 13, modulate: new Color("f1edcf"));
        }
    }
}
