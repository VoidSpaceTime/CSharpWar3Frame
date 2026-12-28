# 提案：同步项目文档与自用环境说明（P4）

## 元信息

- **Change ID**：`sync-project-docs`
- **提案等级**：`fast`（文档同步，无行为变更）
- **状态**：实施中
- **创建**：2026-12-28
- **来源**：`production-readiness` P4.1 / P4.2 / P4.3

## Why

`STRUCTURE.md` / `ARCHITECTURE.md` 与当前实现存在漂移：缺少 `Projects/Regression`、生成器 `SchemaRegistrationGenerator`、同步/异步双上下文与 Sync 协议细节、事件驱动原生输入注册、`UIInput` 键鼠 API、零句柄防护、CI 与 `perf` 基线入口；`STRUCTURE.md` 仍引用不存在的 `War3Frame.Tests`。此外没有自用快速上手/环境与已知限制说明。

## What Changes

1. 更新 `STRUCTURE.md`：目录布局补齐 `Projects/Regression`、`eng/`、`.github/`；删除过期目录；补充 `Src/Core/Sync`、`Src/Core/UI`、生成器清单、测试/回归入口与新增文件位置。
2. 更新 `ARCHITECTURE.md`：补充 Sync/Async 双上下文与队列边界、Sync 批量/限流协议、事件驱动输入与 UI 异步投影、零句柄防护、生成器 marker 守卫、`perf` 基线与 CI。
3. 新增 `README.md`（自用）：项目定位、前置环境、`appsettings.yml` 字段、常用 CLI、回归与 `perf`、客户端验证与日志位置、已知限制与生产就绪清单状态。

## Non-Goals

- 不修改任何运行时代码、构建逻辑或测试行为。
- 不为外部用户编写发布级 API 文档（自用定位）。

## Impact

| 区域 | 影响 |
|---|---|
| `STRUCTURE.md`、`ARCHITECTURE.md`、`README.md` | 文档更新 |
| 代码与构建 | 不受影响 |

## 验收标准

1. 文档描述与当前仓库结构/行为一致；无残留不存在的路径或旧机制。
2. 新增 README 覆盖环境、命令、验证与已知限制。
3. `openspec validate sync-project-docs --strict` 通过。
