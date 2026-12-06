# 总结：不可注册类型在声明处诊断

系统生成器显式拒绝记录类，即使在部分声明中写了普通系统基类，也不再生成 `Root.Add`。共享构造校验要求生成器实际调用的无参构造满足 `required` 成员契约：类型或基类存在必填成员时，构造器必须标注 `SetsRequiredMembers`，否则按原有编号在声明处报错。排序、幂等、AOT schema 与运行时未改。

## 验证与 R2 复核

| 视角 | 证据 | 结论 |
|---|---|---|
| 诊断定位 | 隔离 SDK 编译带必填成员的记录模板，构建退出 `1`，`WFGEN001` 定位到 `Templates.cs(4,22)`，不再出现 `.g.cs` 的 `CS9035`。回归另确认记录系统报 `WFGEN003` 且位置在源码中。 | 通过 |
| 生成产物 | 反向用例断言被拒绝类型不出现在生成注册中。合法对照：`SetsRequiredMembers` 构造器的记录模板正常注册；既有 10 项生成器用例保持通过。 | 通过 |

- 先红：旧生成器 `generator` 组 5/10，新增两项失败。
- 修复后：`dotnet build Projects/Regression/Regression.csproj -c Debug` / `-c Release` 均退出 `0`，两组 `generator` 各 **10/10**。
- Release `integration`：**5/5**。

未启动 War3 或 WE。`required` 判断按语言契约只看构造器标注，不分析构造器是否真的赋值。
