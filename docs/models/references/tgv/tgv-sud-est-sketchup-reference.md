# TGV Sud-Est — SketchUp modelling reference

Baseline: the **original orange, single-deck, bicurrent TGV Paris–Sud-Est** already represented in the game. Checked 2026-11-28. Model **1:1 in metres**, including for HO physics. Do not borrow the nose, roof equipment or running gear from the gas-turbine TGV 001, Atlantique, Réseau or Duplex.

Use the [shared authoring conventions](../../sketchup-reference.md), [electric equipment](../../electric-sketchup-reference.md), [bogies](../../bogie-sketchup-reference.md) and [headlights](../../headlight-sketchup-reference.md). This document takes precedence over older generic statements about independent two-bogie coaches.

## Individual modelling guides

Each car is a separate vehicle asset. The full train is an assembly reference, not one indivisible catalog model.

- [Power car: body, private bogies and pantographs](power-car-sketchup-reference.md)
- [End coaches R1/R8: outer bogie and inner shared support](end-coach-sketchup-reference.md)
- [Intermediate and bar coaches R2–R7](intermediate-coach-sketchup-reference.md)
- [Powered and shared bogies, wheelsets and joint covers](bogie-sketchup-reference.md)
- [Assembly connections and compatible catalog behaviour](assembly-and-catalog-reference.md)

The assembly/catalog document describes the intended integration, including filtering for the current attachment point. It is not a claim that shared-support placement is already implemented.

## Drawings and dimensions

![Power car, coach support datums, bogie and shared-support schematics](tgv-sud-est-modelling-measures.svg)

[Open the dimension sheet](tgv-sud-est-modelling-measures.svg). These are original **datum schematics**, not accurate nose, window or shell contours to trace. Dimensions refer to the stated endpoints; a coupling envelope includes space that is not solid bodywork.

The main visual reference is the [ACTGV technical presentation](https://actgv.fr/wp-content/uploads/2020/06/TGV-PSE-Pr%C3%A9sentation-revue-pour-le-site-20-06-2020.pdf): **PDF page 19 / printed page 84** has the orange formation's side elevations and interior plans; **PDF page 20 / printed page 85** has a coach cross-section. Page numbers are one-based. These sheets distinguish the support spacings from the vehicle envelopes.

| Measurement | Metres | Datum / source |
| --- | ---: | --- |
| Power-car length | **22.150** | Coupling envelope; ACTGV p.84 |
| Power-car bogie centres | **14.000** | Swivel to swivel; ACTGV p.84 |
| Nose-end coupling plane to front bogie | **5.020** | ACTGV p.84 |
| Rear bogie to rear coupling plane | **3.130** | Derived: 22.150 − 14.000 − 5.020 |
| End coach R1/R8 length allocation | **21.845** | Coupling plane to articulation plane; ACTGV p.84 |
| End coach support spacing | **18.700** | Outer powered bogie to shared articulation; ACTGV p.84 |
| End coach coupling plane to outer bogie | **3.145** | Derived: 21.845 − 18.700 |
| Intermediate coach R2–R7 pitch | **18.700** | Between articulation/support planes; ACTGV p.84 |
| Bogie axle spacing | **3.000** | ACTGV p.84 |
| Coach cross-section width | **2.814** | ACTGV p.85 drawing |
| Coach railhead-to-roof height | **3.432** | ACTGV p.85 drawing |
| Coach floor height | **1.032** | Same cross-section drawing |
| Power-car overall height | **4.080** | TRB figure 42; equipment envelope, not flat roof level |
| New wheel tread diameter | **0.920** | TRB Sud-Est technical table |
| Axle centre height | **0.460** | Derived new-wheel radius; flange extends below railhead |
| Gauge | **1.435** | Between inner rail faces, not wheel or bogie overall width |

The [TRB technical paper, figure 42](https://onlinepubs.trb.org/Onlinepubs/trr/1988/1177/1177-007.pdf) supplies the power-car height and new-wheel diameter. Do not copy the dimensions of adjacent locomotive figures into the TGV drawing.

**Published dimensions disagree in places.** ACTGV summary tables round coach height/floor to 3.420/1.020 m, whereas its cross-section explicitly labels 3.432/1.032 m. This guide uses the drawing. The [SYSTRA TERGV study, section 2.2](https://cpdp.debatpublic.fr/cpdp-lgvpaca/docs/pdf/etudes/deplac_int/LGV_PACA-deplacements_intercites-Materiel_Roulant_TERGV-Systra-nov_2004.pdf) lists widths of 2.814 m for power cars and 2.904 m for trailers, conflicting with ACTGV's 2.814 m coach cross-section. Use **2.814 m as the working width** for this baseline and retain an editable width guide; the conflicting 2.904 m value is not silently treated as confirmed.

**Bogie overall length, width and top height are not verified here.** The 3.000 m dimension is axle spacing, not frame length. Wheels alone span **3.920 m** longitudinally (3.000 + 0.920); brake rigging/frame may project beyond them. Do not turn that span into a claimed complete bogie bounding box. Gauge likewise cannot establish frame width. Calibrate side photographs to axle centres, and label any outline estimates in your source model.

## Axes and exact placement guides

SketchUp: **red X transverse**, **green +Y forward**, **blue +Z up**, railhead **Z=0**. Game conversion is SketchUp `(X,Y,Z)` → `(-X,Z,Y)`, after accounting for any axis conversion already performed by the exporter.

For a power car, put the model origin halfway between its bogie pivots at rail level:

| Feature | SketchUp coordinates / plane, metres |
| --- | --- |
| Front / rear bogie origin | `(0,+7,0)` / `(0,-7,0)` |
| Front bogie axle centres | `(0,+8.5,0.46)` / `(0,+5.5,0.46)` |
| Rear bogie axle centres | `(0,-5.5,0.46)` / `(0,-8.5,0.46)` |
| Nose-end coupling plane | `Y=+12.020` |
| Rear coupling plane | `Y=-10.130` |
| Width guides | `X=±1.407` |

The power car's envelope is **asymmetric** about the origin. Do not centre the nose and rear coupling planes at ±11.075 m.

For an intermediate coach, place its origin halfway between shared-support planes: `Y=±9.350`. For an end coach, use the same support stations, with **+Y pointing toward the power car**: outer powered bogie at `+9.350`, inner articulation at `−9.350`, outer coupling plane at `+12.495`. This last envelope is asymmetric too. Rotate the opposite end's assembly 180° about vertical in the train layout; do not mirror it with a negative scale.

These support planes establish the mechanical layout, not where to terminate every sheet-metal face. Leave room for gangways and articulation covers using the reference drawing. Do not create overlapping 18.700 m solid boxes and then add arbitrary coupling gaps.

## Shared bodies and bogies

The coach **bodies remain separate rigid components**. The bogies between them are shared: each exists once and supplies the same support datum to both neighbours. For the full set:

```text
M1 — R1 — R2 — R3 — R4 — R5 — R6 — R7 — R8 — M2
```

There are **13 two-axle bogies**: four under the power cars, two outer powered bogies under R1/R8, and seven shared trailer bogies between R1…R8. Thus six powered and seven unpowered bogies. See the [ACTGV bogie document](https://actgv.fr/wp-content/uploads/2012/05/Bogie-des-TGV-PSE-2012.pdf); its introductory bullet list has a typo calling one power car's bogies unpowered, while its heading, diagrams and total identify six powered bogies.

For game integration we will use an assembly graph: a body references two support IDs, and adjacent bodies reference the **same** articulation support ID. The shared bogie follows that support once. Body transforms must retain the authored support spacing and the coincident joint; independently placing every body by an unrelated route sample would allow gaps on curves. Gangway covers can be a separate joint assembly. The actual suspension has articulation rings and more complex load paths; this graph is the intended visual/game abstraction, not a mechanical suspension simulation.

The [existing articulation configuration](../../vehicle-articulation.md) supports body-local parts and independent sections. **It does not yet implement shared inter-body support ownership.** The names below are authoring contracts for that future adapter, not features activated automatically by naming a node. Keep the source correct rather than adding a second copy of each shared bogie to fit the current coach renderer.

## Files and components to model

Start with separate editable files for `tgv-sud-est-power`, `tgv-sud-est-end-coach`, `tgv-sud-est-coach`, `tgv-sud-est-bar`, `tgv-sud-est-bogie-powered` and `tgv-sud-est-bogie-shared`. Keep an additional full formation assembly for alignment checks. R1 and R8, and first/second-class coaches, have different windows/doors/equipment: shared base geometry is useful, but one identical shell should not stand in for all eight.

Suggested assembly hierarchy:

```text
tgv-sud-est-reference-assembly
  power-m1
    body
    bogie-front
      frame
      wheelset-01
      wheelset-02
    bogie-rear
    pantograph-ac
    pantograph-dc
  coach-r1
    body
    reference-support-outer
    reference-support-inner
  coach-r2 ... coach-r8
  bogie-r1-outer
  bogie-shared-r1-r2
  bogie-shared-r2-r3 ... bogie-shared-r7-r8
  bogie-r8-outer
  power-m2
```

`reference-*` components are non-rendering guides, excluded from runtime geometry. Bogie roots sit at rail-level pivot datums; wheelset origins sit at actual axle centres. Within each bogie, wheelset-01 is local +Y, wheelset-02 local −Y, each 1.500 m from its pivot. Preserve unique assembly instance names even when reusing component definitions. Keep powered and shared bogie definitions separate.

On the Sud-Est the traction motors are **body-mounted**, with transmission to the powered axles; do not attach all motor geometry rigidly to the swivelling frame. ACTGV's bogie PDF shows this layout. Choose either original coil-spring trailer suspension or the later pneumatic conversion consistently. Orange paint alone does not fix the date; the ACTGV document describes the conversion beginning in 1986.

Model both pantographs as independent components, origins at their roof mounting bases. Use one lowered rest pose, separate arms/contact shoes, and a raised-envelope reference outside the export. Record the actual equipment and direction from the chosen roof photograph. Do not assume the AC/DC pantographs are interchangeable or symmetrically positioned. Follow the electric guide for hinge axes.

## Materials, UVs and export

Use arbitrary UV group names inside brackets: `paint-[nose]`, `paint-[side-x-positive]`, `paint-[side-x-negative]`, `paint-[roof]`, `paint-[rear]`. Distinct saturated placeholder colours help identify regions; the atlas replaces the paint roles. Preserve bracket labels during UV authoring and strip them only when resolving runtime material roles. Use the existing runtime roles such as `glass-tinted`, `metal-steel`, `metal-dark` and `metal-stainless` for unpainted details; do not bake highlights or transparent glazing into the livery.

Keep both sides readable and separately oriented on the atlas; do not mirror lettering. Arrange the nose next to its adjoining side areas and retain matching stripe heights. Make the orange/grey boundary continuous across end coaches and intermediate coaches. Give the nose enough atlas space to avoid stretching the SNCF markings. Keep livery logos distinct from emissive headlights/markers.

Export COLLADA with **component hierarchy preserved**, **triangulation enabled**, edges and hidden geometry disabled, and two-sided faces disabled. Export texture maps only where actually used. Fix reversed faces before export; keep transforms at real metre scale and avoid negative-scale mirrors. Supply the `.skp`, `.dae`, any images and a short note identifying the chosen date/road number, support coordinates and material groups. Keep guides and duplicate raised pantographs out of runtime exports.

## Reference workflow and checks

1. Establish power-car and coach support datums before shaping the nose. Verify the numeric chain: **2×22.150 + 2×21.845 + 6×18.700 = 200.190 m**.
2. Import the ACTGV elevation into a separate reference group. Calibrate a known **14.000 m pivot spacing** on a power car or **18.700 m articulation pitch** on a coach, using Tape Measure inside that group so the rest of the model is not resized. Check a second known dimension. Scans can distort; photos introduce perspective.
3. Build one power-car shell, one end coach, one intermediate coach and both bogie families first. Compare front, side and roof views before adding tiny fittings.
4. Check the complete straight assembly, then a curved reference assembly: shared joints coincide, bogies are not duplicated, body corners/gangways have clearance, and the rear power car's nose faces outward.
5. Reuse meshes/materials, not mirrored text or baked world transforms. Put windows, fans and repeated small fittings in reusable components. Keep invisible interior detail minimal.

For Trainiax images, see the shared [pixel conversion table and SketchUp import steps](../../sketchup-reference.md#trainiax-drawings-pixels-to-real-metres): original 1:55 images use **0.0188148148 metres per pixel**. For a resized image, use `metres_per_pixel = known_distance_m / measured_pixel_span`. For example, 14.000 m spanning 700 pixels gives **0.020 m/pixel**. The schematic SVG in this folder is a datum aid, not a replacement for prototype contours.

Further primary reference: [SNCF Archives, *Rames TGV Paris Sud-Est: document technique*, dossier 0010LM0039](https://www.archives.sncf.com/rames-tgv-paris-sud-est-document-technique/). Its archive download is large (about 595 MB); it is a reference link, not bundled into the project. For visual research, use the orange-set and roof/bogie photographs in the ACTGV presentation, while keeping original and rebuilt equipment distinct.
