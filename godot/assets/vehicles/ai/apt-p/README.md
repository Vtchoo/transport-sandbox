# Class 370 APT-P

Procedural native assets authored by `godot/tools/AptPModels.cs`, registered by
`scripts/register-godot-apt-p.mjs`. All seven entries remain available regardless
of **Use AI modelled vehicles**, because no human-made APT-P equivalent exists.
They remain separate train-editor vehicles, with compatible ends filtered by the
existing catalog rules. Driving trailers have passenger capacity but no traction;
only the non-driving motor cars provide traction. Temporary electric sounds reuse
the existing TGV profile.

The refined body has a longer full-height cab and a shorter, wider rounded face,
with curved roof sections and smooth shell normals. Glazing and seals follow the
faceted shell surface, including rounded side panes and passenger windows. Paint
is calibrated for the native lighting. Equipment grilles, lower-body ventilation,
nose intakes, brake links, dampers and suspension coils are baked into the models.
The driving trailer remains below the existing 18,000-triangle budget. Native
review captures cover the front and both sides as well as the three-quarter view.

## Reference assembly

`formation.json` records the 14-car formation:

```text
DTS - TS - TRSB - TU - TF - TBF - M | M - TBF - TF - TU - TRSB - TS - DTS
                                   reversed vehicles on the right ---->
```

Add the first seven vehicles in that order, then the same types in reverse order.
The train editor automatically chooses compatible orientations. The formation is
293.880 m, carries 534 passengers and has eighteen visible two-axle bogies:
seven for each six-trailer rake and two for each motor car. Shared joints render
one bogie, including one set of animated wheels. The first build uses both
pantographs raised; electrical interconnection and pantograph selection are not
simulated.

| Type | Length (m) | Empty mass (kg) | Passenger capacity |
| --- | ---: | ---: | ---: |
| DTS | 21.44 | 33,700 | 52 |
| TS | 21.00 | 24,000 | 72 |
| TRSB | 21.00 | 26,750 | 28 |
| TU | 21.00 | 24,150 | 43 |
| TF | 21.00 | 24,300 | 47 |
| TBF | 21.10 | 31,900 | 25 |
| M | 20.40 | 67,500 | 0 |

The vehicle register maintained by R. G. Latham provides these lengths, masses
and seating figures: [APT-P vehicle specifications](https://apt-p.com/APTPVehicleSpec.htm).
The prototype rake order and seating are also documented in the
[British Rail November 1981 press release](https://www.apt-p.com/PR198111.htm).
This first game version uses its 2.984 MW continuous output per motor car and
250 km/h design speed, rather than the lower experimental passenger-service limit.
The 165 kN starting effort is a gameplay adhesion estimate, not a claimed test figure.

The 2.72 m width and 3.515 m body roof are working model envelopes. Suspension
details, exact wheelbase variants, glazing, doors and equipment locations are
simplified. Authoring support stations (front/rear, metres) are DTS +6.68/-10.72,
intermediate +10.50/-10.50, TBF +10.55/-6.85 and motor +6.50/-6.50. These are the
game's current support contract, not a substitute for checked engineering drawings.
The first and last passenger vehicles retain one private bogie and one shared
joint; motor cars retain two private bogies. No complete-set mesh is used.

## Reusable body tilt

`VehicleDefinition.tilt` is independent of APT vehicle IDs:

```json
{
  "maxAngleRadians": 0.15707963267948966,
  "rateRadiansPerSecond": 0.08726646259971647,
  "pivotHeight": 1.8,
  "compensation": 1,
  "stabilizedParts": [
    { "node": "motion_pantograph", "position": [0, 3.51, -4.5] }
  ]
}
```

Lengths are metres, speed is m/s, angles are radians. The optional stabilized
parts are positioned in the untilted body frame. The `motion_` prefix keeps them
separate from the instanced body template. No model-specific ID checks are used.
For APT-P this keeps the collector centred and upright as the body rolls.
Its compensating linkage is represented by the independent collector transform;
there is no procedural hydraulic linkage simulation.

`VehicleTilt` previews signed horizontal curvature along each vehicle's selected
route and computes equilibrium lean from speed squared / radius / gravity.
A bounded backward pass starts the transition half an actuator slew-time early,
so an S-bend approaches level near the curvature inflection instead of retaining
the previous bend's lean. For the APT configuration the horizon is 1.8 seconds;
its spatial distance follows speed. The physical 5-degree/s rate remains enforced.
Forward and reverse travel use the vehicle's own orientation. Preview stops at
undecided junctions and track ends and neither chooses paths nor changes route
history, random state or reservations. It uses at most 33 stack-allocated targets
and no per-sample delegates. This is a visual suspension model, not a reproduction
of the historical hydraulic servo. The 9-degree maximum and 5-degree/s response
come from the [British Rail December 1976 technical description](https://apt-p.com/PR19761213.htm).
The 1.8 m pivot is a working authoring estimate. Bogies, shared joints, route
sampling and collision footprints retain their rail-aligned poses. Existing
curve-speed limits are unchanged; this implementation does not yet grant a
tilting-train speed bonus.

Roll is simulated at fixed ticks, interpolated for rendering, retained through
origin rebasing, and saved alongside asymmetric body origins and shared-bogie
visibility. Older saved poses default to level roll. Vehicles without tilt
metadata retain their existing transforms.

## Rebuild and validate

```text
node scripts/register-godot-apt-p.mjs
dotnet build "godot/Transport Sandbox.csproj" --no-restore
Godot --headless --path godot tests/runner.tscn -- --suite=apt-p-author
Godot --headless --path godot --editor --import
Godot --headless --path godot tests/runner.tscn -- --suite=apt-p
```

`tilt` checks predictive curve entries, S-bends, reverse-facing vehicles, actuator
limits and read-only itinerary preview. Those checks are also included in `apt-p`.
`apt-p` checks formation compatibility, dimensions, traction, capacities, unique
bogies/wheelsets, turn direction for reversed vehicles, rate limiting, compensated
pantographs, interpolation, production movement and save/origin behaviour.
Running that suite with a graphics renderer also produces
`godot/.godot/apt-p-review.png` for visual review. The meshes and lettering are
baked assets; geometry construction does not run during normal gameplay.
