# 设计：framework-design-decisions

每项给出现状证据、方案、推荐与前置确认。标“需客户端确认”的前提，确认前不能作为实施依据。

## D1 入口与主计时器

**现状（已核实）**

- `War3Frame/initialization/War3Init.cs:11-32` 依次：创建 16 个玩家、`InitializePlayers`、`PresetEntityAdoption.AdoptAll`、`NativePlayerEventBridge.Initialize`、`SyncHelper.Initialize`、`UIRuntime.NativeReady = true`、`UIInput.RegisterNative`，再启动主计时器（`UIInput.Pump` → `UISyncBridge.Flush` → `Root.Update`）。
- 全仓没有调用 `War3Init(`。`Projects/demo/Program.cs:15-30` 与 `Projects/test/Program.cs:41-66` 只调用 `ECSInit()` 并自建计时器；`FrameBuild/CommandManager/New.cs:29-37` 以 demo 为复制源。
- 后果：`UnitHelper.TryGetPlayer` 找不到玩家，`TargetFilterRegistry` 的 Ally/Enemy/Neutral 分支恒为 false；攻击事件桥、同步接收、UI 原生投影都没有启动。

| 方案 | 内容 | 取舍 |
|---|---|---|
| A（推荐） | 入口调用 `Game.War3Init(Action<UpdateTick>? onTick = null)`，删除项目自建计时器；test 的场景 `Update` 放进 `onTick` | 唯一主计时器，与 ARCHITECTURE.md 一致；`War3Init` 签名新增可选参数 |
| B | 拆成 `War3Init()`（只做原生初始化）与 `Game.Tick(tick)`；项目自建计时器并调用 `Tick` | 项目可能漏调 `Tick`，UI 与同步再次失效 |
| C | 保持现状，文档要求手动调用各步骤 | 已被证明容易遗漏 |

**顺序**：`ECSInit` → 模板注册 → `War3Init` → 场景 `Initialize`（场景需要玩家已存在）。

**前置**：`War3Init` 经 `PresetEntityAdoption` 调用 `HandleAdd`。fix-handle-ref-fastcall 之前这一步在 JIT 下抛 `TypeLoadException`，入口不调用它可能与此有关（推测）。D1 应在 fastcall 客户端验证通过后实施。

## D2 生命/法力投影

**现状（已核实）**

- `UnitNativeSystem.cs:60-70` 写 `(current / final) × 10000`。仓库源码没有写 `UNIT_STATE_MAX_LIFE`/`MAX_MANA`；demo/test 地图只有 `war3mapUnits.doo`，没有单位物编，原生上限为单位默认值（例如 hfoo）。
- `AttributeHelper.CreateAttr:104-107` 以 `current = base = 0` 创建；`AttrCalculationSystem.cs:77-78` 只向下夹紧。没有声明 Health 的单位获得 Health 贡献（例如装备 Health +150）后，首次同步写 `SetUnitState(LIFE, 0)`。

| 方案 | 内容 | 前置 |
|---|---|---|
| A | 写绝对值：先同步原生最大生命/法力，再写当前值 | 需客户端确认 1.27a（含 KK/YD japi）下 `SetUnitState(UNIT_STATE_MAX_LIFE/MAX_MANA)` 生效 |
| B | 按 `GetUnitState(MAX_*)` 换算比例 | 血条比例正确，原生显示的数字与 ECS 不一致 |
| C | 把 10000 定为正式约定：物编统一上限 10000，启动时校验并告警 | 约束地图作者 |

**推荐**：资源属性初值单独先修：自动创建的资源属性在首次重算时 current 取 final（获得生命上限时表现为满血）。投影方式先做客户端确认，A 成立选 A，否则选 C 加启动校验。

## D3 默认联盟

**现状（已核实）**：`PlayerHelper.cs:38-43` 只设置自己对自己的 `AllianceBitBasic`；`GetRelationFromBits(0)` 返回 Enemy；`:122` 注释写明“不读取原生 alliance”。

| 方案 | 内容 |
|---|---|
| A（推荐） | `InitializePlayers` 时由 Native 层（`War3NativeBootstrap`）读一次原生 `GetPlayerAlliance` 作为初值，此后 ECS 为唯一真相 |
| B | 保持全敌对默认，文档要求地图显式调用 `SetAlliance`/`TeamHelper`，启动时提示 |
| C | 默认改为中立 |

A 推翻了 `:122` 的既有决定，需要你裁决。A 依赖 D1（`InitializePlayers` 只在 `War3Init` 中调用）。

## D4 事件节拍契约

**现状（已核实）**：读取事件的 `KillRewardSystem`（Interval 126）、`TriggerSystem`（Interval 131）与 `EventCleanupSystem`（Interval 132）都没有实现 `ITimedSystem`，使用默认间隔、同相位运行，目前不丢事件。AGENTS.md 只要求监听系统 order < 132。子代理推算：Immediate 监听者会多次读到同一事件；间隔更长的监听者会漏读大部分事件。

| 方案 | 内容 |
|---|---|
| A（推荐） | 契约写明“事件监听系统须为默认间隔的 Interval 系统且 order < 132”；生成器对 `QuerySystem<…Event…>` 中不满足条件的系统报诊断，其余写入 AGENTS.md |
| B | 事件记录产生的 tick，所有监听者至少运行一次后才清理 |
| C | 只改文档 |

## D5 UI 投影时机与原生父节点

**现状（已核实）**：`FlushLayout` 只在 `UIInput.cs:82、90`（`Pump` 内、收到非按键输入时）调用。复合控件的子控件以构造参数 `parent` 创建：`UIComponent.cs:543`（`CountText`）、`:612`（`Title`）、`:617`（`Description`）。子代理报告：`UIKit.Tooltip` 是独立的树，不经输入根投影。

| 方案 | 内容 |
|---|---|
| A（推荐） | 主 tick 每轮对所有存活根批算，只投影有变化的控件；子 Frame 以自身 Handle 为原生父节点 |
| B | 保留输入驱动，在 `Refresh`/`ShowAt` 等入口补 flush |
| C | `Visible` 递归投影到结构子控件，不改原生父节点 |

**前置**：需客户端确认 DzFrame 父节点隐藏时子节点是否随之隐藏。A 依赖 D1（`UIRuntime.NativeReady` 只在 `War3Init` 中置为 true）。

## 阶段与回滚

| 阶段 | 内容 | 依赖 |
|---|---|---|
| 1 | D1 | fix-handle-ref-fastcall 客户端验证通过 |
| 2 | D2 初值修正；D4 | 无 |
| 3 | D2 投影、D3、D5 | D1；D2/D5 的客户端确认 |

每项裁决后单独开实施变更，各自可按变更回滚。D1 需附迁移说明：仓库外项目把自建计时器改为调用 `War3Init`。
