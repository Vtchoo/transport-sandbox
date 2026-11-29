# TGV SketchUp v2

This kit updates the existing **TGV SketchUp** catalog item (`tgv-sud-est-power-sketchup`). The original procedural TGV is preserved.

The user-authored `../tgv_power_car_v2-uv.glb` and `../tgv_power_car_v2-uv-map.json` supply the geometry and manual five-island UV layout. There are 878 source triangles, including 346 painted triangles. V2 groups the upper shoulder strips with the roof island; the texture paints those strips orange and the main roof grey. Side lettering is part of the atlas, without additional decals.

The orange Sud-Est texture was generated with the built-in image tool using the v2 atlas, the v1 artwork as a style reference, and the supplied prototype drawing. `texture-prompt.txt` preserves the full prompt. `tgv-sud-est-orange-ai.png` is the original 1254 x 1254 generated image; `tgv-sud-est-orange.png` is resampled to 4096 x 4096 for the atlas. Earlier versions remain intact.

Run `node scripts/import-godot-tgv.mjs --version=v2` to rebuild the native model and livery. Both bogies use the preserved original TGV geometry and wheel/frame materials from `../../v0/default-tgv-bogies-source.glb`. The asymmetric body supports and 22.150 m placement envelope are retained.

`godot-import-report.json` records input hashes, version, triangle counts and bounds. `review/` contains seven software-rendered views of the actual runtime GLB and paired seam measurements. Both side logos, the nose lettering, roof shoulders and rear stripe were visually checked. Native lighting may differ from these inspection renders.

## Livery correction

The first v2 artwork was rejected for its livery design/colours. Correction artwork is generated from the v2 atlas and prototype drawing, without the v1 texture as a style reference. The body band is neutral grey, the orange is redder, and the cab remains orange with the side stripes ending behind it. `texture-correction-prompt.txt` and `texture-correction-refinement-prompt.txt` retain those prompts; the initial and refined correction images remain beside the original rejected generation. The final nose-lettering correction is recorded separately.

Reference photograph source consulted: https://commons.wikimedia.org/wiki/File:TGV_original_livery_1987.jpg . The remote image download was rejected by Wikimedia, so this photograph was not supplied to the image generator.

The current runtime texture includes the user's manual repaint of both long roof-shoulder strips from orange to grey. `tgv-sud-est-orange.png` is authoritative; the generated AI images are retained as earlier artwork only. `review-manual/` shows the manually edited texture on the runtime geometry. This texture has been reimported into the game.

Native checks: `tests/runner.tscn -- --suite=tgv-import` and `--suite=train`.

Body paint surfaces now use the same 45-degree angle-weighted smoothing as the coaches. Normals are baked during import, including across shared UV-seam edges; geometry, UVs, textures and default bogies are unchanged. `import-settings.json` retains the angle for future imports. Pass `--smooth-angle=0` to restore authored normals. `review-smooth/` contains seven software-rendered views using the actual runtime normals; native lighting differs. Native `tgv-import` and `tgv-coach` checks pass.
