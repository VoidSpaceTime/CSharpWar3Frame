# 实施总结：fix-run-pipeline-gaps（B1 部分）

- **等级 / 复盘强度**：`full` / `R2 Targeted`
- **批准范围**：2026-11-04，仅 B1（callback 契约）；B2–B4 未批准、未实施
- **状态**：B1 已实施并验证；变更尚不能归档
- **范围收缩**：2026-11-27 治理整改，delta 已收缩至 B1，B2–B4 移出本 change 并记入 `framework-design-decisions/backlog.md`

## 实施内容

- `FrameBuild/CommandManager/Run.cs`：三条正则改用 `[^\r\n]*`，不再吞掉 `\r`；`IsNative` 识别 `bool`/`boolean`，改写统一输出 Jass 合法的 `boolean`；校验失败时逐项列出缺失声明、期望写法与来源路径。
- `FrameBuild/Template/callback`：`bool IsNative` → `boolean IsNative`。
- `Projects/demo/w3x/map/callback`：补 `boolean IsNative = false`；导出条件改为与 Template 一致的 `ExportFileFromMpq(GetStringAddress(ModuleName), …) and IsNative`。用字节级改写，未触碰文件内既有的非 UTF-8 注释字节。
- `Projects/Regression/BuildRegression.cs`：新增 `build/real-callback-contract`，读取 Template、demo、test 三份真实 callback，经 `FakeRunner` 在 Test/Build/Release 下走 `Run`，断言声明产出、模块选择、构建路径、CRLF 保持；另验证缺少声明时报错逐项列出且不误报已存在的项。
- `Projects/test/w3x/map/callback` 无需改动：原本就是 `boolean`。

## 验证

| 项 | 结果 |
|---|---|
| 先红（未修复代码，`build` 组） | `FAIL build/real-callback-contract: template/Test writes legal boolean IsNative`，与缺陷一致 |
| 修复后 `build` 组 | 9/9 通过 |
| 全量回归 Debug / Release | 各 115/115 通过 |
| 9 个 C# 项目 Debug / Release | 全部 0 error，警告不增（仅既有 CS8629 与 FastMDX MSB3270） |
| 真实 CLI `run test -n` | EXIT=0；发布、w2l 打包完成；`.temp/Build/test/map/callback` 含 `boolean IsNative = false`、`ModuleName = "BridgeToJIT.dll"`、构建目录绝对路径，CRLF 438 处、无孤立 LF |
| `openspec validate fix-run-pipeline-gaps --strict` | valid |

### R2 视角

| 视角 | 证据 | verdict |
|---|---|---|
| 1 构建/发布语义 | 正则改为 `[^\r\n]*` 后，真实产物仍为纯 CRLF（438/0），替换不再吞 `\r`；`ModuleName`/`IsNative` 随 `BuildMode` 切换，Test/Build 为 `BridgeToJIT.dll`/`false`，Release 为 `project.dll`/`true`；`bool` 只作为输入兼容，输出固定 `boolean` | 通过 |
| 2 回归覆盖 | 新用例直接读取仓库三份真实 callback（非合成夹具），覆盖三份来源 × 三种模式；先红后绿；原 `pipeline-failure-and-artifact-boundaries` 等 8 个 `build` 用例未回归 | 通过 |

## 剩余风险

- B2（Template `BridgeToJIT.dll` 依赖调试版 CRT）、B3（WE 回同步覆盖）、B4（平台条件属性）仍未实施，本次未触碰；2026-11-27 已从本 change 的 delta 移出，改记 `framework-design-decisions/backlog.md`，需另开 change 承接。
- 未执行真实 `run test`（启动 War3）与 `run test -r`（AOT 发布，需 NativeAOT 工具链与较长构建）；`boolean` 声明在游戏内是否被正确解析需客户端验证（tasks 4.1）。
- 发布产物架构仍沿用现状：CLI 为 AnyCPU 时引用 x64 FastMDX 产生既有 MSB3270 警告，属 B4/既有平台配置范围。

## 客户端验收（2026-12-03）

- `run test -b` 与 `run test -r` 均走完 Run 阶段，CLI 退出 0，客户端启动并加载载荷。
