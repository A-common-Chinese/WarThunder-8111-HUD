# Engine Animation

`HudUnit.AnimationId` resolves through the shared animation presets:

```text
blink-slow / blink-fast / warning-flash
pulse-soft / pulse-alert / dial-pulse
breathe / slide-in
```

Presets come from `HudAnimationPresets`, so the editor, custom modules and engine units
share one animation vocabulary.

## Behavior

- `blink`/`pulse`: modulate primitive alpha between `min` and `max`.
- Keyframes: interpolate `x`, `y`, `scale`, `opacity` and loop by duration.
- `condition`: expression evaluated with the presentation `HudEvalContext`; false hides the
  unit's primitives.
- Offset x/y are in degrees and converted with `PxPerDeg`.
- Scale is applied around the unit's primitive bounds; width, radius and font size scale too.
- Animation is applied per unit to that unit's own primitives; `Group` children animate
  independently.

`HudPresentationContext.AnimationTimeSeconds` can pin time for deterministic tests; when
null the runtime uses `Environment.TickCount64`.

## Example

```json
{
  "id": "custom.blink",
  "primitive": "Text",
  "text": "WARNING",
  "animationId": "blink-slow"
}
```

Editor: `引擎 → HUD 单元… → 编辑选中… → AnimationId`.

## Safety

Animation is a pure presentation transform. It cannot read enemy positions and has no
side effects or code execution.
