# TGV Sud-Est end coaches R1/R8 — modelling guide

An end coach connects a power car to the articulated coach rake. It has **one private outer powered bogie** and **one inner support shared with the next coach**. R1 and R8 are separate visual variants: use the reference plans for their windows, doors, service areas and equipment. Do not stretch an intermediate coach to produce them.

Use the [main dimensions, sources and drawing](tgv-sud-est-sketchup-reference.md#drawings-and-dimensions), [bogie guide](bogie-sketchup-reference.md) and [assembly connections](assembly-and-catalog-reference.md).

## Axes and dimensions

![End and intermediate coach support datums and cross-section](coach-modelling-measures.svg)

[Open the coach dimension drawing](coach-modelling-measures.svg). The drawing shows construction datums, not a shell contour to trace.

Work in metres, red X across, blue +Z up, green **+Y toward the power car**. This convention applies to both R1 and R8 source assets. Rotate the second end in the train assembly; do not use a negative-scale mirror.

| Feature | SketchUp datum / value |
| --- | --- |
| Origin | Railhead midway between the two supports |
| Outer private powered bogie | `(0,+9.350,0)` |
| Inner shared support | `(0,-9.350,0)` |
| Outer coupling plane | `Y=+12.495` |
| Support spacing | 18.700 m |
| Coupling plane to inner articulation plane | 21.845 m |
| Outer coupling overhang | 3.145 m |
| Working width | 2.814 m; X=±1.407 |
| Coach roof / floor above rail | 3.432 / 1.032 m |

The 21.845 m allocation includes the coupling/articulation space; it is not the length of a solid shell. Preserve the inner joint datum and shape the body ends/gangway from the reference. The main guide records the published width discrepancy.

## Components

```text
tgv-sud-est-end-coach-r1       # separate R8 visual asset/variant
  body
    shell
    glazing
    doors-and-steps
    underfloor-equipment
    body-mounted-traction-equipment
    coupler-outer
    gangway-inner-half
  bogie-outer
    frame
    wheelset-01
    wheelset-02
  reference-support-outer
  reference-support-inner
  reference-connector-outer
  reference-connector-inner
```

Place `bogie-outer` at Y=+9.350, Z=0. Its axle origins are local Y=±1.500, Z=0.460. Keep the inner shared bogie in its **own reusable file**; include an instance only in your excluded full-train reference assembly. It must not be baked into this coach export.

The outer connector is the coupling plane at +12.495; the inner connector is the shared-support plane at −9.350. Marker origins use rail-level datums. Visible couplers and gangway floors have their own physical heights.

## Paint and delivery

Group paint faces as `paint-[side-x-positive]`, `paint-[side-x-negative]`, `paint-[roof]`, `paint-[outer-end]` and `paint-[inner-end]`, or choose your own bracket labels. Match stripe heights to the intermediate coaches using railhead Z, rather than aligning UV islands by eye. Keep gangway rubber, glazing and unpainted running gear out of the paint atlas unless intentionally textured.

Deliver R1/R8 sources and exports separately, with the shared-support coordinates. No duplicate inner bogie. Keep a note identifying which reference arrangement/date each body follows.

## Build it in SketchUp

1. Set model units to metres and build at full size. Create a root component with its axes at the origin described above; keep its local axes aligned with the model axes.
2. Add construction guides at `Y=-9.350`, `Y=+9.350` and `Y=+12.495`. Add width guides `X=-1.407/+1.407`, a floor guide at `Z=1.032` and a roof-height guide at `Z=3.432`. The envelope runs from the inner articulation plane to the outer coupling plane: **21.845 m**. Its midpoint is **not** the model origin.
3. Block out the body inside those guides. The 3.432 m height is measured from railhead, not from the floor. Round the roof and taper the lower body from the cross-section drawing; do not make a rectangular box with all faces at maximum width.
4. Shape the outer end from the elevation: the end coach transitions toward the taller power car. Use the 3.432 m coach cross-section for the main saloon; trace the transition separately. Its detailed raised profile is not dimensioned in this guide.
5. Place an outer bogie reference at `Y=+9.350`. Its axle centres in vehicle coordinates are `Y=+7.850/+10.850`, `Z=0.460`. Place a separate shared-bogie reference at `Y=-9.350`, with axle centres `Y=-10.850/-7.850`, `Z=0.460`. The shared bogie naturally extends beyond this coach's inner joint plane.
6. Make doors, glazing and repeated fittings components. Keep the body at the vehicle origin; give the outer bogie its own component axes at its pivot. Give each wheelset axes through its axle with red X along the axle.
7. Check the outer connection against your power-car rear in a separate assembly file. Check the inner connection against an intermediate coach with a **single** shared bogie. Keep reference assemblies out of the vehicle export.

If using a default bogie initially, omit the actual bogie mesh and provide the pivot/axle notes above. Do not substitute an extra private bogie at the shared end. The native importer now supports the end coach and its shared joint through connection metadata. See the current import below.

## R1 and R8 are different bodies

Use the [ACTGV formation sheet, PDF page 19 / printed page 84](https://actgv.fr/wp-content/uploads/2020/06/TGV-PSE-Pr%C3%A9sentation-revue-pour-le-site-20-06-2020.pdf) for the original arrangement. R1 has a first-class saloon and baggage/service areas; R8 has a second-class saloon and a different service/door arrangement. Use the interior plan to explain blank side panels and smaller windows. Do not assume the two sides have identical openings: check the opposite side against a photograph or elevation before duplicating it.

Start with one end-coach base component, then make unique R1 and R8 copies before changing their openings. Author both with +Y toward their power car. Rotate R8 in the formation; do not mirror its lettering, doors or source axes.

## Paint and UV preparation

Use the current power-car texture as the livery continuity reference, including the **grey roof shoulders** from its manual repaint. Identify roof and shoulder faces separately from the orange upper side band. Suggested material groups:

| Faces | Material example |
| --- | --- |
| Main sides | `paint-[side-x-positive]`, `paint-[side-x-negative]` |
| Roof and curved shoulders | `paint-[roof]`, `paint-[roof-shoulders]` |
| Raised outer transition | `paint-[outer-transition]` |
| End walls and painted gangway surrounds | `paint-[outer-end]`, `paint-[inner-end]` |
| Glazing | `glass-tinted` |
| Diaphragms and hoses | `rubber` |
| Exposed running gear | `metal-dark`, with `metal-steel` on bare steel parts |

Bracket labels are arbitrary UV-authoring groups, not required runtime component names. Apply materials to front faces inside the components. Keep doors in their physical side positions in the atlas; do not detach each one into its own painting patch. Use independent side islands with readable lettering, a roof island and end islands. Place a seam at the roof/side boundary if it helps preserve the grey shoulder and straight stripe edges.

Record stripe boundaries as heights above railhead, sampled from the **current model and edited livery**, then reuse those heights on all coaches. Do not copy pixel rows between different atlases: their scale and orientation may differ. No precise stripe-height dimensions have been verified from the prototype drawings here.

## Reference scale and delivery checklist

For an unchanged Trainiax **1:55** drawing, multiply pixels by **0.0188148148 m/pixel**. An 18.700 m support span should be about **993.898 px**. For a resized image, calibrate directly with `18.700 / measured_support_span_px`; the printed scale label alone is insufficient. See the [pixel conversion and SketchUp import procedure](../../sketchup-reference.md#trainiax-drawings-pixels-to-real-metres).

Save, for example, `tgv_end_coach_r1_v0.skp` and `.dae`, and a separate R8 pair. Export COLLADA with triangulation and component hierarchy enabled; edges, hidden geometry and two-sided faces disabled. Exclude construction markers, reference images and duplicate bogies explicitly from the export copy. Keep texture maps enabled if used.

Before delivery, check real metre dimensions, outward face normals, no negative-scale mirrors, correct origin, separate body/bogie hierarchy, and one shared bogie per joint in the reference assembly. Full bogie frame length/height and exact shell-end setbacks remain undimensioned: use the [bogie guide](bogie-sketchup-reference.md) and source drawings rather than treating axle spacing as a frame bounding box.


## Current native import: end coach v0

The first imported item is **TGV end coach SketchUp** (`tgv-sud-est-end-coach-sketchup`). Its manual atlas and source GLB are in `.files/tgv/uv-paint-only/coach_end/v0/`; final paint is `generated/tgv-sud-est-orange.png`. Rebuild with:

```text
node scripts/import-godot-tgv.mjs --vehicle=coach-end --version=v0
```

The importer preserves the authored geometry and normalizes only the origin by -1.5725 m along game Z to centre the 21.845 m coupling envelope. Native support stations are +7.7775 / -10.9225 m. These correspond to the authoring datums +9.350 / -9.350 m. The exported body itself spans approximately 21.445 m; no scale is applied to fill its coupling clearances. The raised outer roof reaches approximately 4.080 m in this source; the imported geometry is not resized to the main-saloon height.

The existing TGV bogie geometry/materials are temporary visuals for both the private support and shared joints. A connected joint renders one copy, owned by the preceding vehicle in consist order. Isolated coach previews show both supports. The original procedural TGV and coach remain separate catalog entries.

The native connection types are `tgv-pse-power-rake` at the outer end and `tgv-pse-articulated` with `sharedBogie: true` at the inner end. Both use zero **additional** gap because the authored lengths already include the coupling/joint allocation. Compatible vehicles auto-orient on insertion; editing validates both adjacent ends. The solver retains rigid support spacing and shares the same track sample between adjacent bodies, including on curves and after rendering interpolation/origin shifts.

Physics currently inherits the existing unpowered TGV coach baseline (31,125 kg, 75 m/s limit). The historic end coach's traction contribution is not introduced by this visual/shared-support import. The first source is treated as a generic end-coach visual, without claiming to reproduce both R1 and R8 interior/window variants.
