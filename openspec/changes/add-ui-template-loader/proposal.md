# 提案：最小 UI 模板集与多行文本区（行为优先）

- 状态：已实施并通过 SDK 验证（原生行为待客户端探针）
- 等级：`light`；复盘：`R0 Direct`
- 来源：UI 重构阶段 C，用户选择"最小模板 + 代码实现大部分需求"

## Why

War3 原生 UI 流程是"FDF 定义模板 → LoadToc → 代码按模板创建"。现有控件绕过模板层，代码无法实现多行文本的换行、内建滚动条与裁剪。按行为优先原则，只为代码做不到的部分引入模板，其余继续用代码。

同时删除仓库内未使用的 xlik FDF/TOC，避免直接分发第三方资产。

## What Changes

- 新增最小模板集 `FrameBuild/Template/lni/assets/UI/War3Frame.fdf` + `.toc`：只定义 `WF_TEXTAREA` 与其滚动条（继承 `BattleNetScrollBarTemplate`）。
- 删除 `UI/xlik.fdf`、`UI/xlik.toc`（代码无引用）。
- 新增 `UILoader`：`NativeReady` 后加载 `UI\War3Frame.toc`，重复调用幂等，非原生环境跳过，失败只告警。
- `War3Init` 在原生就绪后调用 `UILoader.LoadTemplates()`。
- 新增 `UITextArea`：按 `WF_TEXTAREA` 模板创建，换行/裁剪/滚动条交给原生帧。
- `ScrollContainer` 支持 `AttachTextArea`：托管时文本区填满容器，手动偏移禁用。
- 回归 `UI-textarea-template`：非原生环境跳过加载；托管文本区填满容器且不产生手动滚动。

## Non-Goals

- 不做完整样式模板套件（WF_TEXT/WF_BACKDROP/WF_BUTTON 等留到业务 UI 开工时）。
- 不做 TEXTAREA 的实际裁剪/滚动交互验证（需客户端探针）。

## Impact

| 区域 | 影响 |
|---|---|
| `FrameBuild/` | 模板资产替换：xlik → War3Frame 最小集 |
| `War3Frame/` | 新增 `UILoader`、`UITextArea`；`ScrollContainer` 增加托管模式；`War3Init` 加载模板 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`ui-control` 增加最小模板加载与多行文本区。

## 验收标准

1. 非原生环境不加载模板且不报错。
2. 托管 TEXTAREA 时填满容器、`MaxScroll=0`。
3. 全量回归 169/169；`openspec validate add-ui-template-loader --strict` 通过。

## 风险与回滚

- FDF 依赖 `BattleNetTemplates.fdf` 与 1.27 客户端解析能力，需客户端验证；加载失败时控件退回默认模板。回滚恢复 xlik 资产或删除模板引用即可。
