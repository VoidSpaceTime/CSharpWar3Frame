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

- 原生血量刻度为 0..10000；**原生血量不用于显示**，界面由框架侧读取 ECS 属性自绘，因此不存在第三方 UI 读原生刻度的问题。
- 外部脚本若直接读 `GetUnitState` 血量，口径为归一化值；框架内部一律走 ECS。
- 用户于 2026-12-06 指示本轮不启动 War3。现有 SDK 回归不证明真实客户端接受 `MAX_LIFE` / `MAX_MANA` 写入，也未验证既有单位的血蓝比例；客户端项保留未验证，本轮不归档。
