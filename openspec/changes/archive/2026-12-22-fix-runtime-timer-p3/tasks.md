# Tasks

## 1. Immediate 计时接口契约

- [x] 1.1 `CastRequestSystem` 移除 `ITimedSystem` 与 `Interval`，保留 `SystemKind.Immediate`。
- [x] 1.2 `SystemGenerator` 对 `Immediate + ITimedSystem` 报 `WFGEN003` 并跳过注册生成。
- [x] 1.3 增加生成器回归：Immediate 违规报错且不生成注册，Interval 正常生成。

## 2. TimerTask 失效回收

- [x] 2.1 `TimerTaskSystem` 的 `owner.IsNull` 分支改为只移除 `TimerTask` 组件，移除实体删除逻辑。
- [x] 2.2 更新 `TimerTask` 注释：owner 指向业务宿主，计时组件不拥有实体生命周期。
- [x] 2.3 增加运行时回归：空 owner、已删除 owner 均保留宿主并移除计时组件；正常计时保持。

## 3. 验证与归档

- [x] 3.1 `dotnet build Projects/Regression/Regression.csproj -c Release` 与全量 SDK 回归通过。
- [x] 3.2 `openspec validate fix-runtime-timer-p3 --strict`，写 `summary.md` 并归档。
- [x] 3.3 清理临时产物；不创建 Git commit。

