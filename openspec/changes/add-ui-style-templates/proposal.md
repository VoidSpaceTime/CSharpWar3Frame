# 提案：补基础样式模板（文字/面板）

- 状态：已实施；SDK 与客户端均已验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：用户要求补齐 UI 样式模板

## Why

行为模板（TEXTAREA）已落地，但文字与面板样式仍在代码里逐项设置。补一组最小样式模板，让同类控件有统一默认外观，同时保持代码覆盖能力。

## What Changes

- `War3Frame.fdf` 增加：
  - `WF_TEXT`（白字、固定字号、阴影）
  - `WF_TEXT_SMALL`（弱化色）
  - `WF_TEXT_TITLE`（金色标题）
  - `WF_PANEL`（控制台风格底板）
- `UILoader` 增加对应模板名常量。
- `UIText` 与 `UIFrame` 构造函数增加可选 `template` 参数：传入时用 `CreateByTag` 按模板创建，否则保持原有 `CreateText/CreateBackdrop` 路径。
- 回归 `UI-style-template-creation`：常量存在；非原生环境用模板创建不产生句柄。

## Non-Goals

- 不做三态按钮模板（按钮状态仍由代码/贴图实现）。
- 不改变已有控件的默认创建路径（不传模板即旧行为）。

## Impact

| 区域 | 影响 |
|---|---|
| `FrameBuild/` | FDF 增加 4 个样式模板 |
| `War3Frame/` | `UILoader` 常量；`UIText`/`UIFrame` 可选模板参数 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`ui-control` 增加基础样式模板与按模板创建。

## 验收标准

1. SDK：模板常量存在；非原生创建不产生句柄。
2. 全量 170/170。
3. 客户端：`LoadToc` 成功、`WF_TEXT`/`WF_PANEL` 句柄非 0（待探针）。

## 风险与回滚

- FDF 语法或底板纹理在 1.27 不兼容会导致模板创建失败（句柄 0），不影响旧路径；探针确认后再用于业务 UI。回滚删除模板与可选参数即可。
