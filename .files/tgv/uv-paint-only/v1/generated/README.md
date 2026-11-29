# TGV SketchUp v1

This kit updates the existing **TGV SketchUp** catalog item (`tgv-sud-est-power-sketchup`). The original procedural TGV is preserved.

The user-authored `../tgv_power_car_v1-uv.glb` and `../tgv_power_car_v1-uv-map.json` are the geometry and UV inputs. The manual five-island layout is preserved. There are 878 source triangles, including 346 paint triangles. The newly paintable side panels carry their own TGV logos; no extra side decals are needed.

The orange Sud-Est artwork was generated using the built-in image tool with the manual atlas, the earlier v0 texture as a style reference, and the supplied prototype drawing. Initial and refinement prompts are retained here. Generated artwork is retained at its original resolution, and `tgv-sud-est-orange.png` is resampled to the 4096 x 4096 atlas size for runtime use.

Run `node scripts/import-godot-tgv.mjs --version=v1` to rebuild the native model and livery. The two bogies are extracted from the preserved original TGV source under `../../v0/default-tgv-bogies-source.glb`, retaining the original geometry and wheel/frame material settings. Asymmetric body supports and the 22.150 m envelope are preserved.

`godot-import-report.json` records version, source/mapping/texture hashes and triangle counts. `review/` contains seven views rendered from the runtime GLB and paired seam colour measurements. These are software inspection renders; native game lighting differs.

Native validation uses `tests/runner.tscn -- --suite=tgv-import`, checking the separate vehicle, preservation of the original TGV, bogie material/geometry parity, placement, reversing and instancing.
