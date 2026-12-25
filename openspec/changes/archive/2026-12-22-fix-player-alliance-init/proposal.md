# 提案：War3Init 读取原生玩家联盟初值（D3）

## 元信息

- **Change ID**：`fix-player-alliance-init`
- **提案等级**：`light`
- **复盘强度**：`R1 Focused`
- **状态**：已实施并验证（2026-12-22 用户同意 D3 方案 A）
- **关联**：`framework-design-decisions` D3

## Why

`PlayerHelper.InitializePlayers` 当前把自身以外全部玩家默认写成 Enemy，未读取地图在 WE/原生脚本中配置的玩家联盟关系，导致 ECS 阵营判断与地图实际设置不一致。D3 已裁决采用方案 A：初始化时从原生 `GetPlayerAlliance` 读取一次初值，此后 ECS 为唯一真相。

## What Changes

1. `PlayerAllianceState` 增加内部映射 `FromNativeFlags`：把原生 `ALLIANCE_PASSIVE` / `HELP_REQUEST` / `HELP_RESPONSE` / `SHARED_SPELLS` / `SHARED_VISION` / `SHARED_CONTROL` / `SHARED_ADVANCED_CONTROL` 映射为 ECS 联盟位（PASSIVE=false→Enemy；PASSIVE=true 且任一互助/共享法术为真→Ally；仅 PASSIVE 为真→Neutral；视野/控制/完全控制独立映射）。
2. `War3NativeBootstrap` 增加 `ReadAllianceSnapshot`，在 Native 层读取 16×16 玩家对的初值；`PlayerHelper` 不直接调用原生 API。
3. `War3Init` 在 `CreatePlayers` 后读取快照并传入 `PlayerHelper.InitializePlayers`，写入 ECS bits 且不标记 `PlayerDirty`（原生已是真相，首次 tick 不回写）。
4. `PlayerHelper.InitializePlayers` 保持原公开重载的默认行为（自盟其余敌对），供回归/工具使用；内部重载接受可选初值快照。
5. 增加回归：映射表、带快照初始化、dirty 保持为空、默认初始化仍保持旧行为。

## Capabilities

### Modified Capabilities

- `runtime-execution`：玩家联盟初始快照从原生读取并写入 ECS，初始化不回写原生。

## Impact

- `War3Frame/`：`Src/Components/Player.cs`、`Src/Helpers/PlayerHelper.cs`、`Src/Systems/Native/War3NativeBootstrap.cs`、`initialization/War3Init.cs`。
- `Projects/Regression/`：增加 D3 回归。
- `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/`、`FastMDX/`、`ModelFormat/`、`Vendor/`：不受影响。

## 验收标准

1. 原生联盟位组合可正确映射为 ECS Basic/Neutral/Vision/Control/FullControl 位。
2. `War3Init` 初始化后的 ECS 关系与原生快照一致，且初始 `dirty` 全为 0。
3. 无快照的既有 `InitializePlayers` 测试保持通过。
4. Release 重建、全量 SDK 回归和 `openspec validate fix-player-alliance-init --strict` 通过。
