# 总结：unify-pack-mode-obj

## 结论

`run` 的三种构建模式统一使用 `obj` 打包。Release 不再走 `slk`，修复了「AOT 产物初始化正常但运行期建不出单位」的问题。

## 改动

| 文件 | 改动 |
|---|---|
| `FrameBuild/CommandManager/Run.cs` | `CreatePackedMapAsync` 固定传 `"obj"` |
| `Projects/Regression/BuildRegression.cs` | 新增 `pack-mode-is-obj`：Test/Build/Release 三种模式断言打包参数 |

## 证据链

四组对照（同一份载荷，只改打包模式）：

| 载荷 | slk | obj |
|---|---|---|
| JIT | `CreateUnit` 返回 0 | `nativeUnits=2`、生命 840 |
| AOT | `CreateUnit` 返回 0 | 生命 840、ticks > 1000 |

`Run.cs` 原逻辑 `Release ? "slk" : "obj"` 使 AOT 生产路径落在 `slk` 上，因此问题只在 Release 暴露。`SyncW3xFile` 早已使用 `obj`，本次只消除不一致。

## 验证

- `Regression` Release 0 error
- `build` 组 10/10（含新增用例）
- AOT+obj 客户端实测：单位创建成功、生命 840、ticks > 1000
- 完整 `run test -r` 流水线：AOT 发布 → `obj` 打包（7.3 MB）→ 直接启动客户端，CLI 退出 0，无崩溃事件

## 剩余风险

- Release 地图不再做 SLK 优化，体积可能增大、加载略慢。
- 未查明 w2l `slk` 剔除对象数据的具体规则；若后续要恢复优化，需要单独验证。
- 未通过真实 `run -r` 完整流水线复跑（用诊断载荷等价验证）。
