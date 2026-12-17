# 总结：fix-native-health-scale

## 结论

原生生命/法力上限统一为 10000，与 `current/final × 10000` 的属性投影刻度一致；创建路径直接置满，既有单位由同步系统首次见到时归一化一次。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Src/Systems/Native/UnitNativeState.cs` | 新增：`FullScale = 10000`、`InitializeFull`、`NormalizeMax`，零句柄直接返回 |
| `War3Frame/Src/Systems/Native/UnitCreateNativeSystem.cs` | 创建后 `InitializeFull` |
| `War3Frame/Src/Systems/Native/UnitNativeSystem.cs` | 首次见到 `UnitNative` 时 `NormalizeMax` 并打 `UnitNativeScaleTag` |
| `War3Frame/Src/Components/Unit/Units.cs` | 新增 `UnitNativeScaleTag` |
| `War3Frame/Src/Systems/Native/UnitRebornNativeSystem.cs` | 常量改为引用 `FullScale` |

## 验证

| 项 | 结果 |
|---|---|
| `runtime` | 41/41 |
| `native-projection` | 2/2 |
| `build` | 12/12 |
| `correctness` | 34/34 |
| 客户端 `GetUnitState(MAX_LIFE/MAX_MANA)` | `10000 / 10000`（框架创建 `hfoo`，日志 `%TEMP%\war3frame-client.log`） |
| 合计 | 117/117 + 客户端验证 |

回归里以零句柄驱动 `PresetEntityAdoption.AdoptHandles`，`NormalizeMax` 的零句柄保护保证不会触发原生调用。

## 客户端验证（2026-12-11）

- 窗口化启动 `run test -b`，日志写入 `%TEMP%\war3frame-client.log`。
- 临时在客户端创建框架单位（`UnitCreateNativeRequest`，`hfoo`），等待 3 tick 后读取原生状态。
- 结果：`health-scale: entity=1 maxLife=10000 maxMana=10000`，连续多 tick 保持。
- 临时验证代码已移除，War3 进程已关闭。

## 剩余风险

- 原生血量刻度为 0..10000；**原生血量不用于显示**，界面由框架侧读取 ECS 属性自绘，因此不存在第三方 UI 读原生刻度的问题。
- 外部脚本若直接读 `GetUnitState` 血量，口径为归一化值；框架内部一律走 ECS。
- 客户端已确认框架创建单位的 `MAX_LIFE` / `MAX_MANA` 为 10000；既有预置单位的血蓝比例归一化仍由 `NormalizeMax` 的 Code 路径保证，本次客户端只验证创建路径。
