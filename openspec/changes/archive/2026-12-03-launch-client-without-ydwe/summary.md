# 总结：launch-client-without-ydwe

## 结论

配置校验不再要求 `bin/YDWEConfig.exe`；缺失时 `run` 直接启动 `war3.exe -window -loadfile <map>`，与本机实际验证方式一致。

## 改动

| 文件 | 改动 |
|---|---|
| `FrameBuild/ApplicationBuilderExtensions.cs` | `ValidateConfig` 去掉启动器必需项 |
| `FrameBuild/CommandManager/Run.cs` | `LaunchAdditionalAsync` 增加直接启动分支与 `LaunchDetached` |
| `Projects/Regression/BuildRegression.cs` | `config-and-bounded-multi` 改为断言「缺启动器被接受并选择直接启动」 |
| `CSharpWar3Frame/appsettings.yml` | 改为本机路径（war3 / pwd / we / w3x2lni / assets） |

## 验证

- `Regression` Release 0 error；`build` 组 10/10。
- 真实 `run test -b -n`：`配置文件加载成功` → 构建、发布、打包全部成功，退出码 0。
- 真实 `run test -b`：日志输出 `未找到 YDWEConfig.exe，直接启动 C:/Games/war3\war3.exe`，CLI 退出 0，`war3.exe` 启动，`Maps/Test/test.w3x` 生成（3.1 MB）。
- 真实 `run test -b -n` 与 `run test -r -n`：均退出 0。
- 真实 `run test -r`：AOT 发布与 `obj` 打包（7.3 MB）成功，直接启动客户端，CLI 退出 0，进程存活，Windows 应用日志无 `.NET Runtime` 崩溃事件。

## 资源包缺失的处理

lik 的资源包已不可用。本次从旧构建产物反推了一个本地最小资源目录 `.temp/local-assets`：

| 目录 | 来源 |
|---|---|
| `war3mapFont/文泉驿等宽微米黑（WenQuanYi Micro Hei Mono）.ttf` | `.temp/Release/test/map/fonts.ttf` |
| `war3mapImage/icon/ability/SigntDay.tga`、`Invulnerable.tga` | `.temp/Release/test/resource/war3mapImage/` |

`appsettings.yml` 的 `assets` 指向该目录。`.temp` 已被 gitignore，不进仓库。

## 剩余风险

- 直接启动不接管客户端生命周期，CLI 无法确认是否真正进入游戏。
- 本地资源目录只覆盖 test 项目当前用到的字体与图标；新增音效、地形、UI 资源仍需真实资源包。
