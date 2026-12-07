# 提案：UI 按 Godot 语义子集重构（增量）

- 状态：待批准（仅设计；A0 已由 `fix-ui-layer-hosts` 单独完成）
- 等级：`architecture`；复盘：`R3`（上线前完整五路）
- 来源：UI 模块盘点与用户决定（语义子集、允许原生探针、业务面板暂不做）

## Why

现有 UI 是 xlik 结构的直接移植：树、锚点、命中、输入、原生投影已经跑通，但缺 Godot Control 的布局与交互能力，并且有几处结构性债务：

- 布局是全树遍历 + 全量投影（每次输入 O(N)）。
- `Interactive` 与 `MouseFilter` 双源，运行期改动不同步。
- 静态全局状态（命中表/输入/同步桥）限制多实例与测试隔离。
- 无 min size / size flags / expand / theme / scroll / focus。
- 层级依赖创建序（A0 已用层容器收敛）。

重写会把这些已跑通的路径全部回归一遍，收益只是命名整洁；因此采用**保留树/输入/投影、替换布局内核、补能力**的增量方案。

## What Changes

| 阶段 | 内容 |
|---|---|
| A1 | 引入 `UIContext` 实例：宿主根、命中表、输入路由、布局引擎、主题从静态迁入；保留静态门面转调默认 context |
| A2 | 布局内核：`ILayout`（Anchor/Box/Center/Margin）、min size、size flags、expand；脏节点上行 + 根级队列，替换全树 Collect |
| B | `Theme`（字体/颜色/纹理/边距）+ adaptive（`DzGetClientWidth/Height` + resize） |
| C | `ScrollContainer` 与裁剪探针（客户端验证）+ 鼠标 focus（`DzGetMouseFocus`）；键盘导航仍 opt-in |
| — | 业务面板（背包/技能栏/属性）不在本变更范围 |

## Non-Goals

- 不实现自绘、IME/文本输入、手柄导航、跨控件自定义绘制。
- 不暴露 `FrameSetPriority`；动态置顶需单独提案与客户端验证。
- 不改 `ui-control` 的"控件不是 ECS 实体"约束。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `UIContext`、`LayoutEngine`、`Theme`、容器基类重写；`FrameHelper` 收敛为投影层 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | 布局纯计算回归 + 结构回归；示例面板保持可用 |

## 验收标准

1. A1：`UIContext` 可实例化，静态 API 行为不变，全部现有 UI 场景通过。
2. A2：`FlushLayout` 在无脏节点时为 O(1)；容器按 min size/expand 排列，纯计算回归覆盖。
3. B：Theme 生效；窗口 resize 后按 `clientWidth/4 × clientHeight/3` 逻辑空间重算。
4. C：裁剪探针结论记录；不可用时 ScrollContainer 降级为"移出可视区不裁剪"并明确文档。
5. `openspec validate refactor-ui-godot-layout --strict` 通过。

## 风险与回滚

- 布局内核替换是主要风险：每个阶段独立提交、独立回滚；保留旧 anchor/preset 映射保证调用方不改代码。
- 裁剪与 focus 依赖原生探针，失败时降级而不是阻塞。
- 键盘事件在 YDWE 1.27 会 `0xc0000005`（`fix-ui-key-event-optin` 客户端证据），不进入主路径。
