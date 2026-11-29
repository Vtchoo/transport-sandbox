# Godot exhaust outlets

Vehicle catalog entries use an optional `exhausts` array. Each outlet accepts:

```json
{
  "position": [0, 4.5, 3.2],
  "kind": "steam",
  "idleRate": 2.2,
  "direction": [0, 1, 0],
  "launchSpeed": 4.5
}
```

Position is in body-local metres; X is across, Y up and +Z forward. Direction is
a body-local vector, normalized by the emitter and rotated with the locomotive
when posed on track. Omit it for upward exhaust. For locomotive/tender items,
positions retain the catalog's whole-item coordinates, while direction follows
the engine body. Invalid or zero direction falls back to up.

`launchSpeed` is the idle exit speed in metres per second. The default is 4.5 m/s
for steam and the existing 1 m/s for diesel. Effort adds up to 6 m/s for steam
or 1.8 m/s for diesel, with slight random variation. Particles retain their
initial momentum and gradually slow into wind and buoyant rise.

Steam idle emission is six times the configured nominal `idleRate`, producing a
continuous dense plume even when stopped. Omit it for a nominal 2.2 (steam) or
1.2 (diesel); zero suppresses idle emissions. Multiple outlets are supported.
The same emitter and settings apply to gameplay and the menu.

Implementation: `godot/scripts/MenuSmoke.cs`, catalog parsing in
`VehicleCatalog.cs`, body-to-world transformation in `PosedVehicleVisual.cs`.
Run the native `exhaust` test suite to check launch momentum and orientation.
