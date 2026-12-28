# 提案：扩展双客户端联机玩法同步探针

## 元信息

- **Change ID**：`extend-multiplayer-gameplay-probe`
- **提案等级**：`fast`（仅测试场景扩展，无框架行为变更）
- **状态**：已实施并验证，待用户审核归档
- **创建**：2026-12-28
- **来源**：`production-readiness` P2.1

## Why

现有 `MultiplayerProbeScenario` 只验证键盘 `A` → `mpv` 同步 → 双端收包顺序与摘要一致。P2.1 要求扩展双客户端探针，覆盖移动、施法、伤害、物品与 UI 同步，以便真实 LAN 双端比对确定性状态。

## What Changes

1. `Projects/test/Scripts/Process/MultiplayerProbeScenario.cs`：
   - 注册探针单位模板 `mpv_unit`（600 生命/300 法力/20 攻击/4 物品槽/4 技能槽），创建 `_hero`（Player 0，坐标 600,900）、`_target`（Player 1，坐标 1700,600）、探针技能 `mpv_cast`（点目标、范围 120、50 魔法伤害）与探针护符 `mpv_charm`（非消耗、治疗 60）。坐标远离垂直切片单位且相距约 1100；就绪时关闭自动索敌并执行 `stop`，避免原生自动平 A 污染状态或导致单位死亡。
   - 键位：`A` → `key`（保持原探针），`1` → `move`（移动到 600,600，到达距离 24），`2` → `cast`（向 1700,600 施放探针技能），`3` → `damage`（对 `_target` 30 真实伤害 `DamageRequest`），`4` → `item`（使用护符治疗 60），`5` → `ui`（设置 `mpv_ui` 文本为 `synced-<seq>`）。
   - 接收端 `OnSyncReceived` 按动作类型执行同一动作；保留 `MPV-SEND` / `MPV-RECV` / `digest`。
   - 每 tick 输出状态变化 `MPV-STATE x=.. y=.. move=.. targetHp=.. heroHp=.. ui=..`，供双端逐行比对。
   - 就绪后输出 `MPV-GAMEPLAY-READY pid=.. hero=.. target=..`。
2. 不修改框架代码、构建链或既有 SDK 回归；验证中发现的原生回调生命周期缺陷另见 `fix-native-callback-lifetime`。

## Non-Goals

- 不改变 `mpv` 前缀编码格式与 `UISyncBridge` 行为。
- 不验证网络延迟/丢包/长时间锁步（另行进行）。

## Impact

| 区域 | 影响 |
|---|---|
| `Projects/test/` | 场景扩展 |
| `War3Frame/`、`FrameBuild/`、`War3Frame.Generator/`、`CSharpWar3Frame/` | 不受影响（生命周期修复另见独立 change） |

## 验收标准

1. `dotnet build Projects/test/test.csproj -c Debug` 与 `run test -b -n` 构建打包通过。
2. 单客户端等待 35 秒后按 `A`、`1..5`：`MPV-SEND`/`MPV-RECV` 全部出现且状态随动作变化；`SLICE DONE PASS`。
3. 双客户端进入 `War3Frame Test` 同一 LAN 房间操作 `A`、`1..5` 后：
   - 两端 `MPV-RECV` 顺序与最终 `digest` 一致；
   - 两端 `MPV-STATE` 序列逐行一致；
   - 两端 `SLICE DONE PASS`。
4. `openspec validate extend-multiplayer-gameplay-probe --strict` 通过。

## 风险与回滚

- 探针动作在接收时执行，若双端收包顺序不同会立即在 `digest` / `MPV-STATE` 暴露，这是验证目标。
- UI 文本只走本地投影，不影响同步真相。
- 回滚：还原 `MultiplayerProbeScenario.cs` 到上一版本。
