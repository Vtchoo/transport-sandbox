# Snow-upload optimization and rendering experiments — 2026-12-14

Kept the snow-mask upload optimization. Terrain shader experiments and larger rail batches did not show sufficiently reliable frame-time improvements, so the production terrain shader and 256 m rail batch size remain unchanged.

`WinterRail` now retains full-precision snow coverage for accumulation and saves, maintains a separate R8 byte buffer for rendering, and uploads only when encoded pixels change. Texture updates use one bulk `Image.SetData` call instead of one native `SetPixel` call per pixel. Already-empty cells and fully covered masks avoid redundant work. Snow-clearing geometry, plow behaviour, snowfall, and graphics settings are unchanged.

Both live comparisons used the same copied save, Train 32 at the construction-materials yard, a 1920×1080 viewport, original terrain shader, 256 m rail surface cells, and 45 seconds of normal simulation after streaming settled. Hardware/settings match [the initial investigation](factory-yard-2026-12-14.md).

| CPU scope | Before mean | After mean | Before p95 | After p95 |
| --- | ---: | ---: | ---: | ---: |
| Snow-mask texture upload | 1.535 ms | 0.100 ms | 8.139 ms | 0.608 ms |
| Rail snow update, including uploads | 2.542 ms | 1.333 ms | 12.247 ms | 6.099 ms |
| Entire winter update | 3.053 ms | 2.145 ms | 13.926 ms | 9.418 ms |

Upload scope time fell approximately **93.5% on average and 92.5% at p95**. Its maximum fell from 10.977 ms to 1.449 ms. Scopes are nested and should not be added. An earlier 20-second post-change trace also measured 0.092 ms mean / 0.539 ms p95 for uploads.

**An overall FPS improvement has not been established.** The separate final launch averaged 44.37 ms per frame versus 38.74 ms in the initial launch. Train update time rose from 13.71 to 18.62 ms, while GPU time was 24.28 versus 24.81 ms. The train simulation was not changed, but these runs do not isolate the cause of that variation. The upload-scope reduction is much more consistent than whole-frame timing. Train calculations and rendering remain substantial bottlenecks.

Rendering experiments used a frozen loaded scene, 45 warmup frames per case, interleaved controls, and 150–180 measured frames per case:

| Experiment | Evidence | Decision |
| --- | --- | --- |
| Skip zero-contribution sunlight BRDF at night | Changed shader measured 24.91–25.93 ms GPU around a 24.38 ms original-shader case | Reverted: no clear gain |
| Native terrain index-cache optimization | Baselines 22.51, 23.92, 22.80 ms; optimized cases 24.18 and 23.44 ms | Reverted: no clear gain |
| Cached ground-noise lattice | Initial paired night cases suggested about 0.7 ms savings; final night case was inconclusive; daytime cached/procedural was 26.31/26.29 ms | Reverted: insufficient repeatability |
| 512 m rail surface cells | Surface batches fell from 60 to 30. Final paired draw calls were 1,263 at 256 m versus 1,239 at 512 m; primitives increased about 0.8% | Kept 256 m default: frame-time results were mixed |

The existing surface batching works: no original source surfaces were visible alongside their batches. In one scene, disabling batching increased draw calls from 1,244 to 1,510 and frame time from roughly 27–29 ms to 31.38 ms. That supports retaining the existing batching, rather than replacing it on the assumption it was broken.

Only the useful diagnostic options remain in the harness: `--track-cell-size=256|512`, fixed-scene `trackcells256` / `trackcells512` cases (including repeat aliases), `simpleterrain`, and optional `--isolation-images=true` screenshots. Rejected terrain shader/index experiments were removed. The 512 m batch regression check verifies world-space vertex preservation, exact triangle counts, edits, rebasing, visibility, and deletion.

Snow regression checks cover redundant-clear upload suppression, sub-byte accumulation, a visible mask update, and equivalence to Godot's original R8 pixel conversion. Pixel equivalence is checked in graphical mode: the headless dummy renderer returns the initial image when reading an updated texture, so that readback assertion is skipped there. Upload counters and simulation assertions still run headlessly.

Build: zero errors, 292 existing warnings. Graphical winter and render-batch suites reported `PASS`. The final headless winter suite also reported `PASS`. Godot logs contain the previously observed sandbox log/certificate access errors and shader-cache write errors during graphical experiments; runner results were checked separately from the native exit code.

Machine-readable results: [winter-optimization-2026-12-14.json](winter-optimization-2026-12-14.json). Full samples and experimental screenshots remain in `godot/.godot/optimization-profile/`; logs are `godot/.godot/optimization-*.log` and `optimized-yard.log`. Repeated experimental case names overwrite their JSON output; logs retain both measurements. The original save was never used as a writable profiling world.

Reproduce the retained implementation after building `godot/Transport Sandbox.csproj`, using `C:/Godot/Godot_v4.7.2-stable_mono_win64_console.exe`:

```text
--path godot --resolution 1920x1080 tests/runner.tscn -- --suite=follow-performance --save=res://.godot/current-profile-save --train=32 --seconds=45 --name=optimized-yard --track-cell-size=256 --output=res://.godot/optimization-profile --timeout=300

--path godot tests/runner.tscn -- --suite=winter --timeout=90

--path godot tests/runner.tscn -- --suite=render-batches --timeout=90
```
