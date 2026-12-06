# 审查待办（2026-11-01）

来源：6 路只读子代理审查。除特别注明外，以下各项**未经逐条复核**；纳入实施变更前须先复核并写失败回归。级别为子代理给出的初判。

## 构建与 CLI

| 级别 | 位置 | 问题 |
|---|---|---|
| P2 | `Run.cs`、`Execution/ProcessRunner.cs` | 启动器超时连带结束已启动客户端的问题已由 `protect-client-on-launcher-timeout` 修复并归档；真实替身验证启动器清理不终止客户端，其他工具仍清理进程树 |
| P2 | `Run.cs`、`AssetManifest.cs` | 发布路径分隔/误解码问题已由 `fix-publish-msbuild-path-escaping` 修复并归档；实际 SDK 回归覆盖项目根目录分号/逗号、暂存目录字面 `%3B` 和缓存重建 |
| P2 | `SystemGenerator.cs`、`UnitTemplateGenerator.cs` | `record` 模板及系统声明被静默忽略的问题已由 `discover-record-registrations` 修复并归档 |
| P3 | 两个注册生成器 | 管线输出 `INamedTypeSymbol` 并组合 `CompilationProvider`，增量缓存每次失效；注册入口为 `static partial void`，生成缺失时无编译错误 |
| P3 | `CSharpWar3FrameConsole.csproj`、`ApplicationBuilderExtensions.cs` | `appsettings.yml` 为 `CopyToOutputDirectory=Always`，覆盖 bin 中的用户修改；“pwd 为空取 exe 目录”的注释与实现不符 |
| P3 | `CSharpWar3Frame/Program.cs:27` | `-b` 帮助写 Debug，实际 `-c Release`；无 Ctrl+C 处理，残留 staging 与 `Maps/Test/X.<guid>.w3x` |
| P3 | Template callback | ANSI `LoadLibraryA`/`SetDllDirectoryA`，路径含中文时 JIT 可能加载失败 |
| P3 | `Clear.cs:11` 等 | 死代码与未用依赖：`Clear`、`FindFileUpwards`、Scripting 包、`WAR3FRAME_NATIVE_AOT` |
| P3 | 仓库 | 没有 CI 配置 |

## Native 与 UI

| 级别 | 位置 | 问题 |
|---|---|---|
| P2 | `EffectNativeSystem.cs:34-41,56` | 循环内建句柄、循环外写回 ECS；任一实体抛异常时已建句柄丢失并在下一轮重建 |
| P2 | `Native.cs:306-369` | `CallNative` 对 `null` 字符串参数抛 NRE；`EffectHelper` 不校验 model，`SetPlayerName(null)` 每 tick 重抛 |
| P2 | `UnitHelper.cs:353-362` | `CleanupFinalizeEntityDispose` 公开且注释推荐直接调用，跳过 `HandleRemove → RemoveUnit` 销毁链 |
| P2 | `UIComponent.cs:279-328` | `FlushLayout/Project` 无条件遍历全树，每次鼠标移动约 4 × 控件数次原生调用（与 D5 相关） |
| P2 | `AbilityEffect.cs:349`、`AbilityEffectHelper.cs:301` | `ProjectileData.model` 无消费者；`effectEntity` 是模板级共享实体，多枚弹道互相覆盖、首枚到达即删 |
| P3 | `FrameHelper.cs:239,259-280` | 公开 `SetPriority` 等超出 ui-control 规格；Action 回调每次新建具名 Jass 函数，只增不减 |
| P3 | 各创建路径 | 不校验原生创建返回的句柄是否为 0 |

## 战斗与技能

| 级别 | 位置 | 问题 |
|---|---|---|
| P2 | `BuffHelper.cs:506-521` | `RefreshCore` 写值或叠层不经 `ShouldAbsorbControl`，重复施加控制 Buff 绕过无敌/免疫吸收 |
| P2 | `HealthSystem.cs:26-27`、`CostConditionRegistry.cs:123-126` | 负回复或扣费把生命降到 0 以下不触发 ECS 死亡 |
| P2 | `CastingSystem.cs:453,598-634` | 引导不复查目标存活；前摇中目标被删除时 `IsNull` 使检查被跳过 |
| P2 | `AbilityEffectSystems.cs:1369-1378` | 同 buffId 的地面区域重叠时共享一个 Buff 实例，链接互相覆盖 |
| P3 | `CastingSystem.cs:470-481` | 引导首段在同一次更新里被重复推进，最多短 0.05 s |
| P3 | `UnitHelper.cs:128-171` | 入池/复活不清理 Buff（规格空白） |
| P3 | `CastingSystem.cs:145-148` | 非物品施法请求不校验技能归属 |
| P3 | `CastingSystem.cs:12-20` | `CastRequestSystem` 声明的 `Interval = 0.02` 不生效（注册为 Immediate） |

## ECS 规则

| 级别 | 位置 | 问题 |
|---|---|---|
| P2 | `CastState.cs:113` | `CastInterruptedTag` 是意图型 ITag；空闲时打上后永不清除，下一次施法立即被打断 |
| P3 | `TimerTaskSystem.cs:97` 等 | 孤立 Tag：`TimerExpired` 无读取方，`MovingForCastTag` 无添加点，`ProjectilePositionDirty` 无引用 |
| P3 | `UnitNativeRequestSystems.cs:37,68`、`AuraSystem.cs:63,114` | 循环内 `DeleteEntity`；快照在新增链接后再次遍历（需运行时确认） |

## 调度、移动、物品、触发、UI、同步

| 级别 | 位置 | 问题 |
|---|---|---|
| P2 | `UnitHelper.cs:99-112`、`TimerTaskSystem.cs:53-80` | 尸体计时占用唯一 TimerTask 槽；`DefaultCorpseDuration` 很小或被覆盖时单位永久停在 Corpse |
| P2 | `MoveSystem.cs:150-187` | MoveToTask 被施法或外部命令替换后永远等待；不清旧 `MoveTaskState` |
| P2 | `MoveSystem.cs:102-112` | 原生命令被玩家覆盖后 ECS 移动不结束（需运行时确认） |
| P2 | `ItemHelper.cs:79-92` | `EquipToUnit` 先拆地面视觉再校验，失败时物品隐形且本 tick 中断 |
| P2 | `TriggerConditionRegistry.cs:72-97` | 内置条件与动作只能读 4 种事件的目标 |
| P2 | `UISyncBridge.cs:8-15` | 丢弃发送同步数据的玩家 |
| P2 | `UIHitRegistry.cs:20` | `MouseFilter.Ignore` 的可交互控件仍可成为命中胜者 |
| P2 | `SpatialGrid.cs:93-99` | 查询半径无上限，半径为 +∞ 时循环不结束 |
| P3 | 多处 | `GroupHelper` 参数变化改变是否含施法者；`TriggerSpecBuilder` 无 `OnEvent` 时匹配全部事件；`TimerTaskSystem` owner 为空时直接删宿主；`Item.isConsumable/stackCount` 无读取者；`UIInput` 丢弃按键；`UIComponent.Destroy` 不清 capture/hover；`TimedSystemRoot` 用 `new` 隐藏方法；模板 `Register` 静默覆盖同名项 |

## 本轮候选（未开变更）

- **R6**：同步解码改 `TryParse`，失败时丢弃并记录。同步数据来自其他玩家，属于信任边界；会改变失败行为，需单独批准。
- **fastcall 复核 P3**：`fix-handle-ref-fastcall/summary.md` 复核表 #3–#6、#8、#9（代码改动，待批准）。

## 从 fix-run-pipeline-gaps 移出（2026-11-27）

来源：`fix-run-pipeline-gaps` 的 B2–B4 从未获批准、从未实施，已从该 change 的 delta 移出。以下为原始意图，需另开 change 并重新走 propose/review。

| 编号 | 级别 | 内容 | 原定位 |
|---|---|---|---|
| B2 | P1 | 以 Release\|Win32 重建 `BridgeToJIT` 并替换 `FrameBuild/Template/BridgeToJIT.dll`；`runtimeconfig.json`/`deps.json` 一并替换。当前 Template 与 `.build/Debug` 两份 DLL 都导入 `VCRUNTIME140D.dll`、`ucrtbased.dll` | `fix-run-pipeline-gaps` §B2 |
| B3 | P1 | `.we` 标记改为记录打包地图与项目 `w3x/` 的 SHA256；地图未变不回写，双方都变先备份到 `.temp/<project>.backup-<时间戳>/` 再回写；旧格式标记按冲突处理 | `fix-run-pipeline-gaps` §B3 |
| B4 | P2 | `AllowUnsafeBlocks`（FastMDX）与 `IsAotCompatible`（War3Frame）移出 `AnyCPU` 条件块，使 `-p:Platform=x86` 下仍生效 | `fix-run-pipeline-gaps` §B4 |

状态（2026-12-06）：

- **B2 已完成**：`fix-bridge-release-crt`，Template 换为 Release|Win32，仅导入 `VCRUNTIME140.dll`。
- **B3 已完成**：`fix-we-marker-content-hash`，`.we` 记录地图与项目摘要，冲突先备份。
- **B4 已完成**：`fix-platform-build-properties` 已归档；Debug/Release × AnyCPU/x86/x64 的属性求值与实编通过，架构和输出目录不变。

每项均需先写失败回归（原 tasks 1.2–1.4），再实施。


## 客户端验证确认（2026-12-03）

| 编号 | 级别 | 内容 | 证据 |
|---|---|---|---|
| C1 | P1 | `slk` 打包模式下 `JassApi.CreateUnit` 对 `hfoo` 返回 0，`nativeUnits=0`；`obj` 模式下 AOT 与 JIT 均正常（`nativeUnits=2`、生命 840）。`Run.cs` 在 Release 固定用 `slk`，故 AOT 生产路径受影响。**已由 `unify-pack-mode-obj` 统一改为 `obj`** | 四组对照：JIT+slk 失败、JIT+obj 通过、AOT+slk 失败、AOT+obj 通过 |
| C2 | P2 | `run` 自动启动前不检查已运行客户端；旧实例占用 DirectX 导致新实例弹「无法初始化 DirectX」、地图脚本不执行。已立 `close-running-client-before-launch` 提案 | 多次客户端验证复现 |

## 已排除的误报（探针实测）

- “实体 Id 复用后旧引用 `==` 新实体”：Friflo 3.6.0 下为 False，旧引用 `IsNull` 为 True。
- “`ForEachEntity` 回调抛异常后同 archetype 的结构变更被永久拒绝”：之后 `AddTag`/`AddComponent` 正常。
