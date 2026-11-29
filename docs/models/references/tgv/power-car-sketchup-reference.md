# TGV Sud-Est power car — modelling guide

Model one power car as one independently editable vehicle. Reuse it at the other end by rotation, with the nose outward. Do not combine the two power cars or their coaches in one exported vehicle. Use the [main dimension sheet and sources](tgv-sud-est-sketchup-reference.md#drawings-and-dimensions) and [connection guide](assembly-and-catalog-reference.md).

![Power-car and support dimensions](tgv-sud-est-modelling-measures.svg)

## Blocking dimensions

Work in metres: red X across, green +Y toward the nose, blue +Z up; railhead Z=0. Put the origin midway between the private bogie pivots.

| Feature | Value / SketchUp datum |
| --- | --- |
| Coupling envelope | 22.150 m |
| Front / rear bogie pivot | `(0,+7.000,0)` / `(0,-7.000,0)` |
| Nose coupling plane | `Y=+12.020` |
| Rear coupling plane | `Y=-10.130` |
| Working width | 2.814 m; guides `X=±1.407` |
| Overall height envelope | 4.080 m; not a uniform roof height |
| Bogie axle spacing | 3.000 m |
| New-wheel diameter | 0.920 m |

The front/rear overhangs are 5.020/3.130 m. This is an asymmetric envelope; do not recenter the geometry halfway between the coupling planes. Keep the contour editable until checked against the prototype elevation. Width/source discrepancies are explained in the main guide.

## Component hierarchy

```text
tgv-sud-est-power
  body
    shell
    glazing
    roof-equipment
    body-mounted-traction-equipment
    lights
    coupler-nose
    coupler-rake
    pantograph-ac
    pantograph-dc
  bogie-front
    frame
    wheelset-01
    wheelset-02
  bogie-rear
    frame
    wheelset-01
    wheelset-02
  reference-connector-nose
  reference-connector-rake
  reference-support-front
  reference-support-rear
```

Both bogies are private to this vehicle. Their roots have rail-level origins at Y=±7.000. Within each bogie, wheelsets are `(0,±1.500,0.460)` relative to that root. Wheelset-01 is local +Y, irrespective of the train's eventual travel direction.

Pantographs belong to the body and have their own mounting/hinge origins. Keep a single lowered pose in the export; place any raised reference on a separate, excluded layer/tag. Follow the [electric guide](../../electric-sketchup-reference.md). Body-mounted traction motors stay with the body, not the swivelling bogie frame.

The connector markers identify longitudinal coupling planes at rail level; they do not prescribe the physical coupler's vertical mounting height. Put visible coupler geometry at its researched height. Export the marker coordinates in the accompanying measurement note and exclude marker geometry.

## Paint and delivery

Suggested UV groups: `paint-[nose]`, `paint-[side-x-positive]`, `paint-[side-x-negative]`, `paint-[roof]`, `paint-[rear]`. These bracket labels are arbitrary authoring groups. Distinguish them with placeholder colours, keep lettering unmirrored, and retain separate glazing and metal roles. Follow the [common export instructions](tgv-sud-est-sketchup-reference.md#materials-uvs-and-export).

Deliver `tgv-sud-est-power.skp`, `.dae`, textures if used, and a note of all support/connector coordinates. No coaches or shared trailer bogies belong in this asset.

## Current game import

The current **v2** body uses the manual UV Workshop exports under `.files/tgv/uv-paint-only/v2/`. The importer uses that exported UV GLB and preserves the manual layout. V2 moves the upper shoulder faces into the roof island, with long strips alongside the central roof; the generated livery follows that layout. All versions retain the game's existing TGV bogies, including their original materials, until authored bogies are supplied. Earlier source files remain available under their own version folders.

Run `node scripts/import-godot-tgv.mjs --version=v2` after updating `generated/tgv-sud-est-orange.png` in that version's UV folder. The default version is v2; `--version=v0` or `--version=v1` reproduces an older import. It creates/updates the separate **TGV SketchUp** catalog item (`tgv-sud-est-power-sketchup`), including the selectable orange livery. The existing `tgv-sud-est-power` entry and model are preserved. The original procedural model is retained as `v0/default-tgv-bogies-source.glb` for repeatable bogie extraction.

The runtime model uses the coupling-envelope midpoint as its origin. The importer translates the authored body by **−0.945 m along game Z**, without scaling it, and registers asymmetric body supports at **+6.055 / −7.945 m**. Keep authoring around the bogie-midpoint origin described above; the importer performs this conversion. The new vehicle inherits the original TGV's physics and sound profile under its own catalog ID.

From v1 onward, the side panels are included in the paint selection, so their TGV lettering comes directly from the atlas. The importer only adds the older transparent side decals when the underlying panel lies outside the paint map, as in v0. Glazing and hardware use the native material roles; copied bogies preserve the original TGV's materials. The generated atlas and prompts, import report and seven-view review are saved under each version's `generated/` folder.
