# TGV Sud-Est end coaches R1/R8 — modelling guide

An end coach connects a power car to the articulated coach rake. It has **one private outer powered bogie** and **one inner support shared with the next coach**. R1 and R8 are separate visual variants: use the reference plans for their windows, doors, service areas and equipment. Do not stretch an intermediate coach to produce them.

Use the [main dimensions, sources and drawing](tgv-sud-est-sketchup-reference.md#drawings-and-dimensions), [bogie guide](bogie-sketchup-reference.md) and [assembly connections](assembly-and-catalog-reference.md).

## Axes and dimensions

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
