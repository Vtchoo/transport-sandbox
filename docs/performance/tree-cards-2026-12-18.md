# Foliage cards: before and after, December 18, 2026

The initial version measured here rendered tree crowns with original alpha-cutout artwork on five planes nearby and three at distance. A subsequent change adds a four-plane middle LOD at 250?850 m; the measurements below predate that change. They also predate the subsequent species-randomness correction, which restores lowland conifers and refreshes cached vegetation. This substantially reduces foliage geometry. The measured moving-train improvement is modest; a frozen-scene comparison shows a clearer GPU benefit.

## Moving train

Train 14, starting at 53.9 km/h, followed for 45 seconds from the same copied save. These runs include the normal train simulation, audio updates, streaming, weather and UI. Screenshots were disabled during timing.

| Metric | Solid trees | Foliage cards | Change |
|---|---:|---:|---:|
| Mean frame time | 30.36 ms | 29.65 ms | -2.3% |
| Mean FPS, reciprocal of mean frame time | 32.9 | 33.7 | +2.4% |
| p99 frame time | 61.86 ms | 51.03 ms | -17.5% |
| Mean GPU time | 19.35 ms | 17.71 ms | -8.5% |
| Mean renderer CPU time | 12.54 ms | 11.61 ms | -7.4% |
| Mean submitted triangles, whole scene | 2,062,672 | 1,874,158 | -9.1% |
| Mean draw calls | 1,064 | 1,061 | Essentially unchanged |
| Mean train update | 10.63 ms | 10.96 ms | No intended simulation change |

There is one full-game run per condition. They start from the same snapshot but are not deterministic simulation replays. The small average FPS change should not be treated as a guaranteed gain. The train moved about 134–137 metres between the first and last captured positions.

## Factory yard and render isolation

The separate 20-second runs following parked train 32 were noisy: mean frame time changed from 27.32 to 36.32 ms, GPU time from 19.23 to 20.05 ms, and train-update time from 7.89 to 14.66 ms. The latter is unrelated to any intentional simulation change, so this pair alone does not isolate tree rendering.

To control that variance, a further run froze the entire game process subtree after loading the factory view. The camera, trains, terrain and lighting stayed fixed. It switched old/new/new/old meshes in one process, warming up for 60 frames and measuring 240 frames per case. Screenshots were captured after timing. Old geometry and materials were reconstructed from the existing parity fixture in test code; production has no alternate legacy renderer.

| Fixed-view case | Mean GPU | Mean frame time | Triangles | Draw calls |
|---|---:|---:|---:|---:|
| Old, first | 29.82 ms | 30.45 ms | 2,649,835 | 1,226 |
| New, first | 25.66 ms | 26.19 ms | 2,268,917 | 1,226 |
| New, second | 25.52 ms | 26.18 ms | 2,268,917 | 1,226 |
| Old, second | 33.93 ms | 34.54 ms | 2,649,835 | 1,226 |

Averaging both cases per renderer gives **31.88 → 25.59 ms GPU time**, approximately **19.7% lower**, with **14.4% fewer whole-scene triangles**. The old cases also reveal clock/background drift; the reversed order reduces that bias without eliminating it. These render-only absolute timings are not directly comparable to the full-game runs above. CPU and GPU scopes overlap and must not be added together.

## Geometry and rendering

| Crown | Old nearby / distant triangles | New nearby / distant triangles |
|---|---:|---:|
| Broadleaf | 320 / 20 | 10 / 6 |
| Conifer | 42 / 10 | 10 / 6 |

Instancing, density, seeded placement and LOD distances are preserved. Three upright cards and two horizontal canopy cards form nearby crowns; distant crowns use two upright cards and one canopy card. Trunks retain their polygon count but stop inside the lower crown. Alpha scissoring avoids sorted blended transparency; mipmaps reduce distant shimmer. Existing distant shadow proxies remain separate, while close foliage shadows use the texture cutout.

Fewer triangles do not reduce the number of instanced draw calls. Cutouts also introduce texture sampling and overlapping fragments, so the large foliage geometry reduction does not translate directly into the same reduction in whole-game frame time.

## Environment and reproduction

- Godot 4.7.2 Mono, Compatibility/OpenGL, Intel Iris Xe, 1920 × 1080.
- Copied save timestamp: `2026-12-14T12:27:18.8362669Z`; original user save untouched.
- Local graphics: terrain rings 3, standard tree detail, shadows off, resolution scale 1, FXAA off, VSync off, no FPS cap.
- One Godot game instance per run; no concurrent builds during measured windows.
- Baseline source commit: `18aefd9ff0d02195d8187de0dd7fd340b3d75324`.

After building/importing the project, run the moving-train trace with:

```powershell
& 'C:/Godot/Godot_v4.7.2-stable_mono_win64_console.exe' --path godot --resolution 1920x1080 tests/runner.tscn -- --suite=follow-performance --save=res://.godot/current-profile-save --train=14 --seconds=45 --name=foliage-cards-moving --audio=false --output=res://.godot/tree-cards-profile --timeout=300
```

For the in-process fixed-view comparison, use `--train=32 --seconds=1 --name=yard-abba --tree-comparison=true`. The one-second trace only initializes the final view; the subsequent four render windows are the comparison.

Build, native `tree-cards`, native `tree-shadows`, headless `winter`, and all performance runs passed. Godot emitted the existing sandbox log/cache-write and certificate-store errors. Low, oblique, overhead and distant-LOD screenshots were inspected.

[Summary data](tree-cards-2026-12-18.json) retains both full-game pairs, five-second moving windows and the fixed-view comparison. Raw traces and screenshots are local under `godot/.godot/tree-cards-profile/`. [Artwork and generation prompts](../../godot/assets/scenery/README.md) document the original built-in imagegen texture.
