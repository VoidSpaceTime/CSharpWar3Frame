# 提案：让编译期注册识别 record 声明

- 状态：2026-12-06 用户确认继续本提案，已实施并通过验证
- 等级：`full`；复盘：`R2 Targeted`（声明发现与诊断、生成及注册稳定性）
- 对应 `framework-design-decisions/backlog.md` 的生成器 P2

## Why

模板与系统生成器在语法入口仅匹配 `ClassDeclarationSyntax`。隔离 SDK 编译实测：同一消费者中，普通类模板产生注册输出，三个合法的 `record` 模板却全部缺失，构建仍退出 `0`。消费者的 `record` 系统同样未报诊断；只把声明换成普通类就正确报 `WFGEN004`。

## What Changes

- `UnitTemplateGenerator` 发现普通类、`record` 和 `record class`；合规记录类通过原有接口、构造与名称检查后注册。非法记录类沿用当前诊断。
- `SystemGenerator` 不再静默跳过标了 `[SystemRegister]` 的记录类，由现有约束给出诊断。不新增基于记录类的系统，也不放宽外部系统注册。
- 不改排序、注册键、幂等语义、生成文件名字或 AOT schema 生成器。`record struct` 仍不纳入这些仅接受类的属性契约。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame.Generator/` | 两个注册生成器的声明发现范围；沿用 `WFGEN001`–`WFGEN004`。 |
| `War3Frame/` | 运行时 API 和调度不变，不改模板或系统现有声明。 |
| `FrameBuild/` | 编排、发布参数与打包行为不变。 |
| `CSharpWar3Frame/` | CLI、配置与启动方式不变。 |
| `Projects/` | 新增源码生成和注册回归；不修改 demo/test，不启动 War3 或 WE。 |

## Capabilities

- Modified Capabilities：`generated-registration` 明确记录类发现和不受支持的系统诊断。
