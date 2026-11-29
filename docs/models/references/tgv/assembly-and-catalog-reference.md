# TGV shared supports and compatible catalog — integration contract

This is the **planned assembly contract** for the new models. It supplements the [individual authoring guides](tgv-sud-est-sketchup-reference.md#individual-modelling-guides); it does not implement the runtime shared-support solver or compatibility filter.

## Separate vehicles, one connection graph

Each power car and coach remains independently selectable, removable and reorderable in the train editor. A complete train is not a single indivisible vehicle. A reusable assembly definition records the connections, unique support IDs and bogie instances.

Private supports belong to a vehicle. A shared support belongs to a joint and is referenced by both adjacent bodies. The joint owns exactly one bogie. On removal/reconnection, update that ownership once; do not leave orphaned bogies or count the shared bogie's mass twice. Joint positions and rigid body lengths must be solved consistently, rather than independently sampling each body's front and back at fixed arc distances.

## Two different interfaces

These are proposed game identifiers, **not existing imported node metadata or railway coupling standards**:

| Port | Allowed connection | Support ownership |
| --- | --- | --- |
| `tgv-pse-power-rake` on the power-car rear | `tgv-pse-end-outer` | Each vehicle keeps its private bogies |
| `tgv-pse-end-outer` on an end coach | `tgv-pse-power-rake` | Conventional separation between the two vehicles |
| `tgv-pse-articulated` on an end-coach inner end or either intermediate end | Same compatible articulation interface | Creates one shared support/bogie |

The nose coupling interface is a separate concern: mechanically coupling two complete sets should not allow an intermediate coach to attach directly to a power-car nose. Do not identify compatibility by livery, body filename, coach number, or gauge alone. A matching shared interface also needs a matching bogie/joint profile and reference convention.

For authoring, identify ports with the `reference-connector-*` names in each guide and deliver their coordinates in a note. The future importer will translate them into connection metadata. Physical coupling/bearing heights are separate from the rail-level plan markers.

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

The current add-to-rear UI has a definite attachment point. A future insert-between-cars action must test **both** neighbours; matching just the first port is insufficient. Removing a middle coach reconnects compatible neighbours and rebuilds the affected joint; otherwise the editor shows an incomplete assembly. Unplaced work-in-progress compositions must remain editable, rather than forcing the player to buy all ten vehicles at once.

## Mechanical compatibility versus historical formation

The reference formation is `M1–R1–R2–R3–R4–R5–R6–R7–R8–M2`. The [dimension guide](tgv-sud-est-sketchup-reference.md) gives its 200.190 m length and 13-bogie check. Mechanical connection rules need not force exactly eight coaches or one bar coach: historical formation can be a preset, while compatible custom compositions remain possible. Whether incomplete/shortened rakes may enter service is a gameplay validation decision separate from modelling.

For now, deliver independently origin-centred vehicle/bogie files plus a full reference assembly. Do not bake one coupled set into the catalog asset in anticipation of these rules.
