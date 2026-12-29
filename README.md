# CSharpWar3Frame

自用的 Warcraft III 1.27a（KKWE/YDWE 环境）C# 模组框架：Friflo ECS 为运行时真相，Native/Execution 层独占 War3 原生调用，配套 CLI 构建/打包/启动与客户端、SDK 回归。

## 环境要求

- Windows（War3 客户端与 YDWE/KKWE 均需本机安装）
- .NET SDK 10（`net10.0`；仓库当前用 11.0 SDK 构建 `net10.0` 目标）
- x86 .NET 运行时（JIT 的 `BridgeToJIT` 载荷路径与 fastcall 回归需要）
- Warcraft III 1.27a（本机 `C:/Games/war3`）+ KKWE/YDWE 编辑器目录（`Vendor/we` 或另行配置）
- `w3x2lni` 打包器（`Vendor/w3x2lni`）
- 资源库（`C:/Games/xlik/assets`，约 1GB，不入库；`Vendor/assets` 本地副本已 gitignore）

可选的 `BridgeToJIT` 重新编译需要 Visual Studio C++ 工具链（仓库内已有预编译模板）。

## 配置 `appsettings.yml`

CLI 读取可执行文件旁的 `appsettings.yml`（`PreserveNewest` 复制），首次运行会生成默认模板：

```yaml
war3: "C:/Games/war3"
pwd: "C:/Users/Space/Documents/CSharp/CSharpWar3Frame"
we: "C:/Users/Space/Documents/CSharp/CSharpWar3Frame/Vendor/we"
w3x2lni: "C:/Users/Space/Documents/CSharp/CSharpWar3Frame/Vendor/w3x2lni"
assets: "C:/Games/xlik/assets"
```

窗口化启动由 `Vendor/we/bin/EverConfig.cfg` 控制：`LaunchWindowed = 1`、`LaunchFullWindowed = 0`。换机器时修改上述路径即可。

## 快速开始

```powershell
# 构建 CLI
dotnet build CSharpWar3Frame/CSharpWar3FrameConsole.csproj -c Debug

# 构建并启动测试客户端（JIT / Debug，窗口化）
dotnet CSharpWar3Frame/bin/Debug/net10.0/CSharpWar3FrameConsole.dll run test -b

# 构建并启动测试客户端（AOT / Release）
dotnet CSharpWar3Frame/bin/Debug/net10.0/CSharpWar3FrameConsole.dll run test -r

# 只构建地图/载荷，不启动客户端
dotnet CSharpWar3Frame/bin/Debug/net10.0/CSharpWar3FrameConsole.dll run test -b -n

# 其他命令：新建项目 / 打开编辑器 / 额外启动客户端（多开）
dotnet CSharpWar3Frame/bin/Debug/net10.0/CSharpWar3FrameConsole.dll new mymap
dotnet CSharpWar3Frame/bin/Debug/net10.0/CSharpWar3FrameConsole.dll we test
dotnet CSharpWar3Frame/bin/Debug/net10.0/CSharpWar3FrameConsole.dll multi 2
```

`run <project>` 支持 `-b`（JIT）、`-r`（AOT）、`-n`（不启动测试）、`-c`（缓存构建）。测试地图打包/启动后在 `C:/Games/war3/Maps/Test/<project>.w3x`，`test` 项目地图名为 `War3Frame Test`（2 玩家）。

## 回归与性能

```powershell
dotnet build Projects/Regression/Regression.csproj -c Release
dotnet Projects/Regression/bin/Release/net10.0/War3Frame.Regression.dll                # 全量（Debug/Release 均可）
dotnet Projects/Regression/bin/Release/net10.0/War3Frame.Regression.dll generator
dotnet Projects/Regression/bin/Release/net10.0/War3Frame.Regression.dll correctness
dotnet Projects/Regression/bin/Release/net10.0/War3Frame.Regression.dll build
dotnet Projects/Regression/bin/Release/net10.0/War3Frame.Regression.dll runtime
dotnet Projects/Regression/bin/Release/net10.0/War3Frame.Regression.dll perf          # 性能基线（非默认测试）
powershell -NoProfile -ExecutionPolicy Bypass -File eng/ci.ps1                         # CI：generator/correctness/build
```

`perf` 输出五个场景的 `avg/min/max ms` 与 `alloc_kb_per_op`：`attr-calc`、`buff-duration`、`spatial-grid-rebuild`、`spatial-circle-query`、`ui-layout`（只记录基线，不设阈值）。

## 客户端验证

- 日志：每个客户端写 `%TEMP%\war3frame-client-<pid>.log`。
- 垂直切片：`Projects/test/Scripts/Process/GameplayVerticalSliceScenario.cs` 在客户端自动运行，日志出现 `SLICE PASS ...` 与 `SLICE DONE PASS`（覆盖模板单位→移动→施法/引导伤害→Buff→死亡/复活→入池→物品装备/使用→UI 点击/键盘注入）。
- 双客户端同步探针：`MultiplayerProbeScenario.cs` 使用前缀 `mpv`。两个客户端进入 `War3Frame Test` 的同一 LAN 房间后各按一次 `A`，两端日志应出现相同顺序的 `MPV-SEND` / `MPV-RECV` 与 `digest`（`key|<player>|<seq>`）。
- 手动原生投影观察：设置环境变量 `WAR3FRAME_MANUAL_PROBE=1` 后执行 `run test -b`，跳过自动探针/切片，场景 `NativeCombatManualScenario.cs` 在窗口化客户端中用数字键切换效果（`1` 眩晕、`2` 定身、`3` 缴械、`4` 闪电链、`5` 变形+缴械、`6` 隐身、`7` 显隐、`8` 视野、`9` 无敌、`0` 冻结，再按解除），每次按键写入 `MNP` 日志并在聊天区提示；验证完成后关闭客户端并清理临时地图/日志。
- 真实输入验证注意：启动前确保没有残留 `war3.exe`；按 `Enter` 打开聊天框时按键会被预期过滤（`DzIsChatBoxOpen`）；游戏失焦会暂停导致日志停止更新。验证完成后关闭客户端并清理临时日志/地图。
- 键盘 `UIInput.EnableKeyEvents` 默认关闭；需要键盘的项目在 `War3Init` 前设为 `true`。`Projects/test` 的探针/切片场景已开启。

## 使用要点

- 模板：`[UnitTemplate("name")]` / `[AbilityTemplate("name")]` / `[ItemTemplate("name")]`，`UnitTemplateGenerator` 自动注册；模板名重复或空白会被拒绝。
- 系统：`[SystemRegister(SystemKind.Interval|Immediate, order)]` + `QuerySystem<...>`；事件监听系统使用 `[EventListenerSystem]`（`Interval`、order < 132、不得自定义 `ITimedSystem` 间隔）；`EventCleanupSystem` order 132 清理带 `TriggerEventMarker` 的事件实体。
- ECS 消息：`*Event`（独立实体，只读广播）、`*Request`（一次性意图）、`*Command`（持续到完成）、`*Outcome`（主体结果）、`*NativeRequest`（原生副作用请求）；零数据分类/脏标记用 `ITag`。
- 原生调用只在 `Systems/Native/*` 等 Execution 层；创建原生对象后 `HandleAdd`、销毁前 `HandleRemove` 成对，0 句柄跳过并诊断。
- Sync/Async：Sync tick 用 `Game.TimeSpan`，Async tick 用 `Game.AsyncTime`；Async 修改同步状态只能经 `UISyncBridge.Send` / `AsyncHelper.Send` 提交队列；`GameContext` 守卫会拒绝直接访问 `Game.Store`/`SyncHelper` 等。
- 同步传输：外层 `||` 批量、内层 `|` 字段；单条消息禁止空字段/空串；每前缀 0.07s 限流、512 字符/64 条上限；入站畸形消息丢弃并记录；`SyncHelper.TryDecode*` 非抛异常。
- UI 输入：键盘与指针/移动/滚轮/缩放事件均通过真实 trigger + 字符串函数名版原生 API（`DzTriggerRegisterKeyEvent` / `MouseEvent` / `MouseMoveEvent` / `MouseWheelEvent` / `WindowResizeEvent`）注册，具名 JASS 回调，`sync=false`；回调只入队，Async tick `UIInput.Pump` 派发、`UIInput.ProjectAll` 投影。
- 快捷键命令：`HotkeyHelper.Register(new HotkeyKey(UIKey.Q, HotkeyModifiers.Control), commandId, ctx => ...)` 注册命令（所有客户端需注册相同 commandId）；本地按键只发送 `hky` 同步消息 `hotkey|player|commandId`，处理器在所有客户端同步 tick 执行；键位纯本地，`Rebind(commandId, key, HotkeyConflictPolicy.Reject/Swap)`、`ResetKeymap/ResetAllKeymaps`、`TryGetKey/TryGetCommand`、`ExportKeymap/ImportKeymap`（快照由地图自行保存）、`BeginCapture/CancelCapture`（捕获组合键，单独 Esc 取消）、`ResetModifiers`（清理失焦残留修饰键）。
- 核心玩法事件：除既有伤害/治疗/Buff 应用/控制/攻击/死亡/升级/技能升级/弹道过期/光环进出外，新增施法（Started/Committed/Finished/Interrupted）、物品（Picked/Equipped/Unequipped/Used）、单位（Born/Reborn/Pooled/Unpooled）、Buff 移除（Expired/Removed/Replaced/Purged）、槽位技能（Granted/Removed）共 15 个事件；均由确定性 ECS 流程产生、注册到 `EventTypeRegistry`、挂 `TriggerEventMarker` 并由 `EventCleanupSystem` 清理，可用 `TriggerSpec` 条件/动作监听；触发动作驱动的施法与 Buff 事件透传 `chainDepth` 并受 `TriggerChainRules.MaxDepth` 限制。
- 原生战斗投影：`ControlPresentationRegistry.Configure(ControlType.Stun, model, attachPoint)` 配置眩晕附着特效（挂点支持 `EffectAttachType.Overhead`→`overhead` 等；复用 `EffectNativeSystem` 句柄管理，未配置/无有效 `UnitNative` 不创建）；`Root/NoPath` 进入关闭寻路、解除恢复，`UnitMoveSpeedNativeSystem`（order 47，位于属性/控制之后）投影移速 0 并在解除后恢复 ECS `MoveSpeed` 或捕获的默认基线（Buff/ModifyHelper/物品首建 `MoveSpeed` 自动回填基线）；`ChainLightningHelper` + `ChainLightning(...)` 效果步骤在 ECS 选敌衰减，`LightningNativeSystem` 唯一创建/销毁 `AddLightningEx` 句柄并校验端点；`UnitFormHelper.Apply(unit, model, restoreModel, source)` 写 `UnitFormState`，`UnitFormLifecycleSystem` 清理失效来源，`UnitFormNativeSystem` 用 `DzSetUnitModel` 切换/恢复（`restoreModel` 必填），原生 Remove 前恢复；缴械沿用 `NoAttack` → `DzUnitDisableAttack`。
- 能力型原生投影：`UnitAbilityProjectionNativeSystem`（order 49）按属性 compare-sync 切换原生能力——`Invisible` → `W3FI`（`Apiv` 派生隐身）、`Invulnerable` → 标准 `Avul`（仅移除投影自己添加的实例，单位模板自带的 `Avul` 不动）、`DetectRange` → `W3C0..W3CJ`（`Adts` 显隐/反隐，`<50` 视为无侦测，`>=50` 四舍五入到 100 档并封顶 2000）、`SightBonus` → `W3A*/W3B*`（`AIsi` 视野加/减梯度，`AwayFromZero` 四舍五入、每档最多一次、可表达 ±16665，按档位位图差量同步）；`Freeze` → `SetUnitTimeScale(0)` 并在解除恢复 `1`，可选 `UnitFreezeTint` 组件写入 `SetUnitVertexColor`（解除恢复白色），同时并入 `Pause` 合成（与 Stun 一致不可行动）。能力增删失败不推进状态并逐帧重试，每秒核对目标仍生效的已应用能力是否被原生重置清除并补回，投影状态绑定 `UnitNative` 句柄（换绑后重新对账，换绑前旧句柄应由生命周期路径销毁）。自定义能力对象数据由项目 `w3x/table/ability.ini` 提供（`Projects/demo`、`Projects/test` 已内置，`new` 创建的项目从 demo 复制）。
- 技能/攻击预设：`War3Frame.Helpers.AbilityPreset` 提供 `SingleTargetDamage`、`AreaDamage`、`ProjectileDamage`（`radius > 0` 为 Point 区域到达伤害，`radius = 0` 为 Unit 单体到达伤害；拒绝不会到达结算的 `Linear` 轨迹）、`SingleTargetHeal`、`UnitControl`/`AreaControl`（`ControlKind` 映射 Stun/Root/Silence/Disarm）、`Polymorph`（缴械+沉默+减速+模型覆盖；`polymorphModel`/`restoreModel` 必填；被 `ReplaceIfLonger` 拒绝时不改写当前模型）、`ChainLightning`（颜色/时长/代码可配，未配颜色按白色）、`DamageOverTime`、`SelfBuff`（`AbilityTargetType.Self`，施法时绑定施法者）、`ChanneledDamage`（`radius > 0` Point 区域 tick，`radius = 0` Unit 单体 tick）、`PassiveAttribute`（写 `AttributeContributionEntry`）；每个预设返回 `AbilitySpecBuilder`，可继续 `.Name/.BaseValue/.OnEffect` 后 `BuildTo`（再次 `.OnEffect` 会合并进同一效果链；同一效果内同类结算步骤仍受单组件承载限制，可改用 `.OnFinished`），不内置模型/音效/图标路径。伤害/治疗/半径/控制与变形时长可按等级成长（覆盖对应 `LevelValue`），DoT 每跳伤害/SelfBuff 贡献/PassiveAttribute 贡献为固定值。`AttackPreset` 提供 `ApplyMelee/ApplyRanged/ApplyChain`，写入 `AttackTypeState`、`AttackChainConfig` 与 `AttackDamage/AttackRange` 等属性（无修改器时同步更新 finalValue；`attackInterval` 仅写属性，当前攻击流程未读取），重复调用幂等，不调用原生攻击 API。变形模型覆盖使用独立的 `UnitForm(attrTypeId, buffId, model, restoreModel)` 效果步骤（`UnitFormEffectData` 由 `UnitFormEffectSystem` 消费，仅绑定本次效果实际新建/替换的 `(buffId, attrTypeId)` Buff 实体为来源写 `UnitFormState`；`ReplaceIfLonger` 拒绝/刷新不覆盖当前模型；通用 Buff 数据集不携带变形字段）；同一效果多个 Buff 步骤经 `ApplyBuffData.buffSteps` 逐条生成请求；直接挂 `ApplyBuffData` 的旧路径仍保留 `duration/value` 兜底；属性最终值公式由 `AttributeHelper.ComputeAttrValue` 统一提供，`AttrCalculationSystem` 与 `AttackPreset` 共用。
- 构建：统一 `obj` 打包；发布路径支持含空格/分号/逗号/百分号；非 ASCII 构建目录使用 8.3 短路径（不可用时回退原路径）；`callback` 模块路径由 `NativePath.Shorten` 处理。

## 已知限制

- 仅支持 War3 1.27a（KKWE/YDWE）；其他版本/平台未验证；`slk` 打包模式不可用（统一 `obj`）。
- 无持久化/存档系统；热更新方向已取消（2026-12-28），不实现运行时载荷替换（设计记录归档保留）。
- 原生事件注册依赖 JASS trigger action 执行上下文；若宿主不执行 bootstrap action，键盘/指针事件会静默不注册（键码/0 句柄/空函数名有诊断）。
- 真实 OS 鼠标（移动/点击/双击/滚轮/右键/进入离开）与键盘已实测；窗口 resize 已通过 `DzChangeWindowSize` 验证。KKWE 下手动拖边框/最大化不触发 `DzTriggerRegisterWindowResizeEvent`，用户确认（2026-12-28）不需要该路径并跳过复测；需要动态重排时可在合适时机调用 `UIAdaptive.RefreshFromNative()`，不依赖原生 resize 事件。
- 联机验证已覆盖完整玩法同步探针（键盘/移动/施法/伤害/物品/UI）与 60 秒自动 soak；真实 WAN 延迟/丢包与跨平台网络环境用户确认（2026-12-28）暂不验证（本机 LAN 不可模拟）。
- 性能基线为 SDK 微基准，不含原生渲染/网络耗时，且受本机负载影响。
- 未做多人同图完整玩法与真实网络环境回归；键盘/鼠标输入依赖客户端焦点状态（失焦暂停/聊天框过滤）。
- 文档中的路径/资源（`Vendor/assets`、`.temp`、`C:/Games/xlik/assets`）为机器相关，不入库。
- 能力型原生投影依赖项目自带 `w3x/table/ability.ini` 中的 `W3FI`/`W3A*`/`W3B*`/`W3C*` 自定义能力；旧项目缺少该文件时隐身/显隐/视野投影不会生效（无报错，`UnitAddAbility` 对未定义 rawcode 无效），需从 `Projects/demo/w3x/table/ability.ini` 复制。冻结把时间缩放恢复为默认 `1`、顶点色恢复为白色 `255,255,255,255`，不保留单位原有自定义时间缩放/着色；冻结期间修改 `UnitFreezeTint` 不会热更新着色。隐身/显隐/视野/无敌投影均需真实客户端确认表现（SDK 回归只验证能力开关调用序列）。变形连续覆盖（旧来源失效或 `Clear` 后尚未经 Native 收尾的窗口）沿用首次投影的 `restoreModel` 基线，新传入的恢复值不改变基线；需要重置基线时先 `Clear` 并等待一次 Native 收尾。`UnitNative` 句柄换绑时旧句柄不再由能力投影维护，须由生命周期路径先销毁旧句柄。

## 当前验证状态（生产就绪清单）

- [x] SDK 全量回归：Debug/Release 263/263；`eng/ci.ps1`（generator/correctness/build）通过
- [x] 客户端初始化与场景：JIT（`run test -b`）与 AOT（`run test -r`）全部场景 PASS，`SLICE DONE PASS`
- [x] 真实键盘：事件驱动 94 键，聊天框/失焦过滤验证通过
- [x] 真实 OS 鼠标：移动/进入/离开/按下/松开/双击/滚轮/右键日志验证通过；`DzChangeWindowSize` 触发 resize 通过
- [x] 双客户端 LAN 玩法同步探针（`A` + `1..5`）：两端 36 条 `MPV-RECV` digest 一致、59 条 `MPV-STATE` 一致，含移动/施法/伤害/物品/UI 同步；两端 `SLICE DONE PASS`
- [x] 双客户端 LAN 60 秒自动 soak：每秒一拍共 60 条动作，两端 digest 序列与 60 条 `MPV-STATE` 一致，发送端 `SOAK-DONE`
- [x] 原生具名回调生命周期修复（`fix-native-callback-lifetime`）：等待 35 秒后键盘/鼠标事件仍触发
- [x] SDK 性能基线：`perf` 五场景已测量（见 `openspec/changes/archive/2026-12-28-add-performance-baseline/summary.md`）
- [x] 真实 WAN 延迟/丢包/长时间锁步验证：用户确认（2026-12-28）跳过，暂不验证
- [x] 手动拖拽窗口边框 resize：用户确认（2026-12-28）没必要并跳过；KKWE 不触发原生 resize 事件，程序化 resize 验证通过
- [x] `frame-hot-reload` 最终裁决（2026-12-28）：取消热更新方向，不实施；设计记录归档

## 文档索引

- `AGENTS.md`：仓库协作与 OpenSpec 流程规则（提案/审核/实施/验证/归档）。
- `STRUCTURE.md`：目录结构、关键文件位置、命名约定与新增代码位置。
- `ARCHITECTURE.md`：分层架构、数据流、关键抽象与错误处理。
- `openspec/README.md`：OpenSpec 工作流与命令。
- `openspec/specs/`：当前生效的能力规约；`openspec/changes/archive/`：历史变更与验证总结。
- `Projects/Regression/README.md`：回归分组与运行说明。
