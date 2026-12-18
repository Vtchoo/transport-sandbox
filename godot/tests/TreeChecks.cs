using Godot;
using System;
using System.Linq;
using System.Text.Json;

namespace TransportSandbox.Tests;

public static class TreeChecks
{
    public static void Run(Action<bool, string> check)
    {
        TreeSpeciesChecks.Distribution(check);
        var vegetation = JsonData.Read("res://tests/vegetation-fixtures.json");
        foreach (var sample in vegetation.GetProperty("cases").EnumerateArray())
        {
            var settings = JsonData.Settings(sample.GetProperty("settings"));
            var sampler = new Terrain.TerrainSampler(settings.Seed, settings.MountainHeight, settings.HorizontalScale, settings.SeaLevel);
            int x = sample.GetProperty("x").GetInt32(), z = sample.GetProperty("z").GetInt32();
            var actual = Terrain.Vegetation.Generate(sampler, x, z);
            var expected = sample.GetProperty("trees");
            check(actual.Length == expected.GetArrayLength(), "Natural-tree count matches original");
            bool identical = actual.Length == expected.GetArrayLength();
            for (int i = 0; identical && i < actual.Length; i++)
                identical = actual[i] == expected[i].GetSingle();
            check(identical, $"All natural-tree positions, dimensions, yaws and species match original ({settings.Seed}, {x}, {z})");
        }
        var reference = JsonData.Read("res://tests/tree-fixtures.json");
        var geometry = reference.GetProperty("geometry");
        void Mesh(ArrayMesh mesh, JsonElement expected, double heightScale = 1)
        {
            var arrays = mesh.SurfaceGetArrays(0);
            var vertices = arrays[(int)Godot.Mesh.ArrayType.Vertex].AsVector3Array();
            var normals = arrays[(int)Godot.Mesh.ArrayType.Normal].AsVector3Array();
            var indices = arrays[(int)Godot.Mesh.ArrayType.Index].AsInt32Array();
            using var shadowArrays = mesh.ShadowMesh.SurfaceGetArrays(0);
            var shadowVertices = shadowArrays[(int)Godot.Mesh.ArrayType.Vertex].AsVector3Array();
            var shadowIndices = shadowArrays[(int)Godot.Mesh.ArrayType.Index].AsInt32Array();
            check(shadowVertices.Length < vertices.Length && shadowIndices.Length == indices.Length
                && indices.Select((value, i) => vertices[value] == shadowVertices[shadowIndices[i]]).All(v => v),
                "Optimized tree depth mesh preserves every triangle position and winding with fewer vertices");
            check(vertices.Length * 3 == expected.GetArrayLength(), "Tree triangle count matches Three.js");
            double error = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                error = Math.Max(error, Math.Abs(vertices[i].X - expected[i * 3].GetDouble()));
                error = Math.Max(error, Math.Abs(vertices[i].Y - expected[i * 3 + 1].GetDouble() * heightScale));
                error = Math.Max(error, Math.Abs(vertices[i].Z - expected[i * 3 + 2].GetDouble()));
                check(Math.Abs(normals[i].Length() - 1) < .00001, "Tree normal is normalized");
            }
            check(error < .000001, "Every procedural tree vertex matches original geometry");
            for (int i = 0; i < indices.Length; i += 3)
                check(indices[i] == i && indices[i + 1] == i + 2 && indices[i + 2] == i + 1, "Tree faces use Godot winding");
        }
        Mesh(TreeScenery.Trunk, geometry.GetProperty("trunk"), .38);
        for (int species = 0; species < TreeScenery.SpeciesCount; species++)
        {
            foreach (int lod in new[] { 0, 1, 2 })
            {
                var mesh = TreeScenery.Crown(species, lod);
                using var arrays = mesh.SurfaceGetArrays(0);
                var positions = arrays[(int)Godot.Mesh.ArrayType.Vertex].AsVector3Array();
                var uv = arrays[(int)Godot.Mesh.ArrayType.TexUV].AsVector2Array();
                var indices = arrays[(int)Godot.Mesh.ArrayType.Index].AsInt32Array();
                check(indices.Length / 3 == (lod == 0 ? 28 : 10 - lod * 2), "Foliage cards meet the near/middle/far triangle budget");
                if (lod == 0)
                {
                    var tangent = arrays[(int)Godot.Mesh.ArrayType.Tangent].AsFloat32Array();
                    check(tangent.Length == positions.Length * 4 && tangent.All(float.IsFinite), "Near foliage has finite tangent-space frames for normal mapping");
                }
                check(uv.Length == positions.Length && uv.All(v => v.X > 0 && v.X < 1 && v.Y > 0 && v.Y < 1),
                    "Foliage UVs remain inside the padded atlas; canopy cards use the round broadleaf sprite");
                check(positions.All(v => v.IsFinite()) && indices.All(i => i >= 0 && i < positions.Length), "Foliage mesh has finite positions and valid indices");
                check(mesh.ShadowMesh == null && mesh.SurfaceGetMaterial(0) is ShaderMaterial,
                    "Alpha-tested foliage keeps UVs for its depth and shadow passes");
                // At least one card has projected area from above; trees must not disappear at nadir.
                check(Enumerable.Range(0, indices.Length / 3).Any(i => Math.Abs((positions[indices[i*3+1]] - positions[indices[i*3]])
                    .Cross(positions[indices[i*3+2]] - positions[indices[i*3]]).Y) > .01f), "Foliage remains visible from directly above");
            }
        }
        var woodland = TreeScenery.CreateWoodland();
        check(woodland.Batches.Sum(batch => batch.Crown.Multimesh.InstanceCount) == 256, "All original menu trees are present");
        foreach (var expected in reference.GetProperty("batches").EnumerateArray())
        {
            var batch = woodland.Batches.Single(batch => batch.Species == expected.GetProperty("species").GetInt32());
            var transforms = expected.GetProperty("transforms");
            check(batch.Crown.Multimesh.InstanceCount == transforms.GetArrayLength(), "Tree species counts match original");
            void Transform(Transform3D actual, JsonElement matrix)
            {
                Vector3 Column(int column) => new(matrix[column * 4].GetSingle(), matrix[column * 4 + 1].GetSingle(), matrix[column * 4 + 2].GetSingle());
                check(actual.Origin.DistanceTo(Column(3)) < .00001 && actual.Basis.X.DistanceTo(Column(0)) < .00001
                    && actual.Basis.Y.DistanceTo(Column(1)) < .00001 && actual.Basis.Z.DistanceTo(Column(2)) < .00001,
                    "Menu tree position, yaw and scale match original transform");
            }
            for (int i = 0; i < transforms.GetArrayLength(); i++)
            {
                // Validate the exact submitted data: the headless dummy renderer has no GPU readback.
                Transform(batch.TrunkTransforms[i], transforms[i].GetProperty("trunk"));
                Transform(batch.CrownTransforms[i], transforms[i].GetProperty("crown"));
                var color = batch.Colors[i];
                var source = transforms[i].GetProperty("color");
                check(Math.Abs(color.R - source[0].GetDouble()) < 1e-6 && Math.Abs(color.G - source[1].GetDouble()) < 1e-6
                    && Math.Abs(color.B - source[2].GetDouble()) < 1e-6, "Per-tree leaf color matches original HSL");
            }
        }
        woodland.UpdateLod(850);
        check(woodland.Batches.All(batch => batch.Crown.Multimesh.Mesh == TreeScenery.Crown(batch.Species, true) && batch.Trunk.Visible), "Distant tree crowns switch at 850 metres");
        woodland.UpdateLod(1100);
        check(woodland.Batches.All(batch => !batch.Trunk.Visible), "Tree trunks hide at 1100 metres");
        woodland.UpdateLod(849);
        check(woodland.Batches.All(batch => batch.Trunk.Visible && batch.Crown.Multimesh.Mesh == TreeScenery.Crown(batch.Species, 1)), "Approaching from 850 restores middle foliage LOD");
        check(woodland.Batches.All(b => b.ShadowCrown.Visible && b.ShadowCrown.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly
            && b.Crown.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off), "Distant trees use separate coarse shadow casters without changing their visible crowns");
        woodland.UpdateLod(900);
        check(woodland.ShadowCoverage > 0 && woodland.ShadowCoverage < 1, "Tree shadows fade before their cutoff");
        woodland.UpdateLod(1100);
        check(woodland.Batches.All(b => !b.ShadowCrown.Visible && b.Crown.Visible), "Distant shadow cutoff preserves visible trees");
        woodland.UpdateLod(300);
        check(woodland.Batches.All(b => !b.ShadowCrown.Visible && b.Crown.CastShadow == GeometryInstance3D.ShadowCastingSetting.On
            && b.Trunk.CastShadow == GeometryInstance3D.ShadowCastingSetting.On), "Approaching restores original detailed tree shadows");
        woodland.UpdateLod(849);
        int changes = woodland.LodChanges;
        for (int i = 0; i < 100; i++) woodland.UpdateLod(500);
        check(woodland.LodChanges == changes, "Unchanged tree LOD does not repeatedly update rendering resources");
        void ExpectLod(double distance, int detail, int expected)
        {
            woodland.UpdateLod(distance, detail);
            check(woodland.Batches.All(b => b.Crown.Multimesh.Mesh == TreeScenery.Crown(b.Species, expected)),
                $"Tree distance {distance}, detail {detail} selects foliage LOD {expected}");
        }
        ExpectLod(249, 2, 0); ExpectLod(250, 2, 1); ExpectLod(850, 2, 2);
        ExpectLod(499, 3, 0); ExpectLod(500, 3, 1); ExpectLod(1699, 3, 1); ExpectLod(1700, 3, 2);
        ExpectLod(0, 1, 2); ExpectLod(100, 2, 0);
        if (DisplayServer.GetName() != "headless")
            foreach (var batch in woodland.Batches)
            {
                using var original = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = TreeScenery.Trunk, InstanceCount = 1 };
                for (int i = 0; i < batch.TrunkTransforms.Count; i++)
                {
                    check(batch.Trunk.Multimesh.GetInstanceTransform(i).IsEqualApprox(batch.TrunkTransforms[i]) && batch.Crown.Multimesh.GetInstanceTransform(i).IsEqualApprox(batch.CrownTransforms[i]), "GPU bulk tree buffer preserves original transforms");
                    check(batch.ShadowCrown.Multimesh.GetInstanceTransform(i).IsEqualApprox(batch.CrownTransforms[i]), "Coarse shadow caster preserves the tree's exact transform");
                    original.SetInstanceColor(0, batch.Colors[i]);
                    check(batch.Crown.Multimesh.GetInstanceColor(i).IsEqualApprox(original.GetInstanceColor(0)), "Bulk tree colors match the original setter after renderer precision conversion");
                }
            }
        woodland.Free();
    }
}
