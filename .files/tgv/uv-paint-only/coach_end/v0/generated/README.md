# TGV end coach v0

Source: `../tgv_coach_end_v0-uv.glb` and the accompanying manual UV map. All 324 source triangles survive: 212 paint and 112 solid-material triangles. The UV layout is preserved; the source reports a bounding-box overlap warning and two near-zero-width UV sliver islands. No geometry was discarded or rescaled.

Final editable texture: **`tgv-sud-est-orange.png`** (4096 x 4096). Generated with the built-in image tool from the manual atlas, approved manually repainted power-car livery and prototype formation drawing. Original 1254 x 1254 AI outputs and both prompts remain here; the selected refinement is resampled to the atlas resolution. It uses grey roof shoulders and no invented coach logos/class designation. `review/` contains inspection renders of the actual imported model; lighting differs from the game renderer.

The final PNG now includes the user-approved scripted stripe alignment. `scripts/align-uv-side-paint.py` transfers paint from the lower atlas side to the upper side via 62 matched mirrored triangles. The geometry, UVs, enclosed window pixels and other mapped islands remain unchanged. The pre-edit texture is retained as `tgv-sud-est-orange-before-script-alignment.png`; the corrected sibling is `tgv-sud-est-orange-aligned.png`. `review-aligned/` shows both corrected sides. `stripe-level-aligned.json` records the measured maximum stripe-boundary mismatch of 0.004 m at three longitudinal stations (previously 0.278 m). `scripts/check-livery-stripes.py` checks that the side-to-side difference stays below 0.020 m.

Rebuild native model/catalog entry:

```text
node scripts/import-godot-tgv.mjs --vehicle=coach-end --version=v0
```

The original TGV bogie meshes/materials are reused as temporary running gear. The end coach remains a separate catalog item. A shared connection renders exactly one bogie; the next body's support uses the same position. Body support spacing is 18.700 m, coupling envelope 21.845 m. Import changes only the origin, by -1.5725 m along game Z; geometry dimensions and UVs remain intact. Existing unpowered coach physics is retained as a provisional baseline, rather than introducing unverified historical end-coach traction figures.

Native validation: `--suite=tgv-coach`, `--suite=tgv-import` and `--suite=train`. Shared-support tests include curves, orientation, editing, production placement, material overrides, instancing and interpolation. See the end-coach modelling guide for authoring datums and the native connection contract.

Body paint surfaces now use the same 45-degree angle-weighted smoothing as the intermediate coach. Normals are baked during import, including across shared UV-seam edges; geometry, UVs, textures and default bogies are unchanged. `import-settings.json` retains the angle for future imports. Pass `--smooth-angle=0` to restore authored normals. `review-smooth/` contains seven software-rendered views using the actual runtime normals; native lighting differs. Native `tgv-coach` and `tgv-import` checks pass.
