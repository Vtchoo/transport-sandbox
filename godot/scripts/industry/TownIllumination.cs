using Godot;
using System;
using System.Collections.Generic;

namespace TransportSandbox;

public static class TownIllumination
{
    private static readonly Dictionary<(string, bool), ShaderMaterial> Materials = new();
    private static readonly string[] Colors = { "ffd696", "ffe9bd", "dce9ff" };
    public static string? WindowColor(string town, TrackVector position, int floor, int pane)
    {
        // Stable plot/floor/pane keys keep existing windows unchanged across growth, saves and culling.
        uint hash = TownGrowth.Seed(town);
        foreach (long value in new[] { (long)Math.Round(position.X * 100), (long)Math.Round(position.Z * 100), floor, pane })
        { hash = unchecked((hash ^ (uint)value) * 16777619); hash = unchecked((hash ^ (uint)(value >> 32)) * 16777619); }
        hash ^= hash >> 16; hash = unchecked(hash * 2246822519u); hash ^= hash >> 13;
        return hash % 100 < 42 ? Colors[(hash / 100) % Colors.Length] : null;
    }
    public static ShaderMaterial Material(string color, bool bulb = false)
    {
        if (!Materials.TryGetValue((color, bulb), out var material))
        {
            material = new() { Shader = GD.Load<Shader>("res://shaders/town_lights.gdshader") };
            material.SetShaderParameter("lit_color", new Color(color)); material.SetShaderParameter("bulb", bulb);
            Materials[(color, bulb)] = material;
        }
        return material;
    }
}
