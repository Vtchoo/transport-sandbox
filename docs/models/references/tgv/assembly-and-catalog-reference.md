# TGV shared supports and compatible catalog — integration contract

This is the assembly contract for the new models. The initial native implementation is described below. It supplements the [individual authoring guides](tgv-sud-est-sketchup-reference.md#individual-modelling-guides); historical formation presets and intermediate/bar asset importers remain separate work.

## Separate vehicles, one connection graph

Each power car and coach remains independently selectable, removable and reorderable in the train editor. A complete train is not a single indivisible vehicle. A reusable assembly definition records the connections, unique support IDs and bogie instances.

Private supports belong to a vehicle. A shared support belongs to a joint and is referenced by both adjacent bodies. The joint owns exactly one bogie. On removal/reconnection, update that ownership once; do not leave orphaned bogies or count the shared bogie's mass twice. Joint positions and rigid body lengths must be solved consistently, rather than independently sampling each body's front and back at fixed arc distances.

## Two different interfaces

These are game authoring interfaces, not railway coupling standards. See the native subset below for the current shared interface names:

| Port | Allowed connection | Support ownership |
| --- | --- | --- |
| `tgv-pse-power-rake` on the power-car rear | `tgv-pse-end-outer` | Each vehicle keeps its private bogies |
| `tgv-pse-end-outer` on an end coach | `tgv-pse-power-rake` | Conventional separation between the two vehicles |
| `tgv-pse-articulated` on an end-coach inner end or either intermediate end | Same compatible articulation interface | Creates one shared support/bogie |

The nose coupling interface is a separate concern: mechanically coupling two complete sets should not allow an intermediate coach to attach directly to a power-car nose. Do not identify compatibility by livery, body filename, coach number, or gauge alone. A matching shared interface also needs a matching bogie/joint profile and reference convention.

For authoring, identify ports with the `reference-connector-*` names in each guide and deliver their coordinates in a note. Importers translate these authoring datums into connection metadata. Physical coupling/bearing heights are separate from the rail-level plan markers.

## Catalog behaviour in the train editor

The existing native catalog already filters through `TrainEditor.Allows` for the frontmost editor's train. Extend that common predicate with connection rules, and reuse the same validation for adding, drag/drop, flipping and reordering; hiding a catalog entry alone is not enforcement.

For an append operation, inspect the train's **exposed attachment port**, not just whether a compatible vehicle exists somewhere in its consist:

| Exposed end | Compatible entries to show |
| --- | --- |
| No current train | Starting entries, including a TGV power car |
| Power-car rear / rake port | End-coach variants with outer end toward that power car |
| End-coach inner articulation | Intermediate/bar coaches, or a closing end coach with inner end toward the rake |
| Intermediate-coach articulation | Intermediate/bar coaches, or a closing end coach |
| Closing end-coach outer end | A closing power car, rear toward the coach and nose outward |

If an entry can connect in only one orientation, offer/place that orientation. If both are valid, retain the user's chosen orientation. R1/R8 historical variants should be identifiable without making visual class/livery differences a mechanical incompatibility.

The current add-to-rear UI has a definite attachment point. Insertion and reordering test **both** neighbours; matching just the first port is insufficient. Removing a middle coach reconnects compatible neighbours and rebuilds the affected joint; otherwise the editor shows an incomplete assembly. Unplaced work-in-progress compositions must remain editable, rather than forcing the player to buy all ten vehicles at once.

## Mechanical compatibility versus historical formation

The reference formation is `M1–R1–R2–R3–R4–R5–R6–R7–R8–M2`. The [dimension guide](tgv-sud-est-sketchup-reference.md) gives its 200.190 m length and 13-bogie check. Mechanical connection rules need not force exactly eight coaches or one bar coach: historical formation can be a preset, while compatible custom compositions remain possible. Whether incomplete/shortened rakes may enter service is a gameplay validation decision separate from modelling.

For now, deliver independently origin-centred vehicle/bogie files plus a full reference assembly. Do not bake one coupled set into the catalog asset in anticipation of these rules.


## Implemented native subset

`VehicleDefinition.connections` now describes front/rear interface types, `sharedBogie` and additional `gap` in metres. Untagged vehicles retain conventional couplers and their 0.12 m gap. Both sides of a connection must agree. A shared support requires zero added gap and explicit body support stations.

The imported TGV power car rear and end-coach outer end use `tgv-pse-power-rake`, gap zero. End-coach inner ends use `tgv-pse-articulated`, shared bogie, gap zero. Future intermediate definitions can use the shared interface at both ends. The older procedural vehicles keep their original definitions.

`TrainConnections` drives length/offset layout, compatible insertion, orientation, edit validation and shared support poses. It anchors each articulated chain's leading support and solves the trailing support along the route at the body's fixed support distance; the exact same support sample is passed to the next body. Shared bogie visibility has one owner and is preserved by instancing/interpolation. Catalog filtering, draft viewports, placement, train merging and movement use these rules. Invalid reorder/flip/removal operations fail before modifying the consist.

`tests/runner.tscn -- --suite=tgv-coach` checks imported paint, end-coach datums, editing, rigid support distances on a curve, shared joint positions, native placement and duplicate-free instancing. Synthetic intermediate metadata verifies 200.190 m and 13 bogies for a full set; it does not add a new intermediate model to the catalog.
