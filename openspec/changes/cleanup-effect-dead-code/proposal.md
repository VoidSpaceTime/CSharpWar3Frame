# 提案：清理效果层死代码与澄清 SetPosition 语义

- 状态：已实施并通过 SDK 验证
- 等级：`fast`（无行为契约变化，归档用 `--skip-specs`）
- 来源：效果管线梳理 E4、E5

## Why

- `EffectHelper.GetAttachPointString` 是私有方法且无调用方；`EffectNativeSystem` 内另有一份同名实现，两份重复。
- `EffectHelper.SetPosition` 对 `EffectType.Attach` 特效无效：`EffectRuntimeSystem` 每轮用附着目标位置覆盖 Position，但文档没有说明，调用方会误以为能改位置。

## What Changes

- 删除 `EffectHelper.GetAttachPointString`（保留 `EffectNativeSystem` 内实际使用的那份）。
- `SetPosition` 的文档补充：Attach 特效由 `EffectRuntimeSystem` 跟随目标，本方法对其无效。

## Non-Goals

- 不改变 Attach 特效跟随目标的运行时行为。
- 不处理弹道模型/视觉（E2）与 `EffectNativeSystem` 句柄丢失（E3）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 删除 1 个未使用私有方法；补充 1 处文档 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | 不受影响 |

## 验收标准

1. 构建 0 error。
2. Debug/Release 全量回归全过。
3. 全仓无 `EffectHelper.GetAttachPointString` 引用残留。

## 风险与回滚

- 纯清理与文档，回滚即恢复方法。
