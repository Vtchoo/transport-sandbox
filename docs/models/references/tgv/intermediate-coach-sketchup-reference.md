# TGV Sud-Est intermediate and bar coaches — modelling guide

R2–R7 are separate coach bodies supported at the articulation joints. **They do not each carry two private bogies.** Make the body asset separately from the shared bogies; the game assembly will create one bogie at each adjacent coach joint.

Use the [main dimension sheet and references](tgv-sud-est-sketchup-reference.md#drawings-and-dimensions), [shared bogie guide](bogie-sketchup-reference.md) and [connection rules](assembly-and-catalog-reference.md).

## Datums

![End and intermediate coach support datums and cross-section](coach-modelling-measures.svg)

[Open the coach dimension drawing](coach-modelling-measures.svg). Support planes and maximum dimensions are construction guides; the drawn boxes are not accurate body contours.

Work in metres. Red X transverse, green +Y designated front, blue +Z up. Put the origin at rail level halfway between the articulation supports.

| Feature | Value / SketchUp datum |
| --- | --- |
| Front support and joint plane | `(0,+9.350,0)` |
| Rear support and joint plane | `(0,-9.350,0)` |
| Support spacing / articulation pitch | 18.700 m |
| Working width | 2.814 m; X=±1.407 |
| Railhead to roof | 3.432 m |
| Floor above railhead | 1.032 m |

The main guide records uncertainty in published widths. The 18.700 m pitch is between joints; do not build an 18.700 m sealed box then add a gap at both ends. Follow the drawing for the shell termination and gangway clearance. A reference marker at Z=0 is a plan datum, not the mechanical bearing's actual height.

## Bodies and variants

Make first-class, second-class and **R4 bar-coach** bodies from reusable shell components, with their own doors/window layouts. The ACTGV printed page 84 shows the original arrangement. Preserve its numbering in your measurement notes. A passenger saloon window pattern should not be carried unchanged onto the bar/service areas.

```text
tgv-sud-est-coach             # or tgv-sud-est-bar
  body
    shell
    glazing
    doors-and-steps
    underfloor-equipment
    gangway-front-half
    gangway-rear-half
  reference-support-front
  reference-support-rear
  reference-connector-front
  reference-connector-rear
```

Do not add runtime bogie geometry beneath this root. For authoring alignment, put separate bogie instances under the full-train reference assembly and exclude them from the body export. A half gangway belongs to each body; any joint-wide cover or ring belongs to a separate joint asset. Define ownership before modelling, so the two halves do not both include the entire cover.

## UV and delivery

Use separate unmirrored side islands and a roof island. Suggested groups: `paint-[side-x-positive]`, `paint-[side-x-negative]`, `paint-[roof]`, `paint-[front-end]`, `paint-[rear-end]`. Reuse a livery's stripe height datums across coach variants, but give differing windows/service panels the appropriate face geometry and UV regions.

Deliver separate coach/bar sources and COLLADA exports using the [common settings](tgv-sud-est-sketchup-reference.md#materials-uvs-and-export), plus support coordinates and the prototype coach identity. The entire coach rake must not be one fused mesh.

## Build it in SketchUp

1. Work at full size in metres. Create the root/body component with local axes aligned to red X across, green Y along the car and blue Z up. Its origin is at rail level, at the midpoint between the two articulation planes.
2. Set construction guides at `Y=-9.350/+9.350`, `X=-1.407/+1.407`, `Z=1.032` for the floor and `Z=3.432` for the roof. A pitch reference box is **18.700 x 2.814 m** in plan; it reaches **3.432 m above railhead**. Its bottom at railhead is only a construction envelope, not the body underside.
3. Build the rounded/tapered cross-section from the [ACTGV cross-section, PDF page 20 / printed page 85](https://actgv.fr/wp-content/uploads/2020/06/TGV-PSE-Pr%C3%A9sentation-revue-pour-le-site-20-06-2020.pdf). Maximum width does not apply to every height. Keep the roof shoulders identifiable for their grey paint.
4. Shape the shell ends and gangways from the elevation. **18.700 m is joint-to-joint pitch**, not a verified closed-shell length. Do not extend solid end walls across the shared joint or add a conventional coupler gap on top of this pitch. The exact shell-to-joint setback must come from the drawing; it is not specified numerically here.
5. Add glazing, door recesses and underfloor equipment, keeping their layout appropriate to the chosen coach. Model visible window geometry; avoid creating full detailed interiors before they are needed.
6. Place separate shared-bogie references at both articulation planes in your assembly file. The front reference bogie's axles are `Y=+7.850/+10.850`, the rear reference bogie's are `Y=-10.850/-7.850`; all axle centres are at `Z=0.460`. These are **assembly references**, not four wheelsets owned by this body.
7. Test two adjacent bodies on a straight line. With both bodies facing +Y, the next body's origin is 18.700 m along Y. The first body's +9.350 support and the next body's -9.350 support coincide. Place exactly one bogie there. Also make a small angled reference assembly to check body corners and gangway clearance; do not model a rigid panel spanning both bodies.

Export only the body and body-owned gangway halves. The native shared-support solver is now available through connection metadata; intermediate coach assets still need their own importer/catalog definitions. Names alone do not enable Jacobs bogies. There is no need to model two private bogies and ask the game to hide one.

## Which bodies to make

The [ACTGV formation sheet, PDF page 19 / printed page 84](https://actgv.fr/wp-content/uploads/2020/06/TGV-PSE-Pr%C3%A9sentation-revue-pour-le-site-20-06-2020.pdf) distinguishes the original layouts:

| Coach | Baseline to model |
| --- | --- |
| R2 / R3 | First-class saloon; check service areas and door orientation separately |
| R4 | Bar / second-class arrangement; different small windows and large blank service panels |
| R5 / R6 / R7 | Second-class saloon; reusable shell with the correct window/door arrangement |

Start with an R5-style second-class body and the common cross-section. Make unique variants for the first-class and bar layouts. Do not treat R4 as the same saloon with a different texture. Use photographs for opposite-side details not shown by a single side elevation. Choose one era consistently rather than mixing original and rebuilt doors, suspension and fittings.

## Materials and atlas layout

Use `paint-[side-x-positive]`, `paint-[side-x-negative]`, `paint-[roof]`, `paint-[roof-shoulders]`, `paint-[front-end]` and `paint-[rear-end]` as convenient authoring groups. The bracket names are arbitrary. Give them distinct placeholder colours, applied directly to outward-facing geometry. Use `glass-tinted` for windows, `rubber` for diaphragms, `metal-dark` / `metal-steel` for exposed running gear and `interior` for visible interior parts.

For the orange livery, match the current manually edited power car: **grey roof and shoulders**, orange upper side band, thin off-white separator, grey middle band, thin off-white separator and orange lower body. Preserve actual railhead-based stripe heights between the vehicles. Their exact heights are not verified dimensions in the source sheet; sample the existing model/livery rather than inventing prototype measurements.

Keep both sides in long, recognizable islands at the same texel scale, plus roof/end islands. Do not mirror text-bearing UVs. Keep windows and doors at their body locations; do not scatter their surrounds into small anonymous patches. Do not paint duplicate windows over separately modelled glazing. Mark the front direction and grey shoulder boundaries on the UV guide, and test the atlas on the actual model before final painting. Texture pixels should not be copied by row from a different car's atlas.

## Reference scale and delivery checklist

The first intermediate asset is now imported as **TGV intermediate coach SketchUp**. Its kit is `.files/tgv/uv-paint-only/coach_intermediate/`, with the final editable texture in `generated/tgv-sud-est-orange.png`. Rebuild using `node scripts/import-godot-tgv.mjs --vehicle=coach-intermediate --version=v0`. Both connection interfaces are `tgv-pse-articulated` with shared bogies and zero added gap. The body geometry and UVs retain their authored dimensions; the 18.700 m articulation pitch is not used to stretch the approximately 18.300 m shell. The livery is transferred from the approved end coach by physical height and aligned with the mirrored-side script. Both rendered sides and numerical stripe heights are checked. Class-specific and bar variants remain separate assets to model later.

For an unchanged Trainiax **1:55** image, use **0.0188148148 m per pixel**; 18.700 m is about **993.898 px**. If it was resized, use `18.700 / measured_joint_span_px`. See the [shared conversion table and SketchUp import steps](../../sketchup-reference.md#trainiax-drawings-pixels-to-real-metres). Calibrate between articulation centres, not between the visible body ends.

Deliver separate files such as `tgv_intermediate_coach_r5_v0.skp` / `.dae`, `tgv_intermediate_coach_r2_v0` and `tgv_bar_coach_r4_v0`, plus a note naming the coach, era and support coordinates. Export triangulated COLLADA with hierarchy preserved; exclude edges, hidden geometry, two-sided faces, reference drawings and temporary bogie instances. Keep texture maps enabled if used.

Check that the exported coach contains **zero bogies**, that the two support datums stay at +/-9.350 m, and that no fixed geometry bridges into its neighbour. Bogies and joint-wide rings/covers are separate assets, instantiated once per connection. Exact bogie frame bounds are not established by the 3.000 m axle spacing; use the [shared bogie guide](bogie-sketchup-reference.md).
