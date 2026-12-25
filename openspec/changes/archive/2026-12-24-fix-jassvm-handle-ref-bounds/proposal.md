# 提案：JassVM Handle 引用查询边界与 Fastcall 空指针保护

## 元信息

- **Change ID**：`fix-jassvm-handle-ref-bounds`
- **提案等级**：`light`
- **复盘强度**：`R1 Focused`
- **状态**：已实施并验证（2026-12-24 用户批准继续处理 backlog）
- **日期**：2026-12-24
- **来源**：`fix-handle-ref-fastcall` 复核 P3 #3/#8/#9

## Why

- `JassVM.GetHandleReference` 当前用 `int h = (int)handle - 0x100000; if (h <= 0)` 判断，会拒绝合法索引 0（handle `0x100000`），且没有 `RealJassVM == 0` 保护；上界判断和负 handle 处理不够严格。
- `SetHandleReference` 只检查 `handleContext`，未检查目标函数指针；任一为空时不应调用 fastcall 转移桩。
- 公开 `War3.GetHandleReference` 注释未明确无效/越界 handle 返回 0、无副作用在主线程使用。

## What Changes

1. `JassVM.GetHandleReference`：先校验 `RealJassVM`、handle 下界与索引上界（`h >= (uint)size` 返回 0），正确允许索引 0。
2. `JassVM.SetHandleReference`：`RealJassVM == 0`、目标函数指针为 0 或 `handleContext == 0` 时直接跳过，不调用 fastcall。
3. 补充 `War3.GetHandleReference` 注释契约。
4. 扩展 `HandleRefFastcallRegression`：验证索引 0、上界、负/零 handle、空 VM、空目标指针不调用转移桩。

## Capabilities

### Modified Capabilities

- `jassvm-native-call`：Handle 引用查询边界与空指针保护契约。

## Impact

- `War3Frame/`：`Library/JassVM/JassVM.cs`。
- `Projects/Regression/`：`HandleRefFastcallRegression.cs`。
- 其他区域不受影响。

## 验收标准

1. `GetHandleReference(0x100000)` 返回索引 0 引用数；`>= 0x100000 + size`、负值、0 和空 VM 返回 0 且不崩溃。
2. `SetHandleReference` 在目标指针或 handleContext 为 0 时不调用转移桩。
3. x86/non-x86 回归与全量 SDK 回归通过，`openspec validate fix-jassvm-handle-ref-bounds --strict` 通过。
