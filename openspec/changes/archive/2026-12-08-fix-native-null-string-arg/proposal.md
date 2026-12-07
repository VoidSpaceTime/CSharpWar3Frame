# 提案：原生调用拒绝 null 字符串参数

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：原生模块梳理 N1

## Why

`War3.CallNative` 的 `switch (args[i])` 中 `case string v` 不匹配 null；null 会落到 `default` 分支，执行 `args[i].GetType()` 时抛 `NullReferenceException`。调用方拿不到"哪个参数错了"的信息，栈也指向转换逻辑而不是调用点。

## What Changes

- `CallNative` 与 `CallNative<T>` 在参数循环开头检查 null，抛 `ArgumentException`（带参数序号）。
- 回归 `N1-native-null-string`：传 null 字符串抛 `ArgumentException`，不是 NRE。

## Non-Goals

- 不校验原生句柄是否为 0（N2）。
- 不改 `EffectNativeSystem` 句柄写回顺序（N3，客户端相关）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `Native.cs` 两个调用入口增加 null 参数检查 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`jassvm-native-call` 增加 null 参数拒绝语义。

## 验收标准

1. 先红：旧代码抛 NRE。
2. 修复后抛 `ArgumentException`；`correctness` 68/68；全量 171/171。
3. `openspec validate fix-native-null-string-arg --strict` 通过。

## 风险与回滚

- 只影响传入 null 的调用；合法参数路径不变。回滚删除两处检查即可。
