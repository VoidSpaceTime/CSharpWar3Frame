# 总结：记录类参与编译期注册

两个注册生成器现在发现普通类和记录类，并以语义类型限制为类。合规记录类模板复用原注册流程；不合法记录类和消费者系统复用既有诊断。排序、幂等、注册键、生成文件名、AOT schema 和系统执行顺序均不变。

## 验证与 R2 复核

| 视角 | 证据 | 结论 |
|---|---|---|
| 声明发现与诊断 | 旧实现 `generator` 回归 5/8，记录模板和记录系统案例失败。修复后，缺少无参构造的记录模板报 `WFGEN001`，无系统基类的框架记录系统报 `WFGEN003`，消费者记录系统报 `WFGEN004`。隔离 SDK 项目也确认消费者记录系统使构建退出 `1`，并指出声明所在源码位置。 | 已运行用例通过；诊断覆盖待补，见下 |
| 生成结果与注册 | 隔离 SDK 消费者项目编译退出 `0`，生成 registrar 包含 Unit/Ability/Item 三类记录模板与普通类对照。回归另调用 registrar 检查三个注册表、partial 记录模板仅构造一次、Ordinal 顺序与重复生成一致，现有系统顺序回归仍通过。 | 通过 |

- `dotnet build Projects/Regression/Regression.csproj -c Debug` / `-c Release`：均退出 `0`。
- `dotnet Projects/Regression/bin/<配置>/net10.0/War3Frame.Regression.dll generator`：Debug、Release 各 **8/8**。
- Release `integration`：**5/5**，包含 JIT 发布和 AOT 还原编译，不含 AOT 最终链接。

未启动 War3 或 WE。记录结构体仍不纳入这些仅接受类的属性契约。

## 追加独立复核（2026-12-06）

隔离 SDK 编译确认两个边界仍未完成：记录系统声明继承普通系统时，编译器报 `CS8864`，生成器却仍输出注册且未报 `WFGEN003`；带 `required` 成员但构造器不满足要求的记录模板仍生成 `new T()`，在 `.g.cs` 报 `CS9035`，未定位 `WFGEN001`。上面的 8/8 保留为实际运行结果，不代表这两个场景通过；后续由 `diagnose-unconstructible-registrations` 跟进。
