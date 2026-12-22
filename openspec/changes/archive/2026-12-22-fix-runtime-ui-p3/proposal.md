# 提案：修复 EffectNative 删除列表、UI 优先级暴露与 TriggerSpec 隐式事件匹配

## 元信息

- **Change ID**：`fix-runtime-ui-p3`
- **提案等级**：`light`
- **复盘强度**：`R1 Focused`
- **状态**：已批准实施（2026-12-22 用户同意）
- **日期**：2026-12-22

## Why

2026-11-01 审查 backlog 复核后，以下三项仍然存在于当前代码：

1. `EffectNativeSystem` 的 `_toDelete` 在每个 `OnUpdate` 开头没有清空；删除过的特效实体引用会永久留在列表里，列表随销毁特效数量持续增长。同一实体若被重复加入还会重复处理。
2. `FrameHelper.SetPriority` 仍公开暴露并调用 `DzFrameSetPriority`，与 `ui-control` 规约「系统 SHALL NOT 暴露 FrameSetPriority」冲突；仓库内已无调用方。
3. `TriggerSpecBuilder.Build()` 默认 `eventTypeId = 0`，未调用 `OnEvent<T>()` 或 `OnAnyEvent()` 时会静默注册成全局规则，与显式 API `OnAnyEvent()` 的设计矛盾，也容易让遗漏事件类型的规则匹配所有事件。

## What Changes

1. `EffectNativeSystem.OnUpdate` 开头清空 `_toDelete`，保留现有「循环外统一删除」路径。
2. 移除 `FrameHelper.SetPriority` 公开方法，恢复 `ui-control` 规约要求的 API 边界。
3. `TriggerSpecBuilder` 记录是否显式调用过 `OnEvent<T>()` 或 `OnAnyEvent()`；`Build()` 在两者都未调用时抛 `InvalidOperationException`，不返回隐式全局规则。
4. 增加运行时/生成结果回归，确认三项行为。

## Capabilities

### Modified Capabilities

- `trigger-engine`：Builder 规则必须显式声明事件类型或 `OnAnyEvent()`，否则注册前失败。

### 不修改的规约

- `ui-control` 已要求不暴露 `FrameSetPriority`，本次是让实现回到规约，不新增 delta。

## Impact

- `War3Frame/`：`Src/Systems/Native/EffectNativeSystem.cs`、`Src/Core/UI/FrameHelper.cs`、`Src/Helpers/Trigger/TriggerSpecBuilder.cs`。
- `Projects/Regression/`：增加 EffectNative 列表清理、FrameHelper API 边界、TriggerSpecBuilder 显式事件选择回归。
- `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/`、`FastMDX/`、`ModelFormat/`、`Vendor/`：不受影响。

## 风险

- 移除 `FrameHelper.SetPriority` 是公开 API 变更；仓库内无调用方，按 `ui-control` 规约执行。若外部项目仍调用，将需要改用 UI 组件的 `ZIndex`。
- `TriggerSpecBuilder` 未显式声明事件类型时改为抛异常；仓库内所有现有规则都已显式调用 `OnEvent<T>()`。

## 验收标准

1. `EffectNativeSystem` 连续多轮处理无效/销毁特效后，`_toDelete` 不保留历史实体引用。
2. `FrameHelper` 不再有公开 `SetPriority` 方法。
3. 未调用 `OnEvent<T>()`/`OnAnyEvent()` 的 Builder 在 `Build()`/`Register` 时失败且不创建规则实体；显式 `OnAnyEvent()` 仍可注册全局规则。
4. Release 重建与全量 SDK 回归通过，`openspec validate fix-runtime-ui-p3 --strict` 通过。
