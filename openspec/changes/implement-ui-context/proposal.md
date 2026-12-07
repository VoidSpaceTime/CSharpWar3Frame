# 提案：UI 命中与根容器按 UIContext 隔离（A1 核心）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：`refactor-ui-godot-layout` 阶段 A1

## Why

UI 的命中表与根容器此前都是静态全局：一套进程只能有一套命中树，测试只能靠 `UIHitRegistry.Reset` 隔离，多套 UI / 多场景切换会互相污染。这是 A1（上下文实例化）的核心债务。

## What Changes

- 新增 `UIContext`：拥有命中表与根容器（`Root`），提供 `HitCount` / `Contains` 供外部观测。
- `UIComponent` 增加 `Context`，`AddChild` 时从父节点递归继承；切换上下文时从旧命中集移除。
- `UIComponent.SyncInteractive` / `Destroy`、`UILayout.Hit` / `AnyBlockingHit` / `SyncRegistry` 全部改为走控件所属上下文。
- `UIHitRegistry` 保留为默认上下文的静态门面（`Default`），现有调用与测试不变。
- `UIKit` 增加 `UIContext` 构造重载与 `Context` 属性；`Build` 把根容器写入上下文；只有默认上下文才更新 `UIInput.Root`。
- 回归 `UI-context-isolation`：两套 `UIKit` 使用不同上下文时命中表互不污染，默认上下文保持为空。

## Non-Goals

- 输入路由（capture/hover 派发）仍绑定默认 `UIInput`，per-context 输入路由留到 A1 后续。
- 布局引擎与 Theme 仍在 A2/B 阶段。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 新增 `UIContext`；`UIComponent/UIHitRegistry/UILayout/UIKit` 改为上下文感知 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条 UI 上下文隔离回归 |

## Capabilities

- Modified Capabilities：`ui-control` 增加命中与根容器的上下文隔离约束。

## 验收标准

1. 两套 `UIKit` 使用不同 `UIContext` 时命中表互不污染，默认上下文保持为空。
2. 现有 161 条回归全部通过（Debug/Release）。
3. `openspec validate implement-ui-context --strict` 通过。

## 风险与回滚

- 默认上下文路径行为不变；回滚删除 `UIContext` 与 `Context` 字段，恢复静态命中表即可。
