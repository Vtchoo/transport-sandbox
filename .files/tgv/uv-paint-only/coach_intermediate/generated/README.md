# TGV intermediate coach v0

Catalog item: **TGV intermediate coach SketchUp** (`tgv-sud-est-intermediate-coach-sketchup`). Source geometry and the manually authored five-island UV layout remain unchanged. All 188 source triangles survive (136 paint / 52 solid). No scaling or origin translation is applied. The authored body spans approximately 18.300 m; the articulation pitch is 18.700 m, with shared supports at +/-9.350 m. The difference is joint clearance, not missing body length.

Final editable atlas: **`tgv-sud-est-orange.png`**, 4096 x 4096. This is a scripted paint transfer from the approved end-coach texture, not another AI repaint. `scripts/paint-coach-livery.py` samples the source side/end colours by real height above railhead and applies them to the target face UVs. The roof and shoulders use the source grey. Windows are the target model's openings; the source window layout and logos are not copied. The source/profile atlas is retained as `tgv-sud-est-orange-profile.png`.

`scripts/align-uv-side-paint.py` then aligns the upper side to its 52 mirrored lower-side triangles. `stripe-level-final.json` records a maximum 0.004 m side-to-side stripe-boundary difference at nine longitudinal stations. Geometry, UV coordinates, windows and other mapped islands are preserved. `review/` contains seven software-rendered views of the actual runtime GLB; native lighting differs.

Reproduce the paint transfer:

```text
python scripts/paint-coach-livery.py --reference-mapping .files/tgv/uv-paint-only/coach_end/v0/tgv_coach_end_v0-uv-map.json --reference-texture .files/tgv/uv-paint-only/coach_end/v0/generated/tgv-sud-est-orange.png --mapping .files/tgv/uv-paint-only/coach_intermediate/tgv_coach_intermediate_v0-uv-map.json --output .files/tgv/uv-paint-only/coach_intermediate/generated/tgv-sud-est-orange-profile.png --side-islands 1 4 --roof-islands 2 --end-islands 0 3
python scripts/align-uv-side-paint.py --mapping .files/tgv/uv-paint-only/coach_intermediate/tgv_coach_intermediate_v0-uv-map.json --texture .files/tgv/uv-paint-only/coach_intermediate/generated/tgv-sud-est-orange-profile.png --output .files/tgv/uv-paint-only/coach_intermediate/generated/tgv-sud-est-orange.png --island 1
node scripts/import-godot-tgv.mjs --vehicle=coach-intermediate --version=v0
```

The import reads the final PNG without regenerating it, so manual painting can be reimported independently. Both ends use `tgv-pse-articulated`, shared bogie, zero additional gap. Temporary bogie geometry/materials come from the existing TGV; each connected joint renders one bogie. Existing unpowered coach physics is inherited as the current baseline. This is a generic saloon model; separate class/bar variants are not introduced.

Native checks: `--suite=tgv-coach`, `--suite=tgv-import`, `--suite=train`. The coach suite now uses this actual imported intermediate definition for full-set curved/straight support checks, 200.190 m length and ten bodies plus thirteen visible bogies.

Smooth-shading trial: the intermediate body paint surfaces use 45-degree, angle-weighted smoothing across shared geometric edges, including UV seams. Sharp edges above that threshold, separate materials, bogies, positions, UVs and polygon count stay unchanged. This is baked into the imported normals, with no runtime smoothing calculation. `import-settings.json` retains the angle for later imports. Use `--smooth-angle=0` with the importer to restore authored normals, or `--smooth-angle=45` to enable the trial again. `review-before-smoothing/` and `review-smooth/` show the same mesh before and after with interpolated vertex-normal lighting. This changes shading, not the silhouette or paint material's roughness.
