# 实施总结：修复 EffectNative 删除列表、UI 优先级暴露与 TriggerSpec 隐式事件匹配

`light` / `R1 Focused`，2026-12-22 用户批准实施。`EffectNativeSystem` 每轮清空 `_toDelete`，避免已销毁特效引用长期滞留；移除 `FrameHelper.SetPriority`，恢复 `ui-control` 规约要求的 API 边界；`TriggerSpecBuilder` 要求显式调用 `OnEvent<T>()` 或 `OnAnyEvent()`，否则 `Build()` 抛 `InvalidOperationException` 且不创建规则实体。新增 3 条回归（`EFFECT-native-delete-list-cleared`、`UI-frame-helper-no-priority`、`TRIGGER-builder-requires-event`），Release 重建与全量 SDK 回归 **226/226** 通过（`correctness` 105），`openspec validate fix-runtime-ui-p3 --strict` 通过。未启动 War3/WE，未创建 Git commit。
