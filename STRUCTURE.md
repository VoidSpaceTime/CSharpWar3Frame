# Codebase Structure

## Directory Layout

```
CSharpWar3Frame/
├── CSharpWar3Frame.slnx      # Solution file (.slnx XML)
├── AGENTS.md                 # Repo governance: OpenSpec design→review→implement→test→summarize→commit
├── README.md                 # 自用快速上手 / 环境 / 验证 / 已知限制
├── ARCHITECTURE.md           # 架构分层、数据流与关键抽象
├── STRUCTURE.md              # 本文件：目录结构与代码位置
├── GAMEPROCESSOR_REFACTOR.md # ⚠️ DEPRECATED — abandoned refactor notes, not current code
├── CSharpWar3Frame/          # CLI tool (console exe): run / we / new / multi verbs
├── FrameBuild/               # War3FrameBuild library: build orchestration, commands, templates
├── War3Frame/                # Runtime framework: ECS runtime, native interop, authoring surface
├── War3Frame.Generator/      # Roslyn source generators: system / template / schema registration
├── BridgeToJIT/              # C++/CLI host DLL for the JIT payload run path
├── FastMDX/                  # MDX/MDL model parser library
├── ModelFormat/              # Standalone console: model texture extraction/normalization
├── Projects/                 # Payload projects and SDK regression host
│   ├── demo/                 # Demo project template (source for `new <name>`)
│   ├── test/                 # Client validation project (AssemblyName=project)
│   └── Regression/           # SDK/构建回归宿主（generator / correctness / build / runtime / existing）
├── eng/                      # Local CI scripts (`eng/ci.ps1`)
├── .github/workflows/        # GitHub Actions (`ci.yml` runs generator/correctness/build)
├── openspec/                 # OpenSpec governance: proposals, specs, archive
├── Vendor/                   # Third-party tools: w3x2lni, we (World Editor / YDWE / KKWE)
├── .temp/                    # Build scratch (git-ignored)
└── tooling/IDE dirs          # .codegraph .codex .cortexkit .claude .omo .opencode .sisyphus .idea .vs .vscode
```

## Directory Purposes

**`CSharpWar3Frame/`:**
- Purpose: CLI entry point parsing `run <name>`, `we <name>`, `new <name>`, `multi [count]`.
- Contains: `Program.cs`, console project file, `Properties/Resources.resx`.
- Key files: `CSharpWar3Frame/Program.cs`, `CSharpWar3Frame/CSharpWar3FrameConsole.csproj`.

**`FrameBuild/`:**
- Purpose: Build orchestration library (`War3FrameBuild`): project creation, w3x sync, payload publish, map packing, War3/WE launch, process execution.
- Contains: partial `CommandManager` commands (`Run`, `WE`, `New`, `AssetsBuild`, `SyncW3xFile`), `Execution/` (`ProcessRunner`, `BuildWorkspace`, `ContentHasher`, `WeMarker`, `ClientProcessProbe`), `Extension/` (`NativePath` 8.3 短路径等), `Template/` scaffolds.
- Key files: `FrameBuild/CommandManager/Run.cs`, `FrameBuild/Execution/ProcessRunner.cs`, `FrameBuild/Execution/BuildWorkspace.cs`, `FrameBuild/ApplicationBuilderExtensions.cs`, `FrameBuild/ConfigPath.cs`.

**`War3Frame/`:**
- Purpose: Runtime framework — ECS store/root, native interop facade, components, systems, helpers, template registries, sync/UI core.
- Contains: `initialization/`, `Library/`, `Src/`, `Docs/`, `Properties/`.
- Key files: `War3Frame/initialization/ECSInit.cs`, `War3Frame/initialization/War3Init.cs`, `War3Frame/War3Frame.csproj`.

**`War3Frame/Library/JassVM/`:**
- Purpose: `War3` static facade — Jass VM memory access, native function table, cdecl marshalling, console allocation, version detection, named JASS callback cache.
- Contains: `JassVM.cs`, `Native.cs`, `FastcallThunk.cs`, `Console.cs`, `TypeVersion.cs`, `War3Helpers.cs`, `Storm.cs`.
- Key files: `War3Frame/Library/JassVM/Native.cs` (`CallNative`, `CreateNativeCode`, `GetOrCreateNamedCodeName`), `War3Frame/Library/JassVM/JassVM.cs`.

**`War3Frame/Library/Api/`:**
- Purpose: Typed static wrappers over War3 native functions.
- Contains: `JassApi.cs`, `DzApi.cs`, `KKApi.cs`, `KKPRApi.cs`, `YDApi.cs`, `Blizzard.cs`, `JassType.cs`, `Extension.cs`.
- Key files: `War3Frame/Library/Api/JassApi.cs`, `War3Frame/Library/Api/DzApi.cs`.

**`War3Frame/Src/Components/`:**
- Purpose: Friflo ECS components, tags, link components, relations, enums — semantic truth model.
- Contains: domain subfolders (`Ability/`, `Attribute/`, `Unit/`, `Item/`) plus root files (`Item.cs`, `MoveCommand.cs`, `Effects.cs`, `Buff.cs`, `Damage.cs`, `CastState.cs`, `Time.cs`, `Player.cs`, `Settlement.cs`, `LevelExperience.cs`, `AuraDomain.cs`, `Combat.cs`).
- Key files: `War3Frame/Src/Components/Unit/Units.cs`, `War3Frame/Src/Components/Attribute/Attribute.cs`, `War3Frame/Src/Components/MoveCommand.cs`, `War3Frame/Src/Components/Ability/Ability.cs`.

**`War3Frame/Src/Systems/`:**
- Purpose: ECS systems advancing state and emitting requests/outcomes. All systems carry `[SystemRegister(...)]`.
- Contains: domain subfolders (`Ability/`, `Attribute/`, `Item/`, `Native/`, `Time/`, `Unit/`) plus root systems (`AuraSystem.cs`, `BuffSystem.cs`, `EffectRuntimeSystem.cs`, `LevelExperienceSystem.cs`, `SpatialGridSystem.cs`, `SyncFlushSystem.cs`, `TimedSystemRoot.cs`, `SystemRegisterAttribute.cs`).
- Key files: `War3Frame/Src/Systems/TimedSystemRoot.cs`, `War3Frame/Src/Systems/Ability/CastingSystem.cs`, `War3Frame/Src/Systems/Unit/MoveSystem.cs`, `War3Frame/Src/Systems/Native/UnitNativeSystem.cs`.

**`War3Frame/Src/Systems/Native/`:**
- Purpose: The only layer allowed to execute War3 native side effects (native-call layering rules).
- Contains: `UnitCreateNativeSystem.cs`, `UnitNativeSystem.cs`, `UnitNativeState.cs`, `UnitNativeSyncRegistry.cs`, `UnitRemoveNativeSystem.cs`, `UnitMoveNativeSystem.cs`, `UnitRebornNativeSystem.cs`, `UnitNativeRequestSystems.cs`, `ItemCreateNativeSystem.cs`, `EffectNativeSystem.cs`, `PlayerNativeSystem.cs`, `PresetEntityAdoption.cs`, `War3NativeBootstrap.cs`.
- Key files: `UnitNativeSyncRegistry.cs`, `UnitNativeState.cs`, `War3NativeBootstrap.cs`.

**`War3Frame/Src/Helpers/`:**
- Purpose: OOP authoring and workflow helpers — write ECS intent, do not own long-lived native semantics.
- Contains: `AbilityHelper*.cs`, `AbilitySpecBuilder.cs`, `AttributeHelper.cs`, `AuraHelper.cs`, `AuraBinder.cs`, `BuffHelper.cs`, `ControlHelper.cs`, `EffectHelper.cs`, `EffectChainBuilder.cs`, `EffectFormulaRegistry.cs`, `GroupHelper.cs`, `ItemHelper.cs`, `ItemCompanionAbilityHelper.cs`, `ItemSpecBuilder.cs`, `ModifyHelper.cs`, `PlayerHelper.cs`, `SpatialGrid.cs`, `TargetFilterRegistry.cs`, `UnitHelper.cs`, `UnitSpecBuilder.cs`, `FourCc.cs`, `Trigger/*`, plus `Native/HandleRefHelper.cs`.
- Key files: `EffectHelper.cs`, `UnitHelper.cs`, `UnitSpecBuilder.cs`, `GroupHelper.cs`.

**`War3Frame/Src/TemplateInit/`:**
- Purpose: Declarative template system — attributes, interfaces, registries consumed by `UnitTemplateGenerator`.
- Contains: `UnitTemplateAttribute.cs` (`GeneratedTemplateRegistrationMarker` guard), `AbilityTemplateAttribute.cs`, `ItemTemplateAttribute.cs`, `InlineItemAbilityTemplate.cs`.

**`War3Frame/Src/Core/`:**
- Purpose: Cross-cutting runtime support.
- Contains:
  - `Sync/`: `SyncHelper.cs` (prefix handlers, inbound queue, batch/rate-limited send, Base36 entity tokens, non-throwing decode), `AsyncHelper.cs`, `SyncBatch.cs` (`||`/`|` codec), `UISyncBridge.cs`.
  - `UI/`: `UIInput.cs` (event-driven key + pointer/wheel/move/resize registration, Async tick pump, `IsKeyDown`), `UIInputQueue.cs`, `UIKey.cs`, `UIComponent.cs`, `UIContainer.cs`, `UIContext.cs`, `UIHitRegistry.cs`, `UILayout.cs`, `UIKit.cs`, `UILoader.cs`, `FrameHelper.cs`, `FrameEventRouter.cs`, `UIAdaptive.cs`, `UIAnchor.cs`, `UITheme.cs`, `UIPointer.cs`, `UILayer.cs`.
- Key files: `War3Frame/Src/Core/Sync/SyncHelper.cs`, `War3Frame/Src/Core/UI/UIInput.cs`, `War3Frame/Src/Core/UI/UIComponent.cs`.

**`War3Frame.Generator/`:**
- Purpose: Compile-time registration code with Roslyn incremental pipelines (records, no whole `Compilation` in `RegisterSourceOutput`).
- Contains: `SystemGenerator.cs` (`[SystemRegister]`, `[EventListenerSystem]` validation, `WFGEN003` etc.), `UnitTemplateGenerator.cs` (`Unit/Ability/Item` template registries), `SchemaRegistrationGenerator.cs` (`ProjectSchemaRegistration`).
- Markers: `GeneratedSystemRegistrationMarker`, `GeneratedSchemaRegistrationMarker`, `GeneratedTemplateRegistrationMarker` guard missing-generator builds.

**`BridgeToJIT/`:**
- Purpose: C++/CLI (net10.0, Win32) host DLL loading `project.dll` in an isolated `AssemblyLoadContext` and invoking `War3Frame.Game.BridgeMain`.
- Contains: `BridgeEntry.cpp`, `dllmain.cpp`, `pch.h`, `framework.h`, `.vcxproj`.

**`FastMDX/` & `ModelFormat/`:**
- Purpose: MDX/MDL parsing (including text MDL FormatVersion 800), model texture normalization CLI.
- Contains: `FastMDX/src/**` (parsers, objects, MDX), `ModelFormat/Program.cs`.

**`Projects/test/`:**
- Purpose: Client validation payload (`AssemblyName=project`).
- Contains: `Program.cs` (AOT `AotMain` + bridge `BridgeMain`), `Assets/*.cs`, `Scripts/Template/*` (`Unit.cs`, `Ability.cs`, `Item.cs`), `Scripts/Process/*` scenarios (attribute/cast/control/cost/damage/item/query/skill/trigger/UI/unit lifecycle), `GameplayVerticalSliceScenario.cs` (自动垂直切片), `MultiplayerProbeScenario.cs` (`mpv` 双客户端同步探针), `w3x/` map sources (2 玩家地图 `War3Frame Test`).
- Key files: `Projects/test/Program.cs`, `Projects/test/Scripts/Process/GameplayVerticalSliceScenario.cs`, `Projects/test/w3x/table/w3i.ini`.

**`Projects/Regression/`:**
- Purpose: SDK / build / generator / runtime regression host (CLI `War3Frame.Regression.dll [group]`).
- Contains: `Program.cs` (groups: `generator`, `correctness`, `build`, `runtime`, `existing`; `perf` baseline mode), `CompilationTest.cs`, `BuildRegression.cs`, `GeneratorRegression.cs`, `RuntimeCorrectnessRegression.cs`, `BacklogRuntimeRegression.cs`, `DomainRegression.cs`, `RuntimeRegression.cs`, `NativeProjectionRegression.cs`, `IntegrationRegression.cs`, `Item*Regression.cs`, `UnitRebornPoolRegression.cs`, `DamagePostProcessRegression.cs`, `JassVmNativeArgsRegression.cs`, `NativeBridgeCompletionRegression.cs`, `TextMdlRegression.cs`, `FrameEventRegression.cs`, `HandleRefFastcallRegression.cs`, `LauncherLifecycleRegression.cs`, `StartupRegression.cs`, `PerformanceBaseline.cs`.
- Key files: `Projects/Regression/Program.cs`, `Projects/Regression/BacklogRuntimeRegression.cs`, `Projects/Regression/PerformanceBaseline.cs`, `Projects/Regression/README.md`.

**`eng/` & `.github/`:**
- Purpose: CI. `eng/ci.ps1` builds `Projects/Regression` (Release) and runs `generator`, `correctness`, `build`; `.github/workflows/ci.yml` runs it on Windows.
- Commands: `powershell -NoProfile -ExecutionPolicy Bypass -File eng/ci.ps1`.

**`openspec/`:**
- Purpose: OpenSpec governance artifacts — active changes, current specs (`openspec/specs/`), archive (`openspec/changes/archive/`).
- Key files: `openspec/README.md`, `AGENTS.md`.

## Key File Locations

**Entry Points / Init:**
- `CSharpWar3Frame/Program.cs` — CLI verb dispatch.
- `War3Frame/initialization/ECSInit.cs` — `Game.ECSInit()` creates `EntityStore` + `TimedSystemRoot`; `RegisterGeneratedSystems()`; marker `typeof(GeneratedSystemRegistrationMarker)` / `GeneratedSchemaRegistrationMarker`.
- `War3Frame/initialization/War3Init.cs` — `Game.War3Init()`: 玩家、预置实体、事件桥、Sync、UI、成对计时器（SyncTick / AsyncTick）。
- `War3Frame/initialization/War3Init/NativePlayerEventBridge.cs` — 玩家单位被攻击事件桥（trigger/condition 零句柄保护）。
- `Projects/demo/Program.cs`, `Projects/test/Program.cs` — payload entries.
- `BridgeToJIT/BridgeEntry.cpp` — JIT host `main()`.

**Sync / Execution:**
- `War3Frame/Src/Core/Sync/SyncHelper.cs` — 前缀注册、发送队列/限流（0.07s）、入站队列（256）、批量刷新、非抛解码（`TryDecode` / `TryDecodeFloat` / `TryDecodeInt` / `TryDecodeEntity`）、失败丢弃并记录。
- `War3Frame/Src/Core/Sync/SyncBatch.cs` — `||` 外层 / `|` 内层编解码（512 字符/64 条上限）。
- `War3Frame/Src/Core/Sync/UISyncBridge.cs` — UI 请求桥（Consume/Send/Flush/Dispatch，投递 Phase）。
- `War3Frame/Src/Systems/SyncFlushSystem.cs` — `Immediate, order 250` 每 Sync tick 刷新到期同步队列。
- `War3Frame/Src/Core/GameContext.cs` — Sync/Async/Neutral 上下文守卫。

**UI / Input:**
- `War3Frame/Src/Core/UI/UIInput.cs` — 键盘（94 键，字符串函数名回调）与指针/移动/滚轮/缩放事件注册（trigger action、具名 JASS 回调、`sync=false`、首个 Sync tick 延迟注册）、`Pump`、`ProjectAll`、`IsKeyDown`。
- `War3Frame/Src/Core/UI/UIInputQueue.cs` — 原始输入队列（鼠标/键盘/resize）。
- `War3Frame/Src/Core/UI/UIComponent.cs` / `UIContainer.cs` / `UILayout.cs` — 控件树、布局脏队列、命中测试、延迟投影。
- `War3Frame/Src/Core/UI/UIKit.cs` — `UILayer` 宿主树与面板层。
- `War3Frame/Src/Core/UI/UIKey.cs` — 94 键 `UIKey` 与 `UIKeyEvent`。

**Runtime Systems / Native:**
- `War3Frame/Src/Systems/TimedSystemRoot.cs` — per-system interval scheduling (Immediate 0 = every tick; `Update` requires Sync context).
- `War3Frame/Src/Systems/Native/UnitNativeState.cs` — 原生生命/法力上限统一 10000（`InitializeFull` / `NormalizeMax`）。
- `War3Frame/Src/Systems/Native/UnitNativeSystem.cs` — Compare-Sync 属性投影 + 原生位置回写。
- `War3Frame/Src/Systems/Native/UnitCreateNativeSystem.cs` / `EffectNativeSystem.cs` — 原生创建 0 句柄防护。
- `War3Frame/Src/Systems/Native/War3NativeBootstrap.cs` — `StartTimers` 成对创建/启动计时器，0 句柄回滚。
- `War3Frame/Src/Systems/Native/PresetEntityAdoption.cs` — 预置单位/可破坏物枚举（world/group 0 句柄保护）。
- `War3Frame/Src/Helpers/Native/HandleRefHelper.cs` — `HandleAdd/HandleRemove` 忽略 null/0。
- `War3Frame/Src/Systems/Ability/CastingSystem.cs` — 施法/移动/引导工作流。
- `War3Frame/Src/Systems/Ability/AbilityEffectSystems.cs` — 效果结算（弹道/视觉/范围/伤害/治疗/Buff/地面区域）。
- `War3Frame/Src/Helpers/GroupHelper.cs` — 空间查询（所有组合统一排除施法者，除非 `TargetFilter.Self`）。
- `War3Frame/Src/Helpers/ItemHelper.cs` — 物品创建/装备/使用/销毁请求。

**Generators:**
- `War3Frame.Generator/SystemGenerator.cs` — `[SystemRegister]` / `[EventListenerSystem]` 注册与诊断（`WFGEN001` / `WFGEN003`）。
- `War3Frame.Generator/UnitTemplateGenerator.cs` — Unit/Ability/Item 模板注册。
- `War3Frame.Generator/SchemaRegistrationGenerator.cs` — `ProjectSchemaRegistration.Register()`。

**Build / Tests:**
- `FrameBuild/CommandManager/Run.cs` — 构建 + 发布 + 打包（固定 `obj`）+ 启动。
- `FrameBuild/Execution/ProcessRunner.cs` — 子进程超时、清理范围、可选环境变量。
- `FrameBuild/Extension/NativePath.cs` — 8.3 短路径与回退。
- `Projects/Regression/Program.cs` — `War3Frame.Regression.dll [group]`、`perf` 基线入口。
- `Projects/Regression/PerformanceBaseline.cs` — `attr-calc` / `buff-duration` / `spatial-grid-rebuild` / `spatial-circle-query` / `ui-layout`。
- `Projects/test/Scripts/Process/GameplayVerticalSliceScenario.cs` — 客户端自动垂直切片（模板单位→移动→施法/引导伤害→Buff→死亡/复活/入池→物品→UI 点击/键盘）。
- `Projects/test/Scripts/Process/MultiplayerProbeScenario.cs` — 双客户端 `mpv` 同步探针（按 A 发送，接收日志 `MPV-SEND`/`MPV-RECV`/digest）。

## Naming Conventions

**Files:** PascalCase `.cs`; systems end in `System`, helpers in `Helper`, spec builders in `SpecBuilder`, templates in `Template`. Examples: `CastingSystem.cs`, `EffectHelper.cs`, `UnitSpecBuilder.cs`.

**Directories:** PascalCase under `War3Frame/Src/` (`Components/`, `Systems/`, `Helpers/`, `Core/Sync`, `Core/UI`); component/system subfolders by domain (`Ability/`, `Attribute/`, `Unit/`, `Native/`, `Time/`, `Item/`).

**Components:** Structs implementing `IComponent` (data), `ITag` (zero-data markers), `ILinkComponent`/`ILinkRelation` (ownership). Suffixes: `*Event` (fact), `*Request` (one-shot intent), `*Command` (ongoing intent), `*Outcome` (workflow result), `*NativeRequest` (native side effect), `*Dirty` (recompute flag), past-tense tags for internal stages.

**Enums:** explicit members, e.g. `SystemKind.Interval|Immediate`, `UnitLifecyclePhase`, `CastPhase`, `MoveOutcomeType`, `AbilityBehaviorTrigger`, `UILayer`.

## Where to Add New Code

**New system:** `War3Frame/Src/Systems/<Domain>/<Name>System.cs` — derive from `QuerySystem<...>`, implement `ITimedSystem` for custom interval, mark `[SystemRegister(SystemKind.Interval|Immediate, <order>)]`. Event listeners must use `[EventListenerSystem]`, `Interval`, order < 132, and must not implement `ITimedSystem`.

**New component:** `War3Frame/Src/Components/<Domain>/<Name>.cs` — `IComponent`/`ITag`/`ILinkComponent`/`ILinkRelation`; follow message naming (`Event/Request/Command/Outcome/NativeRequest/Dirty`).

**New helper:** `War3Frame/Src/Helpers/<Name>Helper.cs` — write ECS intent only; native side effects go in Native systems.

**New native execution:** `War3Frame/Src/Systems/Native/<Name>NativeSystem.cs` — only layer calling `JassApi`/`DzApi`/`KKApi`/`YDApi` directly; guard 0 handles.

**New War3 API surface:** `War3Frame/Library/Api/<Name>Api.cs` — pointer via `War3.GetNativeFunction`, call via `War3.CallNative`.

**New template:** `Projects/<name>/Scripts/Template/<Name>.cs` — `[UnitTemplate]`/`[AbilityTemplate]`/`[ItemTemplate]`; generator registers it.

**New client scenario:** `Projects/test/Scripts/Process/<Name>Scenario.cs` — 命名 `Initialize(JPlayer)` 会被回归当作 existing 场景自动执行（必须纯 SDK 无副作用）；需要客户端专属时用其他方法名（如 `Register()`）并在 `Program.cs` 显式接入。

**New SDK regression:**
- `Projects/Regression/`：把用例注册到对应组（`generator` / `correctness` / `build` / `runtime`）；运行 `dotnet Projects/Regression/bin/Release/net10.0/War3Frame.Regression.dll [group]`。
- 新增性能场景时在 `PerformanceBaseline.cs` 增加 `Measure(...)` 并在 `Run()` 调用；不进入默认测试组。

**Docs:** 更新 `STRUCTURE.md` / `ARCHITECTURE.md`；自用环境/上手见 `README.md`。每项变更先走 `openspec new change` → 审核 → 实施 → 验证 → 归档。
