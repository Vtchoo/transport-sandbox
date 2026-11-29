# TGV SketchUp v0 texture and import

The separate catalog item is `tgv-sud-est-power-sketchup`, displayed as **TGV SketchUp**. The original TGV model and definition are preserved.

- Authored geometry and manual UV layout: `../tgv_power_car_v0-uv.glb` and `../tgv_power_car_v0-uv-map.json`.
- Final runtime atlas: `tgv-sud-est-orange.png` (4096 x 4096). Generated artwork was delivered at 1254 x 1254 and resampled to the UV atlas dimensions.
- Generation used the built-in image tool, with the manual atlas and the supplied orange Sud-Est reference drawing. The original output and two refinements are retained here.
- Full initial prompt: `texture-prompt.txt`; follow-up edit instructions: `refinement-prompt.txt` and `final-refinement-prompt.txt`.
- Imported native model: `godot/assets/vehicles/tgv-sud-est-power-sketchup-1435.glb`; selectable livery: `godot/assets/vehicles/liveries/tgv-sud-est/orange.png` (paths from repository root).
- Repeatable importer: `node scripts/import-godot-tgv.mjs`. Its report is `godot-import-report.json`.
- Body source: 878 triangles, including 330 manually mapped paint triangles. Two default bogies and the existing separate TGV lettering are added from `../default-tgv-bogies-source.glb`.
- Native validation: `tests/runner.tscn -- --suite=tgv-import` checks the separate catalog item, unchanged legacy TGV, asymmetric placement, native materials, independent bogies, reversal and three instancing batches.
- `review/` contains seven software-rendered views of the actual runtime GLB and numerical seam comparisons. These renderings are inspection aids; the native lighting uses the game materials.
