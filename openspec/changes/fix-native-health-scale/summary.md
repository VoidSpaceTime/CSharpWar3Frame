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
| 合计 | 117/117 |

回归里以零句柄驱动 `PresetEntityAdoption.AdoptHandles`，`NormalizeMax` 的零句柄保护保证不会触发原生调用。

## 剩余风险

- 原生血量刻度变为 0..10000；若第三方脚本直接用 `GetUnitState` 读血量，口径变化。
- 依赖原生血条的第三方 UI 会显示 0..10000。
- 客户端尚未验证（需批准）：目标为创建单位后 `MAX_LIFE == 10000`。
