# Latest-save factory-yard profile — 2026-12-14

The slowdown is a combination of CPU and GPU work. In the construction-materials yard, terrain was the largest GPU rendering cost isolated in these tests. Track-scene draw submission, train calculations, and periodic snow-mask uploads were substantial CPU costs. Trees still matter, especially from the forest-facing moving camera, but they do not explain the entire yard slowdown.

Loaded a copy of `debug-playground-3`, saved at `2026-12-14T12:27:18.8362669Z` (09:27 local): 24 trains, 283 vehicles, 759 track edges, and 562 signals. Original and copied snapshot SHA-256 matched after profiling: `C1CDF2F606BCC28AFD6AB1D6D653F463F06611369156C682DAD08AAA2AB33398`. Autosaving was disabled; the original world was not modified.

Godot 4.7.2 Mono, Compatibility renderer, Intel Iris Xe, 1920×1080. Existing user settings: terrain rings 3, tree detail 2, shadows off, resolution scale 1, FXAA off, VSync off, uncapped. Christmas and normal simulation remained enabled in live traces. Each launch waited for all 49 requested terrain chunks, terrain jobs, earthworks, and tree clearance to settle. Warmup took 37.5–49.8 seconds, excluding initial save/model loading.

The 75-second trace followed TGV Train 14 moving past the wider factory rail network. Its closest approach to the factory was about 671 m, so a second 45-second trace followed Train 32 at the factory station, 237 m from the factory center `(732.638, 6653.654)`. Train 32 remained stopped unloading; the rest of the simulation ran normally. Thus the second trace measures the dense yard view, rather than claiming that freight train moved through it.

| Live trace | Mean frame | p95 frame | p99 frame | Maximum | Mean GPU |
| --- | ---: | ---: | ---: | ---: | ---: |
| Moving TGV, 1,657 frames | 45.11 ms | 78.59 ms | 99.64 ms | 160.98 ms | 24.13 ms |
| Factory yard, 1,158 frames | 38.74 ms | 56.32 ms | 70.88 ms | 111.30 ms | 24.28 ms |

The yard throughput was approximately 26 FPS. The first TGV launch emitted a Godot GCHandle resource-binding exception during model loading; it completed, but its absolute timings should be treated as exploratory. The later yard/component runs did not emit that exception and are the primary evidence for the conclusions below.

The yard CPU scopes identify these costs. Scopes are nested: do not add parent and child timings. Renderer CPU measurements can include driver work/stalls and overlap GPU execution.

| Yard scope | Mean per rendered frame | p95 |
| --- | ---: | ---: |
| Train update, including movement and visuals | 13.71 ms | 26.39 ms |
| Simulation substeps, inside train update | 11.93 ms | 22.31 ms |
| Curve-speed calculation batches, inside substeps | 4.95 ms | 8.41 ms |
| Pose calculations, inside substeps | 1.76 ms | 3.52 ms |
| Applying visual poses | 0.87 ms | 2.34 ms |
| Synchronizing vehicle instances | 0.68 ms | 1.78 ms |
| Winter update, total | 3.05 ms | 13.93 ms |
| Rail snow-mask uploads, inside winter update | 1.54 ms | 8.14 ms |
| Train snow-clearing route samples | 0.59 ms | 2.84 ms |
| Rechecking vehicle Christmas decorations | 0.36 ms | 1.75 ms |
| Signal rendering updates | 0.66 ms | 2.92 ms |
| Track visibility/batching update | 0.03 ms | 0.07 ms |
| Industry simulation/update | 0.09 ms | 0.41 ms |
| Terrain streaming/update | 0.11 ms | 0.20 ms |
| Native renderer CPU measurement | 16.69 ms | 21.52 ms |

Slow frames require multiple fixed 60 Hz simulation ticks: the yard averaged 2.34 substeps per rendered frame, with up to 6. A separate 600-tick headless train-only run averaged 7.31 ms per tick, p95 11.67 ms; substeps averaged 3.50 ms, curve batches 1.59 ms, pose application 1.92 ms, and instance synchronization 1.68 ms. This run excludes terrain, industries, winter, and rendering. Native process/physics monitors are stale in this tight headless loop and should not be used.

For rendering isolation, froze the train simulation, camera, terrain streaming, industries, and winter updates in the loaded yard. Restored original render layers between cases, warmed each case for 45 frames, and measured 100–120 frames. Baselines were interleaved because integrated-GPU timings drifted. The values below are diagnostic removals, not proposed visual changes or additive savings.

| Component hidden | Draw calls before → after | GPU before → after | Interpretation |
| --- | ---: | ---: | --- |
| Terrain | 1,259 → 1,240 | 24.84–25.88 → 17.31 ms | Largest isolated GPU reduction in the yard, about 8 ms |
| Trees | 1,258 → 1,237 | 23.86–24.69 → 21.31 ms | About 3 ms GPU reduction in this view |
| Entire track scene, including signals and bridges | 1,258 → 265 | Adjacent baselines 23.86–27.88 → 24.48 ms | Large submission cost, less clear GPU savings |
| Rail snow overlays | 1,258 → 1,120 | 25.40–27.88 → 24.78 ms | Some submission cost; smaller GPU effect |
| Sleepers, repeated test | 1,258 → 1,111 | 29.91–30.55 → 29.30 ms | Only part of the track-scene cost |
| Bridges | 1,259 → 1,125 | 24.20–25.88 → 26.32 ms | Fewer draws, no clear GPU improvement |
| Signals | 1,259 → 1,162 | 24.20–27.13 → 24.03 ms | Submission contribution; modest/uncertain GPU effect |
| Trains | 1,258 → 1,137 | 26.15–30.55 → 25.19 ms | Secondary rendering contribution |
| Christmas bulbs | 1,258 → 1,208 | 26.15–28.73 → 29.17 ms | No measurable GPU improvement in this run |
| Falling snow | 1,258 → 1,258 | 25.82–28.73 → 26.90 ms | No measurable GPU improvement; weather was clear/fading |

Hiding the entire track scene reduced measured renderer CPU time from adjacent baselines of 20.74–22.88 ms to 7.36 ms. Hiding signals reduced it from 22.62–25.16 ms to 16.62 ms. This supports a draw-submission bottleneck around the rail yard; it is not evidence that track visibility calculations are slow. Removing tracks also removes their signals, bridges, sleepers, and rail snow, so the entire gain cannot be attributed to rail surfaces alone.

Terrain removal reduced reported primitives from approximately 2.66 million to 1.29 million. This test does not distinguish terrain vertex cost from the procedural surface shader's fragment cost; a simple-material versus mesh-detail comparison is the appropriate next terrain experiment. In the forest-facing TGV view, tree removal reduced GPU time from 25.36–27.63 ms to 18.44 ms, showing why tree cost depends strongly on the camera.

The most useful optimization targets, based on this save, are:

1. Reduce track-scene submission overhead while preserving geometry and visibility. Signals, sleepers, snow overlays, bridges, and surface batches all contribute; avoid assuming this is only sleepers or only rail meshes.
2. Reduce terrain GPU work after separating shader cost from mesh density. Smaller tree batches remain useful to test for forest-facing views, but are not the whole yard solution.
3. Avoid redundant rail-snow texture uploads. `WinterRail.Clear` marks already-cleared cells dirty; accumulation marks every mask dirty even when values remain saturated or changes do not affect the displayed R8 texture. `Upload` performs native `SetPixel` calls across each dirty mask before updating its texture. The new upload probe measured up to 10.98 ms in one frame.
4. Reuse curve-speed lookahead results safely when the route and relevant geometry have not changed. The current calculation scans the train and braking lookahead every 5 m on every simulation tick. This is the largest individually measured train calculation batch.

The profiles do not point to factory production, terrain streaming, Christmas bulb rendering, or the current light snowfall as the primary cause. Shadows were already disabled, so these results do not characterize a daytime shadows-enabled workload. Allocation averaged about 554 KB per rendered yard frame; most observed long frames did not coincide with a major GC, so GC alone does not explain the slowdown.

Changes made for this investigation are diagnostic only: more reliable follow-test warmup, uncapped timing with restoration, optional arrival rendering isolation, bridge/signal isolation cases, and separate snow-clearing/upload scopes. No graphics quality or simulation behavior was changed.

Build completed with zero errors and 292 existing warnings. All profiling runners and the winter regression suite reported `PASS`; Godot also logged sandbox user-log/certificate access errors, so the native process exit code was nonzero despite the runner results. Summary data is in [factory-yard-2026-12-14.json](factory-yard-2026-12-14.json). Full samples, screenshots, and logs remain under `godot/.godot/current-profile/` and `godot/.godot/current-*.log`.

Reproduce from the repository root with `C:/Godot/Godot_v4.7.2-stable_mono_win64_console.exe` and these arguments after building `godot/Transport Sandbox.csproj`:

```text
--headless --path godot tests/runner.tscn -- --suite=save-performance --save=res://.godot/current-profile-save --phase=simulation --frames=600 --output=res://.godot/current-profile

--path godot --resolution 1920x1080 tests/runner.tscn -- --suite=follow-performance --save=res://.godot/current-profile-save --train=32 --seconds=45 --name=factory-yard-follow --output=res://.godot/current-profile --arrival-isolation=true --isolation-frames=120 --isolation-cases=baseline,notrees,baseline-trees,notracks,baseline-tracks,norailsnow,baseline-snow,notown,baseline-town,notrains,baseline-trains,nobulbs,baseline-bulbs,nosnowfall,baseline-end --timeout=360

--path godot --resolution 1920x1080 tests/runner.tscn -- --suite=follow-performance --save=res://.godot/current-profile-save --train=32 --seconds=1 --name=factory-components --output=res://.godot/current-profile --arrival-isolation=true --isolation-frames=100 --isolation-cases=baseline,noterrain,baseline-terrain,nobridges,baseline-bridges,nosignals,baseline-end --timeout=240
```
