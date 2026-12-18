# Tree volume comparison - 2026-12-18

Godot 4.7.2 Compatibility, Intel Iris Xe. This compares flat textured cards with curved near cards plus normal maps; it does not compare against the former solid trees. The control uses the current shader with normal strength zero and flat geometry. Albedo artwork, positions, camera and LOD thresholds stay fixed. Simulation, streaming and weather are frozen during measurement, VSync and the FPS limit disabled. Each ABBA case warms for 60 frames and measures 240 frames. Both features are tested together.

| Scene | Resolution | Flat GPU mean | Volume GPU mean | Flat frame mean | Volume frame mean | Draw calls |
|---|---|---:|---:|---:|---:|---:|
| 30 close trees, shadows on | 1280 x 800 | 2.738 ms | 2.915 ms | 3.045 ms | 3.216 ms | 23 to 23 |
| Saved-world yard, train 32 | 1920 x 1080 | 25.434 ms | 24.002 ms | 26.195 ms | 24.664 ms | 1269 to 1269 |

The controlled forest observed +0.177 ms GPU time (+6.5%). Its submitted triangles rise from 902 to 1442. Three batches use the near LOD. The yard has 119 tree batches, five near; triangles rise from 2,284,989 to 2,295,969. It uses the copied December 14 save and its existing settings (shadows off). The yard control GPU means vary from 28.18 to 22.69 ms, exceeding the apparent improvement: this is not evidence of a speedup. The forest also has some run-to-run drift. A single ABBA run estimates cost, not a universal FPS prediction.

The one-second follow trace preceding the yard comparison is initialization only and is excluded from this table. These are frozen render comparisons after positioning the follow camera, not sustained moving-train simulation measurements. Renderer CPU timing in the raw JSON is not total game simulation CPU time. Raw viewport fields were supplied from the known viewport/launch dimensions because the original Vector2 serializer emitted an empty object; future runs serialize explicit dimensions.

Run native `tests/runner.tscn -- --suite=tree-volume --timeout=90` for the forest, rendering captures and geometry checks. For the yard use `--suite=follow-performance --save=res://.godot/current-profile-save --train=32 --seconds=1 --name=tree-volume-yard --tree-volume-comparison=true --audio=false --output=res://.godot/tree-volume-profile --timeout=300` at 1920 x 1080. Keep other game instances closed. Screenshots are written beside the raw benchmark outputs under `.godot`.

Build, native tree-volume/follow-performance/tree-shadows checks and headless winter checks passed. Godot emitted sandbox user-log and shader-cache write errors; these also cause process exit 1, while the test runner reports PASS. See the adjacent JSON for all four cases per scene.
