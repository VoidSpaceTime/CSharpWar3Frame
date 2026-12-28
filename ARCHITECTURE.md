# Architecture

## Pattern Overview

**Overall:** ECS + OOP hybrid modding framework running C# game logic inside a Warcraft III 1.27a process. Friflo.Engine.ECS is the single source of runtime truth; native War3 calls are confined to dedicated Native/Execution systems; a CLI build pipeline publishes a per-map payload, packs a `.w3x`, and launches the client.

**Key Characteristics:**
- `EntityStore` holds long-lived gameplay state; OOP is reserved for templates, helpers, registries, UI controls, and build orchestration.
- Request-driven workflows: `*Request` / `*Command` components are consumed by `Immediate` systems; only Native/Execution systems call `JassApi` / `DzApi` / `KKApi` / `YDApi`.
- Execution is split into a **Sync tick** (game state + sync transport, `Game.TimeSpan`) and an **Async tick** (UI input dispatch + UI projection, `Game.AsyncTime`); Async → Sync changes go through queues (`UISyncBridge.Send` / `AsyncHelper.Send`).
- Source generators (`SystemGenerator`, `UnitTemplateGenerator`, `SchemaRegistrationGenerator`) emit registration code with incremental record pipelines and marker-type guards.
- Native interop uses version-gated `game.dll` 1.27a offsets (`War3.TypeVersion`), cdecl marshalling, a Jass VM memory wrapper, and named-JASS-function callbacks for all native events (KKWE requires string function-name registration rather than `*ByCode` with `DzAction`).
- Two payload run paths: Native AOT (`[UnmanagedCallersOnly(EntryPoint = "main")]`) and JIT through the C++/CLI host (`BridgeToJIT`).
- Every game project (`Projects/*`) is a class library referencing the framework; the `test` project sets `AssemblyName=project` and is the client validation payload.

## Layers

**CLI Entry (`CSharpWar3Frame/`):**
- Purpose: Parse `run` / `we` / `new` / `multi` and drive `CommandManager`.
- Location: `CSharpWar3Frame/Program.cs`.
- Contains: CommandLine verbs (`-b` JIT / `-r` Release AOT / `-n` noTest / `-c` cache), Serilog setup, `appsettings.yml` load, Ctrl+C cancellation.
- Depends on: `FrameBuild` (`War3FrameBuild`), `CommandLineParser`, `Serilog`, `YamlDotNet`.

**Build Orchestration (`FrameBuild/`):**
- Purpose: Create projects, sync map sources, publish payload (JIT/AOT), pack map (`w2l.exe`, fixed `obj`), launch War3/YDWE, manage processes.
- Location: `FrameBuild/CommandManager/*.cs`, `FrameBuild/Execution/*.cs`, `FrameBuild/Extension/NativePath.cs`, `FrameBuild/ApplicationBuilderExtensions.cs`, `FrameBuild/ConfigPath.cs`.
- Contains: partial `CommandManager` (`Run`, `WE`, `New`, `AssetsBuild`, `SyncW3xFile`), `ProcessRunner` (timeout, cleanup scope, optional env vars), `BuildWorkspace` (staging + atomic promotion/rollback), `ContentHasher`, `WeMarker` (content-hash `.we`), `ClientProcessProbe`, `NativePath.Shorten` (8.3 short path with fallback).
- Depends on: `War3Frame` (asset manifest types), `FastMDX`, `Vendor/w3x2lni`, `Vendor/we`, `NAudio`, `ini-parser`, `Microsoft.CodeAnalysis.CSharp` (script callback generation), `Serilog`, `YamlDotNet`.

**Native Host Bridge (`BridgeToJIT/`):**
- Purpose: JIT-path host DLL loading `project.dll` in an isolated `AssemblyLoadContext` and invoking `War3Frame.Game.BridgeMain`.
- Location: `BridgeToJIT/BridgeEntry.cpp`, `dllmain.cpp`, `BridgeToJIT.vcxproj`.
- Depends on: .NET runtime hosting (`Ijwhost.dll`), `project.dll`.

**Runtime Framework (`War3Frame/`):**
- Purpose: ECS runtime, native facade, systems/helpers, template registries, Sync/Async context, Sync transport, UI core.
- Location: `War3Frame/`.
- Contains: `initialization/` (`ECSInit`, `War3Init`, `NativePlayerEventBridge`), `Library/JassVM/` (`War3`, `JassVM`, `Native`, `FastcallThunk`), `Library/Api/` (`JassApi`, `DzApi`, `KKApi`, `KKPRApi`, `YDApi`), `Src/Components/`, `Src/Systems/` (incl. `Native/`), `Src/Helpers/`, `Src/TemplateInit/`, `Src/Core/Sync/` (`SyncHelper`, `AsyncHelper`, `SyncBatch`, `UISyncBridge`), `Src/Core/UI/` (`UIInput`, `UIInputQueue`, `UIKey`, `UIComponent`, `UIContainer`, `UILayout`, `UIContext`, `UIKit`, `FrameHelper`, `FrameEventRouter`, `UILoader`, `UIAdaptive`), `Src/Core/GameContext.cs`.
- Depends on: `Friflo.Engine.ECS` 3.6.0; analyzer reference to `War3Frame.Generator`.
- Used by: all `Projects/*` payloads.

**Source Generators (`War3Frame.Generator/`):**
- Purpose: Emit compile-time registration.
- Location: `War3Frame.Generator/SystemGenerator.cs`, `UnitTemplateGenerator.cs`, `SchemaRegistrationGenerator.cs`.
- Contains: incremental record pipelines (`ForAttributeWithMetadataName` / `CreateSyntaxProvider`), bool-only `isFrameworkCompilation` provider, marker types (`GeneratedSystemRegistrationMarker`, `GeneratedTemplateRegistrationMarker`, `GeneratedSchemaRegistrationMarker`). Validates `[SystemRegister]` (`Immediate` must not implement `ITimedSystem` → `WFGEN003`), event listeners (`[EventListenerSystem]` must be `Interval`, order < 132, no custom interval), `required` members (`WFGEN001`), template duplicate/blank names.
- Depends on: `Microsoft.CodeAnalysis.CSharp`.

**Payload Projects (`Projects/demo`, `Projects/test`, `Projects/Regression`):**
- `demo` / `test`: per-map C# logic shipped in the `.w3x`; entries, templates, client scenarios, maps.
- `test` client scenarios include `GameplayVerticalSliceScenario` (templates → move → cast/channel → buff → death/reborn → pool → item → UI click/key) and `MultiplayerProbeScenario` (`mpv` prefix sync probe).
- `Regression`: SDK/build/generator/runtime regression host and `perf` baseline (`PerformanceBaseline.cs`); .NET 10 console, links `Projects/test/Scripts/Process/*.cs` as `existing` scenarios.

**Model Tooling (`FastMDX/`, `ModelFormat/`):**
- Purpose: MDX/MDL parsing (incl. text MDL FormatVersion 800), texture normalization CLI.

**Vendor Tools (`Vendor/`):**
- Purpose: third-party tools (`w3x2lni/w2l.exe`, `we` with KKWE/YDWE) used by `FrameBuild`.

## Data Flow

**System auto-registration:**
1. Mark system `[SystemRegister(SystemKind.Interval|Immediate, order)]` (event listeners add `[EventListenerSystem]`).
2. `SystemGenerator` emits `Game.SystemRegistration.g.cs`; `SchemaRegistrationGenerator` emits `ProjectSchemaRegistration.Register()`.
3. `Game.ECSInit()` calls `RegisterGeneratedSystems()`; missing generator fails compile via marker `typeof(...)` references.
4. `TimedSystemRoot` wraps each system in `SystemGroup` + `TimerInfo` (Immediate runs every tick).

**Tick model (Sync vs Async):**
1. `Game.War3Init()` initializes players/alliance snapshot, preset entities, event bridge, SyncHelper, UI native registration, and starts paired timers (`War3NativeBootstrap.StartTimers`): `TICK_RATE=0.01s` Sync tick, `ASYNC_TICK_RATE=0.02s` Async tick.
2. `SyncTick`: `GameContext.EnterSync()` → `SyncHelper.DispatchInbox()` → `UISyncBridge.Flush(Store)` → `Root.Update(tick)` → `TimeSpan += TICK_RATE` → `Game.Tick`.
3. `AsyncTick`: `GameContext.EnterAsync()` → `AsyncTime += delta` → `UIInput.Pump(AsyncTime)` → `UIInput.ProjectAll()`.
4. Async context direct access to `Game.Store`, `Game.Root`, `TimedSystemRoot.Update`, `SyncHelper.Store/Dispatch*` / `UISyncBridge.Flush` is rejected by `GameContext.RequireSync()`; UI/Frame local APIs and enqueue paths remain available.

**Native event callbacks → queue:**
- All native input callbacks only read event data and enqueue into `UIInputQueue` / `SyncHelper._inbox`; never mutate ECS directly.
- `SyncHelper.OnSyncReceived` enters Async scope, splits `||` batches, writes to the 256-message inbound queue; next Sync tick dispatches per message with exception isolation.
- `UIInput` native callbacks filter window active / chat box open (keys), then enqueue raw inputs dispatched in Async tick.

**Request → Native execution (unit creation):**
1. `UnitTemplate.Create` adds `UnitCreateNativeRequest` + `UnitLifeState` + `Position`.
2. `UnitCreateNativeSystem` (Immediate) consumes request; on `CreateUnit` 0-handle it keeps entity without `UnitNative` and removes request with diagnostic.
3. `UnitNativeState.InitializeFull/NormalizeMax` unifies native max life/mana to `FullScale = 10000` (matches `current/final × 10000` projection).
4. Lifecycle transitions via `UnitLifecycleTransitionSystem` → `UnitRemoveNativeSystem` / `UnitLifecycleDisposeSystem` (single dispose path).

**Move / Cast:**
1. Business layer writes `MoveCommand`; `MoveSystem` advances distance/outcome; `UnitMoveNativeSystem` issues native order; arrival/interruption emits `MoveOutcome` consumed by `MoveToTaskSystem` / `MoveToCastSystem`.
2. `CastRequestSystem` validates range/cost/ownership; `CastingSystem` advances cast point → commit cost + `OnEffect` → channel/backswing → finished; `ChannelingSystem` ticks channel and interrupts on target loss/death/control; effects settle in orders 100–130 (`AbilityEffectSystems`).

**Native state projection (Compare-Sync):**
- `UnitNativeSyncRegistry` declares projected attributes (health/mana); `UnitNativeSystem` (0.03125s) compares against `UnitNativeSyncSnapshot`, applies meaningful diffs, and reads native position back into `Position`.
- Other domains use Dirty-Driven (`EffectDirty`, `AttrDirty`, `PlayerDirty`) or one-shot `*NativeRequest`.

**Sync transport:**
- Send: `AsyncHelper.Send` → per-prefix queue (cap 64, drop oldest) → `SyncFlushSystem` (`Immediate, order 250`) runs every Sync tick; merges messages with `||` up to 512 chars, per-prefix min interval 0.07s (rate stamp persists after queue drains); single >512 message sent as-is.
- Receive: `SplitPayload` splits `||` and skips empty; `Dispatch`/`EnqueuePayload` validate single-message structure with `TryDecode` (non-empty fields, no empty fields; `TryDecode*` non-throwing; `Decode`/`DecodeFloat` log once and return empty/0 on invalid input); malformed messages dropped with diagnostic.

**UI input & layout:**
- Keyboard: `EnableKeyEvents=true` registers 94 keys via `DzTriggerRegisterKeyEvent(realTrigger, key, 1/0, false, funcName)` inside a trigger action; callbacks filter `DzIsWindowActive() && !DzIsChatBoxOpen()`, read `DzGetTriggerKey/KeyPlayer`, enqueue `KeyDown/KeyUp`.
- Pointer/move/wheel/resize: string function-name APIs (`DzTriggerRegisterMouseEvent`, `MouseMoveEvent`, `MouseWheelEvent`, `WindowResizeEvent`) with named JASS callbacks (`War3.GetOrCreateNamedCodeName`), `sync=false`, registered from a bootstrap trigger action deferred to first Sync tick. Coordinates normalized from `DzGetMouseXRelative/ClientWidth` (float division) into 4:3 logical space.
- Dispatch: `UIInput.Pump` drains `UIInputQueue` on Async tick; `KeyDown/KeyUp` dispatch to `UIContext` events (local player only, exceptions isolated); pointer dispatch updates capture/hover/double-click per `UIContext`.
- Layout/projection: `UIComponent` properties mark context layout dirty; `FlushLayout` resolves dirty queue only (no full tree traversal when clean); Rebuild only when dirty; hit testing reads `UIHitRegistry` per context; `Project` only calls native setters when values differ from projected state.
- `UIInput.ResetDispatch` clears input state; `UIContext.ResetForTests` clears hits/layout/input state for isolated tests.

**Template authoring:**
- `[UnitTemplate]` / `[AbilityTemplate]` / `[ItemTemplate]` classes implement `Configure`; `UnitTemplateGenerator` emits registrations; registries reject duplicate/blank names; inline item abilities use reserved prefix.

**Build → map → run:**
1. `run <project>` builds map copy/publish (`dotnet publish`, JIT Debug or AOT Release) in parallel with map staging; fixed pack mode `obj`.
2. `w2l.exe` packs map into `Maps/Test/<project>.w3x` (staged then atomic promote); `.we` marker uses content hash of map + project `w3x/`.
3. Launch through `YDWEConfig.exe -launchwar3 -window` if present (process-only cleanup on timeout; does not kill started client), else direct `war3.exe -window -loadfile`.
4. Callback DLL path uses `NativePath.Shorten` (8.3 short name with fallback) to tolerate non-ASCII build directories.

**Verification paths:**
- SDK: `dotnet build Projects/Regression/Regression.csproj -c Release` + `dotnet .../War3Frame.Regression.dll [group]`; groups `generator`, `correctness`, `build`, `runtime`, `existing`; CI `eng/ci.ps1` runs generator/correctness/build.
- Performance: `dotnet .../War3Frame.Regression.dll perf` → `PERF` lines for attr-calc, buff-duration, spatial-grid-rebuild, spatial-circle-query, ui-layout (baseline only, no thresholds).
- Client: `run test -b` (JIT) / `run test -r` (AOT); map `War3Frame Test` (2 players); log `%TEMP%\war3frame-client-<pid>.log`; vertical slice outputs `SLICE PASS ...` / `SLICE DONE PASS`; multiplayer probe outputs `MPV-SEND`/`MPV-RECV`/digest.

## Key Abstractions

**`Game` (static):**
- Global facade exposing `Store`, `Root`, `War3Init()`, `ECSInit()`, `Tick` event, `TimeSpan`, `AsyncTime`, `DefaultCorpseDuration`; per-project entry redeclares partial `Game`.

**`GameContext`:**
- Sync/Async/Neutral execution context guards: `RequireSync()` rejects Async access to synchronous state and shared helpers; UI local APIs remain usable in Async.

**`TimedSystemRoot` / `ITimedSystem`:**
- `SystemRoot` subclass scheduling per-system interval; Immediate systems run each tick; `Update` requires Sync context.

**System registration attributes:**
- `SystemRegisterAttribute` (`SystemKind`, order) for all systems; `EventListenerSystemAttribute` for event listeners (`Interval`, order < 132, default cadence); `EventCleanupSystem` order 132 is the cleanup boundary and `TriggerEventMarker` keeps event entities traceable.

**`War3` / JassVM:**
- Native interop facade: version-gated pointers (`SelectVersion`), cdecl dispatch (`CallNative` rejects null args, supports int/nint/float/bool/string/Action/DzAction), JASS VM memory access, fastcall thunk for handle refs, named JASS function cache (`CreateNamedNativeCode` / `GetOrCreateNamedCodeName`) with delegate reuse. Named JASS function names (`CreateJassFunction`) and registration strings retained by native APIs (`GetPersistentNativeString`) must live in unmanaged persistent buffers, because native code keeps those pointers beyond the call and .NET GC would otherwise invalidate them.
- `JassVM.GetHandleReference/SetHandleReference` bounds/zero guards; fastcall non-x86 throws `PlatformNotSupportedException`.

**Sync/Async core:**
- `SyncHelper`: prefix handler map vs native registration set (`TryRegisterNativePrefix`), inbound queue (256, drop oldest), outbound queue (64/prefix), rate-limited `FlushDue`, `SyncBatch` codec, non-throwing decode helpers, local-handler fallback if trigger creation fails.
- `UISyncBridge`: `Consume(prefix, handler)` registers consumer and native prefix; `Send` queues into `AsyncHelper`; `Flush` creates `UISyncRequest`; `UISyncResolveSystem` dispatches with exception isolation and deletes request.
- `SyncFlushSystem` (`Immediate, order 250`) drives flushes each Sync tick.

**UI core:**
- `UIInput`: event-driven key + pointer/wheel/move/resize registration, `EnableKeyEvents` (default false), `KeyDown/KeyUp` static facade, `IsKeyDown` (DzIsKeyDown when available), `Pump`/`ProjectAll`, window/chat filtering.
- `UIComponent` / `UIContainer` / `UILayout` / `UIKit`: OOP control tree, dirty layout queue, layer hosts (`Background..Tooltip`), hit registry per `UIContext`, capture/hover/double-click state per context, deferred native projection (`Alpha`/`Text` written in Async projection).
- `FrameHelper` / `FrameEventRouter`: typed Frame API wrappers; `OnEvent` callback router caches stable dispatch delegates per `(frame,eventId)` and cleans up on `Destroy`.

**Native state & creation guards:**
- `UnitNativeState` (`FullScale = 10000`), `UnitNativeSyncRegistry` projection spec table.
- `HandleHelper` / `NativeEntityIndex` ignore null/0 handles; creation systems (`UnitCreateNativeSystem`, `EffectNativeSystem`, `UIInput.TryCreateTrigger`, `NativePlayerEventBridge`, `SyncHelper.Initialize`, `PresetEntityAdoption`, `War3NativeBootstrap`) guard 0 handles with diagnostics/degrade/throw as appropriate.

**Templates / spec builders:**
- `UnitTemplate` / `AbilityTemplate` / `ItemTemplate` registries (Ordinal dictionaries) populated by generator; fluent builders `UnitSpecBuilder`, `ItemSpecBuilder`, `AbilitySpecBuilder`, `EffectChainBuilder` write spec components via `BuildTo(entity)`.

**`CommandManager` / `ProcessRunner`:**
- `CommandManager` partial classes orchestrate build verbs; `ProcessRunner` executes child processes with timeout, output draining (bounded tail), cleanup scope (`ProcessTree` vs `ProcessOnly`), optional environment variables; `BuildWorkspace` stages map/publish and promotes atomically with rollback.

## Entry Points

**CLI:** `CSharpWar3Frame/Program.cs` — verbs `run`/`we`/`new`/`multi`, options `-b`/`-r`/`-n`/`-c`, Ctrl+C cancellation.

**Framework init:** `War3Frame/initialization/ECSInit.cs` (`Game.ECSInit` creates store/root, registers generated systems/schema) and `War3Init.cs` (`Game.War3Init` creates players, adopts presets, initializes event bridge/sync/UI, starts paired timers).

**Payload entries:** `Projects/demo/Program.cs`, `Projects/test/Program.cs` — `AotMain` (`[UnmanagedCallersOnly]`) and `BridgeMain` (invoked by `BridgeToJIT`), both call `Game.ECSInit` → scenarios → `Game.War3Init`.

**Bridge host:** `BridgeToJIT/BridgeEntry.cpp` exports `main()` to load `project.dll` and invoke `War3Frame.Game.BridgeMain`.

**Generators:** `War3Frame.Generator/{SystemGenerator,UnitTemplateGenerator,SchemaRegistrationGenerator}.cs` run as analyzers on `War3Frame`/project compilation.

## Error Handling

**Strategy:** Fail closed at native boundary; explicit diagnostics and degrade paths for optional native capabilities; tests assert invariants.

- Native addresses version-gated; unresolved returns 0; `EnsureNativeFunctionAvailable` throws `InvalidOperationException` before call.
- `CallNative` rejects null args with `ArgumentException` naming index; `DzAction`/`Action` callback dispatch validates register type/index and reports safety issues; named callback cache avoids host limit (~64 functions).
- Zero-handle guards: `HandleHelper`/`NativeEntityIndex` ignore null/0; unit/effect creation skips invalid handles; UI/event-bridge/sync/preset/timer paths skip/degrade/warn; timer creation failure destroys created timers and throws so `War3Init` rolls back.
- Sync decode/input trust boundary: `TryDecode*` never throw; `Decode`/`DecodeFloat` log once and return empty/0; malformed inbound messages dropped; handler exceptions isolated and logged.
- Async boundary: `GameContext.RequireSync()` rejects Async access to `Game.Store`/`Game.Root`/`TimedSystemRoot.Update`/SyncHelper state/Dispatch/UISyncBridge.Flush; `War3Init` validates Sync context and rolls back `_war3Initialized` on failure.
- UI input: per-callback exceptions isolated; root destruction during batch stops remaining dispatch safely; capture cleared in `finally`; key callbacks filter window inactive/chat open.
- Build pipeline validates exit codes, process timeouts/cancellation, staging rollback, config validation (`appsettings.yml`); launcher timeout keeps started client, direct mode verifies files.
- Client validation scenarios print `PASS`/`FAIL`; vertical slice uses per-step timeout and logs `SLICE FAIL` without crashing other scenarios; SDK tests use `Check.That` throwing `InvalidOperationException`.

## Cross-Cutting Concerns

**Logging:** Serilog console sink for `FrameBuild`; runtime uses `Console.WriteLine` diagnostics (often once per category via `WarnOnce`); client log tee writer writes `%TEMP%\war3frame-client-<pid>.log`; `perf` outputs `PERF` lines; regression outputs `PASS`/`FAIL` and `Executed`.

**Caching:** `FourCc` caches; `SyncHelper` `_lastFlush` timestamps; named JASS code caches (`NamedNativeCodeCache`/`NamedCodeNameCache`); `UnitNativeSyncSnapshot` avoids redundant native sets; `UILayout` dirty queues and projection state caches.

**Storage:** No persistence layer (no save/load). Build artifacts in `.temp/` (git-ignored); packed maps in `C:/Games/war3/Maps/Test/`; `appsettings.yml` holds machine paths.

**Config:** `appsettings.yml` → `ConfigPath` (`war3`, `pwd`, `we`, `w3x2lni`, `assets`); copied with `PreserveNewest`; defaults generated on first run. `Vendor/we/bin/EverConfig.cfg` controls windowed launch (`LaunchWindowed=1`, `LaunchFullWindowed=0`).

**Threading:** Game loop is single-threaded inside War3 timers; native event callbacks only read and enqueue. Build pipeline uses parallel tasks for staging/publish, with explicit await and exit-code validation.

**Test/build host:** `Projects/Regression` targets net10.0; `Projects/test` targets net10.0/win-x86; generated analyzes reference marker types; CI on Windows runs `eng/ci.ps1`.
