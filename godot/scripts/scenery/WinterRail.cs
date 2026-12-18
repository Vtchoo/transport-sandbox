using Godot;
using System;
using System.Collections.Generic;

namespace TransportSandbox;

/// <summary>A four-metre snow mask along an edge. Moving trains clear only their occupied track.</summary>
public partial class WinterRail : MeshInstance3D
{
    private readonly float[] _cover;
    private readonly byte[] _pixels;
    private readonly Image _image;
    private readonly ImageTexture _texture;
    private bool _dirty;
    private bool _full = true;
    internal int UploadCount { get; private set; }
    public WinterRail(TrackCurve curve, float gauge)
    {
        Name = "RailSnow";
        int steps = Math.Max(1, (int)Math.Ceiling(curve.Length / 4));
        _cover = new float[steps + 1]; Array.Fill(_cover, 1);
        _pixels = new byte[_cover.Length]; Array.Fill(_pixels, (byte)255);
        _image = Image.CreateEmpty(_cover.Length, 1, false, Image.Format.R8); _image.Fill(Colors.White);
        _texture = ImageTexture.CreateFromImage(_image);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rail_snow.gdshader") };
        material.SetShaderParameter("coverage", _texture);
        var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var uv = new List<Vector2>(); var indices = new List<int>();
        var origin = curve.PointAt(0).Float();
        for (int i = 0; i <= steps; i++)
        {
            double u = (double)i / steps;
            var point = curve.PointAt(u).Float() - origin + Vector3.Up * (TrackRenderer.RailHeadHeight + .045f);
            var frame = curve.FrameAt(u);
            foreach (int side in new[] { -1, 1 })
            {
                vertices.Add(point + frame.Right.Float() * side * (gauge / 2 + .35f));
                normals.Add(frame.Up.Float()); uv.Add(new((float)u, (side + 1) / 2f));
            }
            if (i < steps) { int a = i * 2; indices.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
        }
        using var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        Mesh = mesh; MaterialOverride = material; CastShadow = ShadowCastingSetting.Off;
    }
    public float[] Capture() => (float[])_cover.Clone();
    public void Restore(float[] values)
    {
        if (values.Length != _cover.Length) return;
        for (int i = 0; i < values.Length; i++) _cover[i] = float.IsFinite(values[i]) ? Math.Clamp(values[i], 0, 1) : 1;
        _full = Array.TrueForAll(_cover, value => value == 1);
        _dirty = true; Upload();
    }
    public bool Clear(double u)
    {
        int center = Math.Clamp((int)Math.Round(u * (_cover.Length - 1)), 0, _cover.Length - 1);
        if (_cover[center] == 0) return false;
        bool changed = _cover[center] > .08f;
        _cover[center] = 0;
        _full = false;
        _dirty = true; return changed;
    }
    public void Accumulate(float amount)
    {
        if (amount <= 0 || _full) return;
        _full = true;
        for (int i = 0; i < _cover.Length; i++)
        {
            _cover[i] = Math.Min(1, _cover[i] + amount);
            _full &= _cover[i] == 1;
        }
        _dirty = true;
    }
    public void Upload()
    {
        if (!_dirty) return; _dirty = false;
        bool changed = false;
        for (int i = 0; i < _cover.Length; i++)
        {
            // Match Image's float-to-R8 truncation; retain full precision in the save mask.
            byte value = (byte)(_cover[i] * 255.0);
            if (_pixels[i] == value) continue;
            _pixels[i] = value; changed = true;
        }
        if (!changed) return;
        _image.SetData(_pixels.Length, 1, false, Image.Format.R8, _pixels);
        _texture.Update(_image);
        UploadCount++;
    }
    public override void _ExitTree() { _texture.Dispose(); _image.Dispose(); }
}
