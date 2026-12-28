# 总结：add-gameplay-vertical-slice

## 结论

客户端自动核心玩法垂直切片已实施并验证：JIT（`run test -b`）与 AOT（`run test -r`）两端完整跑通 11 个阶段并输出 `SLICE DONE PASS`。SDK 回归 260/260。

## 改动

| 文件 | 改动 |
|---|---|
| `Projects/test/Scripts/Process/GameplayVerticalSliceScenario.cs`（新增） | `Game.Tick` 状态机自动执行：模板单位创建 → 移动 → 技能构建/挂载 → 施法/引导伤害 → 临时 Buff → 死亡/复活 → 入池/出池 → 物品装备/使用消耗 → UI 点击/键盘事件；每阶段 `SLICE PASS ...`，超时/失败 `SLICE FAIL`；手动注册 `slice_unit` 模板 |
| `Projects/test/Program.cs` | `War3Init` 后调用 `GameplayVerticalSliceScenario.Register()` |

## 客户端证据（KKWE，地图 `War3Frame Test`）

JIT (`run test -b`, pid 47836) 与 AOT (`run test -r`, pid 32700, `isAot: True`) 日志一致：

- `SLICE PASS native-create hero=1048600 target=1048601 health=600/600`
- `SLICE PASS move x=81.7`
- `SLICE PASS cast/channel damage=50.0 sawChannel=True`
- `SLICE PASS buff applied=30.0 expired=20.0`
- `SLICE PASS reborn phase=Alive health=600.0`
- `SLICE PASS pool cycle`
- `SLICE PASS item equipped`
- `SLICE PASS item heal health=200.0->320.0 consumed=true`
- `SLICE PASS ui click=1 key=1`
- `SLICE DONE PASS pid=...`
- 原有 10 个客户端场景仍全部 PASS

## SDK 验证

- `Projects/Regression`：Debug 261/261、Release 261/261
- `openspec validate add-gameplay-vertical-slice --strict` 通过
- 已关闭 `war3.exe`

## 剩余风险 / 未验证

- 本变更尚未经用户审核/提交归档（用户休息期间预备实施）。
- UI 点击与键盘事件通过 `UIInputQueue` 注入验证，未使用真实 OS/硬件输入（真实 OS 鼠标回调仍属 P3.1 未验证项）。
- 切片自动挂到所有 `Projects/test` 客户端启动；不改变 `War3Frame` 运行时行为；若后续不需要可移除 `Program.cs` 调用。
- 场景阶段 6 秒超时；极端慢机可能超时失败，失败只记录 `SLICE FAIL` 不中断其它场景。
