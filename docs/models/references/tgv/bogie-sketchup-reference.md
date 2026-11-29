# TGV Sud-Est bogies and shared joints — modelling guide

Create reusable bogie assets separately from the coach bodies. A **private** bogie belongs to one vehicle; a **shared** bogie belongs to a connection between two vehicles. Ownership is assembly metadata, not a reason to duplicate the geometry inside both coaches.

See the [main measurements and source caveats](tgv-sud-est-sketchup-reference.md#drawings-and-dimensions) and [ACTGV running-gear diagrams](https://actgv.fr/wp-content/uploads/2012/05/Bogie-des-TGV-PSE-2012.pdf). Use these diagrams for geometry rather than substituting a generic freight bogie.

## Separate definitions

| Definition | Where used | Authored content |
| --- | --- | --- |
| Powered bogie, power-car version | Two per power car | Frame, wheelsets, axle gear and appropriate suspension |
| Powered bogie, end-coach version | Outer end of R1/R8 | Reuse verified common parts; retain its actual fittings |
| Shared trailer bogie | Every joint between R1…R8 | Trailer running gear, selected suspension version |
| Joint cover/ring, if modelled | Once at a coach joint | Joint-wide pieces excluded from both body halves |

Do not assume the two powered applications are visually identical just because they have the same axle spacing. Body-mounted motors remain with their respective bodies. Flexible/transmission connections should not become rigid mesh bridges that prevent bogie yaw.

## Origin and wheelsets

Red X across, green +Y designated forward, blue +Z up. Bogie root origin: rail-level support/swivel datum `(0,0,0)`.

| Feature | Metres / local coordinates |
| --- | --- |
| Axle wheelbase | 3.000 m |
| Wheel tread diameter | 0.920 m, new wheel |
| Wheelset-01 origin | `(0,+1.500,0.460)` |
| Wheelset-02 origin | `(0,-1.500,0.460)` |
| Wheel rotation axis | Local red X |
| Track gauge | 1.435 m between rail inner faces |

Gauge is not the distance between wheel centres, wheel back-to-back or bogie side-frame width. Flanges extend below railhead; tread radius does not include flange depth. The wheel-only longitudinal span is 3.920 m. **Complete frame length, width and height are not verified**; do not use that span as a complete bogie envelope.

```text
tgv-sud-est-bogie-shared      # similar structure for powered versions
  frame
  suspension
  brakes
  wheelset-01
    axle-and-wheels
  wheelset-02
    axle-and-wheels
  reference-support
```

Wheelset geometry is centred on its own axle origin. Keep wheelsets independent for animation; their numbering is local to the component, not renumbered when the train reverses. Bake any modelling mirrors before export. Independent moving runtime node names/animation metadata are assigned during import; naming alone does not enable rotation.

For shared bogies, model the suspension and articulation ring at their actual heights above the rail-level reference. A marker does not imply the bearing is physically on the rails. Use one suspension era consistently: original spring equipment or the later pneumatic conversion described by ACTGV.

## Joint ownership and export

The intended runtime assembly creates a unique shared support and attaches one bogie to it. Both coach ends reference that support. Body-owned gangway halves remain with their bodies; joint-wide geometry is instantiated once. Keep these pieces separate to allow the bodies to yaw and pitch without stretching the bogie.

Export bogies independently, at an origin-centred rest pose, and use instances in the full reference formation. Supply the local axle coordinates and note which pieces move or remain body-mounted. Reuse dark metal/rubber roles and avoid excessive hidden geometry. Follow the [common material and export instructions](tgv-sud-est-sketchup-reference.md#materials-uvs-and-export).
