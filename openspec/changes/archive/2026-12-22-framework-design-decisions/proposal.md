# 提案：框架设计待决项（framework-design-decisions）

## 元信息

- **Change ID**：`framework-design-decisions`
- **提案等级**：`architecture`（入口约定、主计时器归属、原生投影约定，跨 `War3Frame/`、`Projects/`、`FrameBuild/` 脚手架）
- **复盘强度**：本变更只做方案对比，不实施；裁决后另开实施变更并单独定级
- **状态**：`已裁决并归档`（D1/D2 已由既有变更解决；D3 已由 `fix-player-alliance-init` 实施；D4 已开 `define-event-listener-contract` spec 方案；D5 已开 `define-ui-tick-projection` spec 方案）
- **日期**：2026-11-01
- **目标一句话**：把 2026-11-01 审查中需要先定设计才能修的 5 个问题摆清楚，给出方案与推荐，由你逐项裁决。

## Why

审查确认的问题里，有 5 个修法取决于设计选择，不能当作单纯缺陷直接改：

| 编号 | 级别 | 问题 | 推荐（详见 design.md） |
|---|---|---|---|
| D1 | P1 | `Game.War3Init()` 在全仓没有调用点，玩家、预置单位接管、攻击事件桥、同步接收、UI 输入都没有启动；阵营筛选恒为 false | 入口统一调用 `War3Init`，由它持有唯一主计时器，并接受可选的每 tick 回调 |
| D2 | P1 | 生命/法力按 `current/final × 10000` 投影，但仓库没有设置原生上限；自动创建的资源属性 current=0，首次同步写 `LIFE=0` | 资源属性首次重算取 final；投影方式待客户端确认后定 |
| D3 | P2 | ECS 默认联盟除自己外全部敌对，与 WE 势力设置不一致 | 初始化时从原生联盟读一次初值，此后 ECS 为真相 |
| D4 | P2 | 事件清理只约束 order，不约束节拍；目前三个监听者同相位，不丢事件 | 契约写明“监听系统须为默认间隔 Interval 且 order < 132”，生成器诊断可静态识别的违规 |
| D5 | P2 | UI 只在有鼠标输入时投影；复合控件的子 Frame 以构造参数为原生父节点 | 主 tick 统一投影有变化的控件；子 Frame 以自身 Handle 为原生父节点 |

`backlog.md` 记录子代理报告、未逐条复核的其余 P2/P3，供后续变更挑选。

## What Changes

本变更只新增 `design.md` 与 `backlog.md`，不改代码、不写 spec delta（`skip_specs: true`）。你对每一项裁决后，按选定方案另开实施变更，在那里写 delta、任务与验证。

## Impact

| 区域 | 本变更 | 裁决后可能影响 |
|---|---|---|
| `War3Frame/` | 无 | D1–D5 |
| `War3Frame.Generator/` | 无 | D4（诊断） |
| `FrameBuild/` | 无 | D1（`new` 以 demo 为复制源） |
| `CSharpWar3Frame/` | 无 | 无 |
| `Projects/` | 无 | D1（demo/test 入口）、回归用例 |

## 风险

- D1 改变入口约定，仓库外已有用户项目的入口需要迁移（以自建计时器改为调用 `War3Init`）。
- D2、D5 的推荐依赖尚未确认的原生行为；确认前不得实施。
- D3 推翻了 `PlayerHelper.cs:122` 注释中“不读取原生 alliance”的既有决定，需要你明确裁决。
