using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

public readonly record struct TreeData(float X, float Y, float Z, float Height, float Radius, float Yaw, int Species);

/// <summary>Shared cutout foliage cards, instanced separately by species and terrain chunk.</summary>
public static class TreeScenery
{
    public const int SpeciesCount = 3;
    private static ArrayMesh? _trunk;
    private static readonly ArrayMesh?[] Near = new ArrayMesh?[SpeciesCount], Far = new ArrayMesh?[SpeciesCount], Middle = new ArrayMesh?[SpeciesCount], Shadows = new ArrayMesh?[SpeciesCount];
    public static ArrayMesh Trunk => _trunk ??= Materialize(TreeGeometry.Trunk(), false);
    public static ArrayMesh Crown(int species, bool distant) => Crown(species, distant ? 2 : 0);
    public static ArrayMesh Crown(int species, int lod) => lod switch
    {
        0 => Near[species] ??= Foliage(TreeGeometry.Crown(species, 0), species, 0),
        1 => Middle[species] ??= Foliage(TreeGeometry.Crown(species, 1), species, 1),
        2 => Far[species] ??= Foliage(TreeGeometry.Crown(species, 2), species, 2),
        _ => throw new ArgumentOutOfRangeException(nameof(lod))
    };
    private static ArrayMesh ShadowCrown(int species) => Shadows[species] ??= Materialize(TreeGeometry.ShadowCrown(species), true);
    private static ArrayMesh Foliage(ArrayMesh mesh, int species, int lod)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/tree_foliage.gdshader") };
        string file = species switch { 0 => "broadleaf.png", 1 => "pine.png", 2 => "cypress-crowns.png", _ => throw new ArgumentOutOfRangeException(nameof(species)) };
        material.SetShaderParameter("foliage", GD.Load<Texture2D>("res://assets/scenery/" + file));
        material.SetShaderParameter("canopy_foliage", GD.Load<Texture2D>("res://assets/scenery/" + (species == 2 ? "cypress-crowns.png" : "broadleaf.png")));
        if (lod == 0)
        {
            string normal = species switch { 0 => "broadleaf-normal.png", 1 => "pine-normal.png", _ => "cypress-normal.png" };
            material.SetShaderParameter("foliage_normal", GD.Load<Texture2D>("res://assets/scenery/" + normal));
            material.SetShaderParameter("canopy_normal", GD.Load<Texture2D>("res://assets/scenery/" + (species == 2 ? "cypress-normal.png" : "broadleaf-normal.png")));
            material.SetShaderParameter("normal_strength", .45f);
        }
        var tint = LeafColor(species, 0);
        material.SetShaderParameter("base_tint", new Vector3(tint.R, tint.G, tint.B));
        mesh.SurfaceSetMaterial(0, material);
        // Alpha-tested depth/shadow passes need the original UVs; do not install a position-only ShadowMesh.
        return mesh;
    }
    private static ArrayMesh Materialize(ArrayMesh mesh, bool crown)
    {
        // Flat shading duplicates triangle vertices. Depth-only passes can share exact positions
        // without carrying normals/colors, preserving the shadow silhouette pixel for pixel.
        using var source = mesh.SurfaceGetArrays(0);
        var vertices = source[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var indices = source[(int)Mesh.ArrayType.Index].AsInt32Array();
        var unique = new List<Vector3>(); var lookup = new Dictionary<Vector3, int>();
        var remap = new int[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            if (!lookup.TryGetValue(vertices[i], out int index))
            { index = unique.Count; lookup.Add(vertices[i], index); unique.Add(vertices[i]); }
            remap[i] = index;
        }
        using var depthArrays = new Godot.Collections.Array(); depthArrays.Resize((int)Mesh.ArrayType.Max);
        depthArrays[(int)Mesh.ArrayType.Vertex] = unique.ToArray();
        depthArrays[(int)Mesh.ArrayType.Index] = indices.Select(i => remap[i]).ToArray();
        var shadowMesh = new ArrayMesh(); shadowMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, depthArrays);
        mesh.ShadowMesh = shadowMesh;
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D
        {
            AlbedoColor = crown ? Colors.White : new Color("655343"),
            Roughness = 1,
            VertexColorUseAsAlbedo = crown,
            VertexColorIsSrgb = false
        });
        return mesh;
    }
    public static TreeData[] MenuTrees()
    {
        var data = new List<TreeData>();
        for (int row = 0; row < 8; row++)
            for (int i = 0; i < 32; i++)
            {
                double jitter = Math.Sin(i * 17.13 + row * 8.7);
                // Match the original Float32Array rounding before transforms are constructed.
                data.Add(new((float)(18 + row * 10 + jitter * 3), -.65f,
                    (float)((i - 16) * 10 + Math.Cos(row * 12 + i) * 4),
                    (float)(9 + (jitter + 1) * 3), (float)(3 + jitter + 1), (float)(i + row * .7), row % 2));
            }
        return data.ToArray();
    }
    public static TreeChunk CreateWoodland() => Create(MenuTrees(), "Woodland");
    public static PreparedTrees Prepare(TreeData[] entries)
    {
        var batches = new List<PreparedTreeSpecies>();
        for (int species = 0; species < SpeciesCount; species++)
        {
            var trees = entries.Where(tree => tree.Species == species).ToArray();
            if (trees.Length == 0)
                continue;
            var trunks = new Transform3D[trees.Length];
            var crowns = new Transform3D[trees.Length];
            var colors = new Color[trees.Length];
            var trunkBuffer = new float[trees.Length * 12];
            var crownBuffer = new float[trees.Length * 16];
            for (int i = 0; i < trees.Length; i++)
            {
                var tree = trees[i];
                var origin = new Vector3(tree.X, (float)(tree.Y - .8), tree.Z);
                var basis = new Basis(Vector3.Up, tree.Yaw);
                trunks[i] = new(basis.ScaledLocal(Vector3.One * tree.Height), origin);
                crowns[i] = new(basis.ScaledLocal(new(tree.Radius, tree.Height, tree.Radius)), origin);
                colors[i] = LeafColor(tree.Species, tree.Yaw);
                Pack(trunkBuffer, i * 12, trunks[i]);
                Pack(crownBuffer, i * 16, crowns[i]);
                crownBuffer[i * 16 + 12] = colors[i].R;
                crownBuffer[i * 16 + 13] = colors[i].G;
                crownBuffer[i * 16 + 14] = colors[i].B;
                crownBuffer[i * 16 + 15] = colors[i].A;
            }
            batches.Add(new(species, trunks, crowns, colors, trunkBuffer, crownBuffer));
        }
        return new(entries, batches.ToArray());
    }
    private static void Pack(float[] buffer, int offset, Transform3D t)
    {
        buffer[offset] = t.Basis.X.X;
        buffer[offset + 1] = t.Basis.Y.X;
        buffer[offset + 2] = t.Basis.Z.X;
        buffer[offset + 3] = t.Origin.X;
        buffer[offset + 4] = t.Basis.X.Y;
        buffer[offset + 5] = t.Basis.Y.Y;
        buffer[offset + 6] = t.Basis.Z.Y;
        buffer[offset + 7] = t.Origin.Y;
        buffer[offset + 8] = t.Basis.X.Z;
        buffer[offset + 9] = t.Basis.Y.Z;
        buffer[offset + 10] = t.Basis.Z.Z;
        buffer[offset + 11] = t.Origin.Z;
    }
    public static TreeChunk Create(IEnumerable<TreeData> data, string name = "Trees") => Create(Prepare(data.ToArray()), name);
    public static TreeChunk Create(PreparedTrees prepared, string name = "Trees", bool shadowLod = true)
    {
        var chunk = new TreeChunk { Name = name, Source = prepared.Trees, ShadowLodEnabled = shadowLod };
        foreach (var batch in prepared.Batches)
        {
            using var trunk = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Trunk, InstanceCount = batch.Trunks.Length };
            using var crown = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = Crown(batch.Species, false), InstanceCount = batch.Crowns.Length };
            trunk.Buffer = batch.TrunkBuffer;
            crown.Buffer = batch.CrownBuffer;
            var trunkNode = new MultiMeshInstance3D { Name = $"Trunks_{batch.Species}", Multimesh = trunk };
            var crownNode = new MultiMeshInstance3D { Name = $"Crowns_{batch.Species}", Multimesh = crown };
            using var shadow = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
                Mesh = ShadowCrown(batch.Species), InstanceCount = batch.Crowns.Length };
            shadow.Buffer = batch.CrownBuffer;
            var shadowNode = new MultiMeshInstance3D { Name = $"TreeShadow_{batch.Species}", Multimesh = shadow,
                Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly,
                MaterialOverride = chunk.ShadowMaterial };
            chunk.AddChild(trunkNode);
            chunk.AddChild(crownNode);
            chunk.AddChild(shadowNode);
            chunk.Batches.Add(new(batch.Species, trunkNode, crownNode, batch.Trunks, batch.Crowns, batch.Colors, shadowNode));
        }
        ChristmasDecorations.DecorateTrees(chunk, prepared.Trees);
        return chunk;
    }
    public static Color LeafColor(int species, double yaw)
    {
        double h = (species == 2 ? .34 : species == 1 ? .32 : .28) + Math.Sin(yaw) * .018;
        double s = .42 + Math.Cos(yaw) * .06, l = species == 2 ? .16 : species == 1 ? .14 : .19;
        double p = l <= .5 ? l * (1 + s) : l + s - l * s, q = 2 * l - p;
        double Hue(double t)
        {
            if (t < 0)
                t += 1;
            if (t > 1)
                t -= 1;
            if (t < 1.0 / 6)
                return q + (p - q) * 6 * t;
            if (t < .5)
                return p;
            if (t < 2.0 / 3)
                return q + (p - q) * 6 * (2.0 / 3 - t);
            return q;
        }
        return new((float)Hue(h + 1.0 / 3), (float)Hue(h), (float)Hue(h - 1.0 / 3));
    }
}

public sealed record PreparedTreeSpecies(int Species, Transform3D[] Trunks, Transform3D[] Crowns, Color[] Colors, float[] TrunkBuffer, float[] CrownBuffer);
public sealed record PreparedTrees(TreeData[] Trees, PreparedTreeSpecies[] Batches)
{
    // Managed source/transforms/buffers plus both GPU copies; excludes shared tree meshes.
    public long EstimatedBytes => Trees.LongLength * 428;
}
public sealed record TreeBatch(int Species, MultiMeshInstance3D Trunk, MultiMeshInstance3D Crown,
    IReadOnlyList<Transform3D> TrunkTransforms, IReadOnlyList<Transform3D> CrownTransforms, IReadOnlyList<Color> Colors,
    MultiMeshInstance3D ShadowCrown);
public partial class TreeChunk : Node3D
{
    public TreeData[] Source = Array.Empty<TreeData>();
    public readonly List<TreeBatch> Batches = new();
    private bool? _trunksVisible;
    private int? _crownLod;
    private bool _shadowLodEnabled = true;
    private (double Distance, int Detail)? _lastLod;
    public bool ShadowLodEnabled
    {
        get => _shadowLodEnabled;
        set { _shadowLodEnabled = value; if (_lastLod is { } lod) UpdateShadowLod(lod.Distance, lod.Detail); }
    }
    internal readonly ShaderMaterial ShadowMaterial = new() { Shader = GD.Load<Shader>("res://shaders/tree_shadow.gdshader") };
    private bool? _coarseShadows;
    private float _coverage = -1;
    public const double ShadowCoarseBegin = 550, ShadowCoarseReturn = 500, ShadowFadeBegin = 700, ShadowFadeEnd = 1100;
    public const double CrownMiddleDistance = 250, CrownLodDistance = 850, TrunkHideDistance = 1100;
    internal static double LodUpdateRadius(int detail) => Math.Max(TrunkHideDistance, Math.Max(CrownLodDistance, ShadowFadeEnd)) * (detail == 3 ? 2 : 1);
    internal float ShadowCoverage => _coverage;
    private void UpdateShadowLod(double distance, int detail)
    {
        double scale = detail == 3 ? 2 : 1;
        // Chunk-centre distance: retain full detail for all trees in chunks touching the near-camera area.
        bool coarse = ShadowLodEnabled && (detail == 1 || distance >= (_coarseShadows == true ? ShadowCoarseReturn : ShadowCoarseBegin) * scale);
        float coverage = coarse ? 1 - Mathf.SmoothStep((float)(ShadowFadeBegin * scale), (float)(ShadowFadeEnd * scale), (float)distance) : 1;
        coverage = MathF.Round(coverage * 255) / 255;
        if (_coarseShadows == coarse && _coverage == coverage) return;
        foreach (var batch in Batches)
        {
            if (_coarseShadows != coarse)
            {
                batch.Trunk.CastShadow = batch.Crown.CastShadow = coarse
                    ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
            }
            batch.ShadowCrown.Visible = coarse && coverage > 0;
            // Fully opaque shadow proxies use Godot's fast depth shader. Only the fade band needs dithering.
            bool fading = coverage > 0 && coverage < 1;
            if ((_coverage > 0 && _coverage < 1) != fading || _coverage < 0)
                batch.ShadowCrown.MaterialOverride = fading ? ShadowMaterial : null;
        }
        if (_coverage != coverage) ShadowMaterial.SetShaderParameter("coverage", coverage);
        _coarseShadows = coarse; _coverage = coverage;
    }
    public int LodChanges
    {
        get; private set;
    }
    public void UpdateLod(double distance, int detail = 2)
    {
        _lastLod = (distance, detail);
        UpdateShadowLod(distance, detail);
        double scale = detail == 3 ? 2 : detail == 1 ? 0 : 1;
        bool trunksVisible = distance < TrunkHideDistance * scale;
        int crownLod = distance >= CrownLodDistance * scale ? 2 : distance >= CrownMiddleDistance * scale ? 1 : 0;
        if (_trunksVisible == trunksVisible && _crownLod == crownLod)
            return;
        LodChanges++;
        foreach (var batch in Batches)
        {
            if (_trunksVisible != trunksVisible)
                batch.Trunk.Visible = trunksVisible;
            if (_crownLod != crownLod)
                batch.Crown.Multimesh.Mesh = TreeScenery.Crown(batch.Species, crownLod);
        }
        _trunksVisible = trunksVisible;
        _crownLod = crownLod;
    }
}
