# Deterministic lighting data derived from the existing foliage; never repaints the albedo.
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class TreeNormalMapBuilder {
    public static void Build(string source, string output, int width, int height, double[] regions) {
        using (var image = new Bitmap(source)) using (var result = new Bitmap(width, height, PixelFormat.Format32bppArgb)) {
            var field = new double[width * height];
            for (int r = 0; r < regions.Length; r += 4) {
                var rect = new[] { regions[r], regions[r+1], regions[r+2], regions[r+3] };
                for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) {
                    double u = ((x + .5) / width - rect[0]) / rect[2], v = ((y + .5) / height - rect[1]) / rect[3];
                    if (u < 0 || u > 1 || v < 0 || v > 1) continue;
                    double px = u * 2 - 1, py = v * 2 - 1;
                    // Approximate rounded crown depth, with a small blurred leaf-cluster perturbation.
                    // This is an artistic approximation, not a depth reconstruction from a photograph.
                    double crown = Math.Sqrt(Math.Max(.04, 1 - .7 * px * px - .7 * py * py)) * .18;
                    double light = 0;
                    int sx = (int)((x + .5) / width * image.Width), sy = (int)((y + .5) / height * image.Height);
                    for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) {
                        var c = image.GetPixel(Math.Max(0, Math.Min(image.Width - 1, sx + i * 2)), Math.Max(0, Math.Min(image.Height - 1, sy + j * 2)));
                        light += (.2126 * c.R + .7152 * c.G + .0722 * c.B) / 255;
                    }
                    field[y * width + x] = crown + .008 * light / 25;
                }
            }
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) {
                double dx = (field[y * width + Math.Min(width - 1, x + 1)] - field[y * width + Math.Max(0, x - 1)]) * width * .5;
                double dy = (field[Math.Min(height - 1, y + 1) * width + x] - field[Math.Max(0, y - 1) * width + x]) * height * .5;
                dx = Math.Max(-.65, Math.Min(.65, dx)); dy = Math.Max(-.65, Math.Min(.65, dy));
                double length = Math.Sqrt(dx * dx + dy * dy + 1);
                result.SetPixel(x, y, Color.FromArgb(255, (int)Math.Round((-.5 * dx / length + .5) * 255),
                    (int)Math.Round((.5 * dy / length + .5) * 255), (int)Math.Round((.5 / length + .5) * 255)));
            }
            result.Save(output, ImageFormat.Png);
        }
    }
}
'@
$treeAssetRoot = Join-Path $PSScriptRoot '../godot/assets/scenery'
[TreeNormalMapBuilder]::Build((Join-Path $treeAssetRoot 'broadleaf.png'), (Join-Path $treeAssetRoot 'broadleaf-normal.png'), 256, 512, @(.068,.204,.88,.607))
[TreeNormalMapBuilder]::Build((Join-Path $treeAssetRoot 'pine.png'), (Join-Path $treeAssetRoot 'pine-normal.png'), 256, 512, @(.038,.128,.892,.718))
[TreeNormalMapBuilder]::Build((Join-Path $treeAssetRoot 'cypress-crowns.png'), (Join-Path $treeAssetRoot 'cypress-normal.png'), 512, 512, @(.044,.326,.401,.39, .624,.012,.253,.98))
