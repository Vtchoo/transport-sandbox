using Godot;
using System;
using System.Collections.Generic;

namespace TransportSandbox;

// Geometry conventions adapted from Three.js (MIT); license in assets/menu/README.md.
/// <summary>Instanced foliage cards and small solid trunks. Crown coordinates are normalized by radius/height.</summary>
public static class TreeGeometry
{
    private readonly record struct V(double X, double Y, double Z)
    {
        public V Lerp(V b, double t) => new(X + (b.X - X) * t, Y + (b.Y - Y) * t, Z + (b.Z - Z) * t);
        public V Unit()
        {
            double d = Math.Sqrt(X * X + Y * Y + Z * Z);
            return new(X / d, Y / d, Z / d);
        }
        public Vector3 Float() => new((float)X, (float)Y, (float)Z);
    }
    private sealed class Builder
    {
        public readonly List<Vector3> Vertices = new(), Normals = new();
        public readonly List<int> Indices = new();
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3? na = null, Vector3? nb = null, Vector3? nc = null)
        {
            int start = Vertices.Count;
            var face = (b - a).Cross(c - a).Normalized();
            Vertices.AddRange(new[] { a, b, c });
            Normals.AddRange(new[] { na ?? face, nb ?? face, nc ?? face });
            Indices.AddRange(new[] { start, start + 2, start + 1 });
        }
        public ArrayMesh Mesh()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Godot.Mesh.ArrayType.Max);
            arrays[(int)Godot.Mesh.ArrayType.Vertex] = Vertices.ToArray();
            arrays[(int)Godot.Mesh.ArrayType.Normal] = Normals.ToArray();
            arrays[(int)Godot.Mesh.ArrayType.Index] = Indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }
    public static ArrayMesh Trunk()
    {
        var builder = new Builder();
        Cylinder(builder, .013, .025, .38, 5, .19, false);
        return builder.Mesh();
    }
    public static ArrayMesh ShadowCrown(int species)
    {
        var builder = new Builder();
        if (species == 1) Cylinder(builder, 0, 1, .82, 5, .59, true);
        else if (species == 2) Icosahedron(builder, 0, new(0, .55, 0), new(.9, .47, .9));
        else Icosahedron(builder, 0, new(0, .69, 0), new(1, .32, .9));
        return builder.Mesh();
    }
    public static ArrayMesh Crown(int species, bool distant) => Crown(species, distant ? 2 : 0);
    public static ArrayMesh Crown(int species, int lod, bool volume = true)
    {
        var vertices = new List<Vector3>(); var normals = new List<Vector3>();
        var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var indices = new List<int>();
        float bottom = species == 2 ? .08f : species == 1 ? .12f : .33f, top = 1.02f;
        float middle = (bottom + top) * .5f, half = (top - bottom) * .5f;
        // Main and canopy textures are separate samplers, keeping one instanced surface per species.
        Vector2 Uv(bool canopy, Vector2 p)
        {
            if (species == 2) return canopy ? new(.044f + p.X * .401f, .326f + p.Y * .39f)
                : new(.624f + p.X * .253f, .012f + p.Y * .98f);
            // Exact half-atlas crops: remap X only; Y and all artwork pixels are unchanged.
            if (canopy || species == 0) return new(.068f + p.X * .88f, .204f + p.Y * .607f);
            return new(.038f + p.X * .892f, .128f + p.Y * .718f);
        }
        void Quad(Vector3[] corners, bool canopy)
        {
            int first = vertices.Count;
            bool bent = volume && lod == 0;
            int columns = bent ? 3 : 2, rows = bent && canopy ? 3 : 2;
            var face = (corners[1] - corners[0]).Cross(corners[3] - corners[0]).Normalized();
            for (int row = 0; row < rows; row++) for (int column = 0; column < columns; column++)
            {
                float u = (float)column / (columns - 1), v = (float)row / (rows - 1);
                var point = corners[0].Lerp(corners[1], u).Lerp(corners[3].Lerp(corners[2], u), v);
                if (bent) point += face * MathF.Sin(u * MathF.PI) * (canopy ? .025f * MathF.Sin(v * MathF.PI) : .12f);
                if (bent && canopy) point.Y += point.X * .02f + point.Z * .015f;
                vertices.Add(point);
                var normal = bent ? new Vector3(point.X * .5f, (point.Y - middle) * 1.2f + .2f, point.Z * .5f) + face * .6f
                    : new Vector3(point.X * .4f, .8f, point.Z * .4f);
                normals.Add(normal.Normalized());
                uv.Add(Uv(canopy, new(u, 1 - v))); uv2.Add(new(canopy ? 1 : 0, 0));
            }
            for (int row = 0; row < rows - 1; row++) for (int column = 0; column < columns - 1; column++)
            {
                int a = first + row * columns + column, b = a + 1, c = a + columns, d = c + 1;
                indices.AddRange(new[] { a, d, b, a, c, d });
            }
        }

        void Upright(float yaw)
        {
            var rotation = new Basis(Vector3.Up, yaw);
            Vector3 Point(float x, float y) => rotation * new Vector3(x, y, 0) + new Vector3(0, middle, 0);
            Quad(new[] { Point(-1, -half), Point(1, -half), Point(1, half), Point(-1, half) }, false);
        }
        void Canopy(float y, float radius)
        {
            // Horizontal cards must use radius in BOTH axes, independent of the tree's height scaling.
            Quad(new[] { new Vector3(-radius, y, radius), new(radius, y, radius),
                new(radius, y, -radius), new(-radius, y, -radius) }, true);
        }
        if (lod == 2)
        {
            Upright(0); Upright(MathF.PI / 2);
            Canopy(species == 2 ? .5f : species == 1 ? .5f : .7f, species == 2 ? .85f : species == 1 ? .65f : .85f);
        }
        else
        {
            for (int i = 0; i < 3; i++) Upright(i * MathF.PI / 3);
            Canopy(species == 2 ? .4f : species == 1 ? .45f : .6f, species == 2 ? .9f : species == 1 ? .72f : .9f);
            if (lod == 0) Canopy(species == 2 ? .75f : species == 1 ? .72f : .82f, species == 2 ? .5f : species == 1 ? .38f : .65f);
        }
        using var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        if (lod != 0 || !volume) return mesh;
        using var surface = new SurfaceTool(); surface.CreateFrom(mesh, 0); surface.GenerateTangents();
        var result = surface.Commit(); mesh.Dispose(); return result;
    }
    private static void Cylinder(Builder builder, double top, double bottom, double height, int segments, double y, bool flat)
    {
        // Float32BufferAttribute rounds before translate() in Three.js.
        Vector3 Vertex(double radius, int i, double localY) => new((float)(radius * Math.Sin(i * Math.Tau / segments)),
            (float)((float)localY + y), (float)(radius * Math.Cos(i * Math.Tau / segments)));
        Vector3 Normal(int i) => new V(Math.Sin(i * Math.Tau / segments), (bottom - top) / height, Math.Cos(i * Math.Tau / segments)).Unit().Float();
        for (int i = 0; i < segments; i++)
        {
            var a = Vertex(top, i, height / 2);
            var b = Vertex(bottom, i, -height / 2);
            var c = Vertex(bottom, i + 1, -height / 2);
            var d = Vertex(top, i + 1, height / 2);
            if (top > 0)
                builder.Triangle(a, b, d, flat ? null : Normal(i), flat ? null : Normal(i), flat ? null : Normal(i + 1));
            if (bottom > 0)
                builder.Triangle(b, c, d, flat ? null : Normal(i), flat ? null : Normal(i + 1), flat ? null : Normal(i + 1));
        }
        foreach (bool upper in new[] { true, false })
        {
            double radius = upper ? top : bottom;
            if (radius == 0)
                continue;
            double localY = height / 2 * (upper ? 1 : -1);
            var center = Vertex(0, 0, localY);
            for (int i = 0; i < segments; i++)
            {
                var a = Vertex(radius, i, localY);
                var b = Vertex(radius, i + 1, localY);
                if (upper)
                    builder.Triangle(a, b, center);
                else
                    builder.Triangle(b, a, center);
            }
        }
    }
    private static void Icosahedron(Builder builder, int detail, V offset, V scale)
    {
        double t = (1 + Math.Sqrt(5)) / 2;
        V[] vertices = {new(-1,t,0),new(1,t,0),new(-1,-t,0),new(1,-t,0),new(0,-1,t),new(0,1,t),
            new(0,-1,-t),new(0,1,-t),new(t,0,-1),new(t,0,1),new(-t,0,-1),new(-t,0,1)};
        int[] indices = {0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,10,7,6,7,1,8,
            3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1};
        Vector3 Transform(V p)
        {
            var v = p.Unit().Float();
            return new((float)((float)(v.X * scale.X) + offset.X), (float)((float)(v.Y * scale.Y) + offset.Y), (float)((float)(v.Z * scale.Z) + offset.Z));
        }
        for (int face = 0; face < indices.Length; face += 3)
        {
            var a = vertices[indices[face]];
            var b = vertices[indices[face + 1]];
            var c = vertices[indices[face + 2]];
            int cols = detail + 1;
            var grid = new V[cols + 1][];
            for (int i = 0; i <= cols; i++)
            {
                var aj = a.Lerp(c, (double)i / cols);
                var bj = b.Lerp(c, (double)i / cols);
                int rows = cols - i;
                grid[i] = new V[rows + 1];
                for (int j = 0; j <= rows; j++)
                    grid[i][j] = rows == 0 ? aj : aj.Lerp(bj, (double)j / rows);
            }
            for (int i = 0; i < cols; i++)
            for (int j = 0; j < 2 * (cols - i) - 1; j++)
            {
                int k = j / 2;
                if (j % 2 == 0)
                    builder.Triangle(Transform(grid[i][k + 1]), Transform(grid[i + 1][k]), Transform(grid[i][k]));
                else
                    builder.Triangle(Transform(grid[i][k + 1]), Transform(grid[i + 1][k + 1]), Transform(grid[i + 1][k]));
            }
        }
    }
}
