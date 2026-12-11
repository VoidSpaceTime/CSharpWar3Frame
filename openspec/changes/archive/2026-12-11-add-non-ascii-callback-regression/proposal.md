# 提案：补充非 ASCII 构建目录的 callback 回归

- 状态：已实施
- 等级：`fast`（`skip_specs: true`，仅测试补充）
- 来源：`complete-p3-build-hardening` 的 ANSI 路径缓解

## Why

`NativePath.Shorten` 已有单元级回归，但没有覆盖 `Run.ProcessCallback` 在真实含中文构建目录下写出的 `ModulePath` 是否可解析回存在的目录。

## What Changes

- `BuildRegression` 新增 `build/callback-uses-loadable-non-ascii-path`：
  - 设置含中文的 `BuildDstPath`；
  - 通过反射调用 `ProcessCallback`；
  - 读取生成的 callback，解析 `ModulePath` 并还原转义；
  - 断言目录真实存在。

## Non-Goals

- 不启动 War3 客户端。
- 不修改 `NativePath` 或 callback 生成逻辑。

## Impact

| 区域 | 影响 |
|---|---|
| `Projects/Regression/` | `build` 组新增 1 条回归 |
| `War3Frame/`、`War3Frame.Generator/`、`FrameBuild/` | 不受影响 |

## 验收标准

1. `build` 组 23/23。
2. Debug/Release 全量 191/191。
3. `openspec validate add-non-ascii-callback-regression --strict` 通过。
