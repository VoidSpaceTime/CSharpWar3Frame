# 提案：UI 布局刷新只处理脏状态（A2 第一片）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：`refactor-ui-godot-layout` 阶段 A2

## Why

`FlushLayout` 以前每次输入都会 `Collect` 全树并 `Project` 所有已解析控件；即使几何与可见性完全没变，鼠标移动也会付出 O(N) 遍历与原生投影。这是 A2 布局内核首先要解掉的成本问题，也是替换全树遍历的前置。

## What Changes

- `UIContext` 增加 `LayoutDirty` 与 `LayoutResolveCount`（诊断计数）。
- `UIComponent.MarkDirty`、`AddChild`、`Destroy`、`UIKit.Build`、`UILayout.MarkResize` 都标记上下文脏。
- `UILayout.ResolveDirty` 在上下文不脏时直接返回；`FlushLayout` 不脏时跳过解析与投影。
- 回归 `UI-layout-dirty-flush`：首次刷新解析一次；无变化时再次刷新不增加计数；几何变化只解析一次。

## Non-Goals

- 本片只做"是否执行"的门禁；`Collect` 仍是全树遍历，改为脏节点队列在 A2 后续。
- 不引入 `ILayout` / min size / size flags（A2 后续）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `UIContext` 增加布局脏标记；`UIComponent/UILayout/UIKit` 标记与门禁 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条布局门禁回归 |

## Capabilities

- Modified Capabilities：`ui-control` 增加"无脏状态不重复解析/投影"。

## 验收标准

1. 首次刷新解析一次；无变化重复刷新不增加计数；几何变化只增加一次。
2. `correctness` 60/60；Debug/Release 全量 163/163。
3. `openspec validate add-ui-layout-dirty --strict` 通过。

## 风险与回滚

- 若某处修改几何却未走 `MarkDirty`/`AddChild`/`MarkResize`，会表现为布局不更新；现有 API 入口已覆盖，后续新增入口必须标脏。回滚恢复无条件解析即可。
