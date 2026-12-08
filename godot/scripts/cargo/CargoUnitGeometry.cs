using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace TransportSandbox;

/// <summary>Physical dimensions select the number of visual load units, independently of cargo's storage units.</summary>
public sealed record CargoUnitLayout(float Length, string Model, string[] Colors)
{
    public static CargoUnitLayout Read(JsonElement data) => new(data.GetProperty("length").GetSingle(),
        data.GetProperty("model").GetString()!, data.TryGetProperty("colors", out var colors)
            ? colors.EnumerateArray().Select(c => c.GetString()!).ToArray() : Array.Empty<string>());
    public int Capacity(HopperProfile profile)
    {
        if (!float.IsFinite(Length) || Length <= 0 || !float.IsFinite(profile.UsableLength)
            || profile.UsableLength <= 0 || profile.UsableLength > profile.Length || Length > profile.TopWidth)
            throw new InvalidOperationException("Cargo units must fit the vehicle's usable length and width.");
        int count = (int)Math.Floor(profile.UsableLength / Length);
        if (count < 1 || count > 256 || Model is not ("gift" or "wooden-crate") || Colors.Length > 8)
            throw new InvalidOperationException("Invalid cargo unit layout.");
        return count;
    }
}

/// <summary>One shared mesh per cargo/deck. Vertex metadata selects rigid units and their fixed material parts.</summary>
public static class CargoUnitGeometry
{
    // Geometric error in metres; Godot picks the LOD from projected size in each viewport.
    public const float LodErrorMetres = .2f;
    public static ArrayMesh Build(HopperProfile profile, CargoUnitLayout layout, ShaderMaterial material)
    {
        int count = layout.Capacity(profile);
        bool gift = layout.Model == "gift";
        material.SetShaderParameter("package_count", count);
        material.SetShaderParameter("gift_wrap", gift);
        var palette = Enumerable.Range(0, 8).Select(i => new Color(layout.Colors.Length == 0 ? "ad946e" : layout.Colors[i % layout.Colors.Length])).ToArray();
        material.SetShaderParameter("gift_colors", palette);
        var vertices = new List<Vector3>(); var normals = new List<Vector3>();
        var uvs = new List<Vector2>(); var metadata = new List<Vector2>(); var indices = new List<int>();
        var coarseIndices = new List<int>();
        float size = layout.Length, gap = (profile.UsableLength - count * size) / (count + 1);
        for (int slot = 0; slot < count; slot++)
        {
            var origin = new Vector3(0, profile.BottomY, -profile.UsableLength / 2 + gap + size / 2 + slot * (size + gap));
            // UV2 stores non-color data: slot threshold, then part + palette index / 8.
            Vector2 Metadata(int part) => new((slot + .5f) / count, part + (slot % Math.Max(1, layout.Colors.Length)) / 8f);
            void Box(Vector3 scale, Vector3 center, int part = 0, float angle = 0, bool rotateX = false, bool coarse = false)
            {
                using var box = new BoxMesh { Size = scale * size };
                using var arrays = box.GetMeshArrays();
                var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var directions = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var tex = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                var rotation = new Basis(rotateX ? Vector3.Right : Vector3.Back, angle);
                int offset = vertices.Count;
                for (int i = 0; i < points.Length; i++)
                { vertices.Add(origin + (center * size + rotation * points[i]) * (gift ? 1f : .93f)); normals.Add(rotation * directions[i]); uvs.Add(tex[i]); metadata.Add(Metadata(part)); }
                (coarse ? coarseIndices : indices).AddRange(arrays[(int)Mesh.ArrayType.Index].AsInt32Array().Select(i => i + offset));
            }
            // A closed box keeps each unit's load threshold and color, without small-detail triangles.
            Box(gift ? new(.98f, .8625f, .98f) : new(1.06f, .998f, 1.06f),
                gift ? new(0, .43125f, 0) : new(0, .49f, 0), 4, coarse: true);
            if (gift)
            {
                Box(new(.94f, .8f, .94f), new(0, .4f, 0));
                Box(new(.98f, .075f, .98f), new(0, .825f, 0)); // Overhanging lid, visible seam.
                Box(new(.14f, .868f, .945f), new(0, .434f, 0), 1);
                Box(new(.945f, .868f, .14f), new(0, .434f, 0), 1);
                Box(new(.14f, .009f, .982f), new(0, .867f, 0), 1);
                Box(new(.982f, .009f, .14f), new(0, .867f, 0), 1);
                // Two curved ribbon loops leave actual open space underneath the bow.
                foreach (int side in new[] { -1, 1 })
                {
                    int offset = vertices.Count;
                    const int steps = 20;
                    for (int i = 0; i <= steps; i++)
                    {
                        float t = i * Mathf.Tau / steps;
                        var center = new Vector3(side * (.15f - .145f * Mathf.Cos(t)), .894f + .065f * Mathf.Sin(t), 0);
                        var normal = new Vector3(-side * .065f * Mathf.Sin(t), .145f * Mathf.Cos(t), 0).Normalized();
                        foreach (int edge in new[] { -1, 1 })
                        { vertices.Add(origin + (center + new Vector3(0, 0, edge * .045f)) * size); normals.Add(normal); uvs.Add(new((float)i / steps, (edge + 1) / 2f)); metadata.Add(Metadata(1)); }
                        if (i < steps) indices.AddRange(new[] { offset+i*2, offset+i*2+1, offset+i*2+2, offset+i*2+1, offset+i*2+3, offset+i*2+2 });
                    }
                }
                Box(new(.115f, .075f, .12f), new(0, .90f, 0), 1);
            }
            else
            {
                Box(new(.94f, .98f, .94f), new(0, .49f, 0), 2);
                // Individual boards on every face, with dark joints between them.
                for (int plank = 0; plank < 5; plank++)
                {
                    float x = -.4f + plank * .2f;
                    foreach (int side in new[] { -1, 1 })
                    {
                        Box(new(.192f, .96f, .035f), new(x, .49f, side * .485f));
                        Box(new(.035f, .96f, .192f), new(side * .485f, .49f, x));
                    }
                    Box(new(.192f, .035f, .98f), new(x, .985f, 0));
                }
                foreach (int side in new[] { -1, 1 })
                {
                    foreach (float y in new[] { .12f, .86f })
                    {
                        Box(new(.98f, .08f, .04f), new(0, y, side * .51f));
                        Box(new(.04f, .08f, .98f), new(side * .51f, y, 0));
                        foreach (float x in new[] { -.41f, .41f })
                        {
                            Box(new(.018f, .018f, .007f), new(x, y, side * .535f), 3);
                            Box(new(.007f, .018f, .018f), new(side * .535f, y, x), 3);
                        }
                    }
                    Box(new(.08f, 1.02f, .04f), new(0, .49f, side * .515f), 0, -.65f);
                    Box(new(.04f, 1.02f, .08f), new(side * .515f, .49f, 0), 0, -.65f, true);
                }
            }
        }
        using var meshArrays = new Godot.Collections.Array(); meshArrays.Resize((int)Mesh.ArrayType.Max);
        meshArrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray(); meshArrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        meshArrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray(); meshArrays[(int)Mesh.ArrayType.TexUV2] = metadata.ToArray();
        meshArrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        using var lods = new Godot.Collections.Dictionary { [LodErrorMetres] = coarseIndices.ToArray() };
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, meshArrays, lods: lods); mesh.SurfaceSetMaterial(0, material);
        mesh.CustomAabb = mesh.GetAabb();
        return mesh;
    }
}
