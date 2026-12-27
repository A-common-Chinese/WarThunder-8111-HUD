# Enemy Display Boundary

The 1.0 engine is meant to be a user-buildable HUD skeleton, but the enemy boundary is not
part of that customization surface.

## Never exposed to user documents

```text
enemy position
enemy heading / velocity
target lock / locked target
enemy ESP / marker positions
enemy identity or range data
```

These remain hardcoded inside the built-in game display path. They are not:

- `HudFields` expression fields
- `HudEvalContext` variables
- `HudUnit` data
- MFD user bindings or actions
- `hud-variables.json` values
- custom feature document inputs
- editor-editable properties

## What user documents may use

```text
ownship telemetry (IAS, TAS, altitude, vertical speed, AoA, G, heading, fuel, ...)
ownship status (gear, flaps, airbrake, warnings)
user variables
static text and layout primitives
```

`HudFields` contains only ownship telemetry and ownship capabilities. The custom feature and
custom unit renderers receive `TelemetrySnapshot`, not a contact/target list.

## Built-in friendly formation

Friendly formation markers are a built-in feature with a fixed contact input. The custom
feature document has no contact input and no way to request enemy contacts.

## Tests

`selftest` contains:

```text
boundary: enemy position/target fields are not expression fields
```

It verifies that enemy/contact/target names are absent from `HudFields` and the clock
variable set.

## Rule for future work

Any future user action, binding expression, feature loader, or plugin must keep this boundary.
If a new data source is added, it must be ownship-only unless the project explicitly
redefines the boundary.
