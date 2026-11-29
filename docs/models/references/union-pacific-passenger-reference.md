# Union Pacific streamlined passenger cars

Three separate, procedural standard-gauge catalog items accompany the coal-fired Big Boy:

| Catalog item | Length over couplers | Body length | Width | Height | Bogie centres |
| --- | --- | --- | --- | --- | --- |
| `up-streamlined-coach` | 25.908 m | 24.054 m | 3.048 m | 4.11 m | 18.1356 m |
| `up-dome-coach` | 25.908 m | 24.054 m | 3.048 m | 4.92 m | 18.1356 m |
| `up-streamlined-baggage` | 25.908 m | 24.054 m | 3.048 m | 4.11 m | 18.1356 m |

These are generic UP-inspired lightweight cars using a nominal 85-foot envelope,
not dimensionally exact replicas of individual fleet numbers. Masses (56, 68 and
48 tonnes respectively) and the 44.704 m/s equipment speed ceiling are gameplay
estimates. Bogies use a nominal 2.7432 m wheelbase and 0.9144 m wheel diameter.
The historic coal-fired Big Boy and this passenger formation are a sandbox
composition, not a claim that this was a regular historical passenger service.

The yellow sides, gray roof/skirt, red pinstripes and lettering are geometry and
shared semantic materials; no external texture is needed. Each car has its own
two independently posed bogies. The dome has side, end and roof glazing; the
baggage car has paired wide loading doors. They use the regular vehicle material
replacement and instancing systems.

Visual references from Union Pacific:

- [Columbine dome coach](https://www.up.com/cs/groups/public/documents/up_pdf_nativedocs/pdf_columbine.pdf): a 1955 ACF dome coach, used as the dome-layout reference.
- [Council Bluffs baggage car](https://www.up.com/cs/groups/public/documents/up_pdf_nativedocs/pdf_council_bluffs.pdf): baggage/display-car reference. Our model represents a generic baggage car rather than its modern recreation-car conversion.

Authoring sources are under `godot/tools/cars/`, with a separate entry point for
each car. To regenerate the packed assets, build the C# project and run
`tests/runner.tscn -- --suite=union-pacific-author` in Godot. Registration is
repeatable with `node scripts/register-union-pacific-passenger.mjs`.
Run `--suite=union-pacific` to check dimensions, independent bogies, instancing
and the Big Boy menu arrival/departure. A rendered run writes car and menu
previews to `godot/.godot/union-pacific-cars.png` and `union-pacific-menu.png`.
