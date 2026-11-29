# TGV Sud-Est intermediate and bar coaches — modelling guide

R2–R7 are separate coach bodies supported at the articulation joints. **They do not each carry two private bogies.** Make the body asset separately from the shared bogies; the game assembly will create one bogie at each adjacent coach joint.

Use the [main dimension sheet and references](tgv-sud-est-sketchup-reference.md#drawings-and-dimensions), [shared bogie guide](bogie-sketchup-reference.md) and [connection rules](assembly-and-catalog-reference.md).

## Datums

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
