# User Variables and MFD Bindings

This is the first layer that lets a user assemble interactive HUD behaviour without new C# code.

## Files

```text
<data>\hud-variables.json   user state
<data>\mfd-pages.json       MFD page rows + bindings + actions
<data>\hud-units.json       custom HUD units that read variables
```

## Variables

```json
{
  "schemaVersion": 1,
  "variables": {
    "myGain": { "type": "number", "value": "2.5" },
    "showExtra": { "type": "bool", "value": "true" }
  }
}
```

Types: `number`, `bool`, `text`, `color`.

Names must be identifiers and must not shadow a built-in telemetry field or clock variable.

Editor: `变量 → 数据变量`（统一变量页；可编辑名称/类型/值/备注）。

备注是**纯本机个人备注**，不会写入 `hud-variables.json`、也不会随 `.wthudpkg`/布局包分发；所有变量备注（数据变量、状态机输出、总线控件）统一存于 `hud-bus-remarks.json`。`mfd-pages.json.remarks` 里的既有说明只作为数据变量备注的初始显示值。

## MFD bindings

A page row can bind to a variable:

```json
{
  "id": "user.toggle",
  "labelKey": "row.userToggle",
  "labelText": "Extra panel",
  "kind": "Toggle",
  "bindingKey": "user.flag"
}
```

with:

```json
{
  "bindings": [
    { "key": "user.flag", "variable": "showExtra", "kind": "Toggle" }
  ]
}
```

Supported binding kinds: `Toggle`, `Number`, `Enum`, `Text`.

## MFD actions

```json
{
  "actions": [
    { "key": "user.inc", "variable": "count", "kind": "Increment", "value": "1" }
  ]
}
```

Supported action kinds: `Toggle`, `Set`, `Increment`, `Reset`.

Editor: `设置/引擎 → MFD 页面… → 绑定/动作…`. Bindings and actions are validated with
the same page validation as other rows.

## Reading variables from HudUnits

Expressions can read user variables directly:

```json
{
  "id": "custom.readout",
  "primitive": "Text",
  "text": "--",
  "data": {
    "textExpression": "myGain * 2",
    "visibleExpression": "showExtra"
  }
}
```

The overlay merges `hud-variables.json` into the expression context on frames that need
evaluation. A value written by an MFD Toggle/Number is visible to the HUD on the next frame.

## Editor flow

```text
引擎 → 变量…               define variables
引擎 → MFD 页面…            create a page, 新增行…, bind row to a user binding
MFD 页面… → 绑定/动作…      define bindings/actions
引擎 → HUD 单元…            create a unit using the variable expression
引擎 → 引擎功能…            enable custom units
```

## Safety and compatibility

- No built-in telemetry/clock name may be shadowed.
- The store is data only; it cannot execute code.
- `hud-variables.json` is optional; absent means no user variables.
- Existing HUD/MFD output is unchanged when these files are absent.
- Enemy position/target data is still not part of this layer.


## Expression/condition/invert extensions

Bindings may also use:

```json
{
  "key": "user.inv",
  "variable": "showExtra",
  "kind": "Toggle",
  "invert": true,
  "condition": "count >= 3"
}
```

Actions may use:

```json
{
  "key": "user.set",
  "variable": "count",
  "kind": "Set",
  "valueExpression": "count + 2",
  "condition": "count < 10"
}
```

Additional action kinds:

```text
Expression   set variable from valueExpression
OpenPage     open a page by id (value)
Command      whitelist: open.customization | reload.config
```

Read-only bindings:

```json
{
  "key": "user.read",
  "kind": "ReadOnly",
  "expression": "count * 2"
}
```

Editor: `MFD 页面… → 绑定/动作…` exposes these fields.
