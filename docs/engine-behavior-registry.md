# Behavior Registry and Sandbox

## Registries

```text
MfdPageRegistry          built-in MfdItem delegates (by stable row id)
MfdBindingCatalog        exported list of reusable built-in bindings/actions
MfdUserBindingFactory    user bindings/actions backed by hud-variables.json
MfdUserCommandRegistry   whitelisted built-in commands
StaticHudUnitFeature     user HudUnit documents
```

Page rows resolve in this order:

```text
built-in registry
→ user binding key
→ user action key
→ skipped
```

## User binding capabilities

```text
Toggle / Number / Enum / Text / ReadOnly
Expression       computed read value
Condition        enables the row only when true
Invert           Toggle displays and writes the inverse
```

## User action capabilities

```text
Set / Toggle / Increment / Reset
Expression       set variable from valueExpression
OpenPage         open a page by id (value)
Command          whitelisted built-in command
Condition        action only runs when true
```

Commands are limited to:

```text
open.customization
reload.config
```

Unknown commands are rejected by `HudPageDocument.Validate()` and by the runtime registry.

## Sandbox rules

```text
expressions: no loops, assignments, reflection, IO, or network
variables: identifier names only; no shadowing built-in telemetry/clock fields
paths: custom feature files must stay inside the data directory
commands: whitelist only
pages: unknown binding/action ids are skipped, invalid documents are rejected
```

The editor validates page documents with the catalog and variable-name set when those
files are present.

## Enemy boundary

User bindings/actions/expressions only see:

```text
user variables
clock variables
ownship telemetry (HudUnit expressions)
```

No enemy position, heading, target lock, contact list, or ESP data is available to any
user layer. See `docs/engine-boundary.md`.
