# 任务：fix-bridge-release-crt

## 0. 提案

- [x] 0.1 写 `proposal.md`
- [x] 0.2 用户要求处理 backlog P1

## 1. 实施

- [x] 1.1 用 `vcvarsall.bat x86` + MSBuild 编译 `Release|Win32`
- [x] 1.2 替换 `FrameBuild/Template` 的四个文件
- [x] 1.3 新增 `bridge-template-release-crt` 用例

## 2. 验证

- [x] 2.1 Release DLL 只导入 `VCRUNTIME140.dll`
- [x] 2.2 `build` 组 12/12
- [x] 2.3 JIT 客户端实跑：Release 桥加载成功，日志 `ECSInit OK`、`War3Init OK`、`players=16`、`handle ref: 1 -> 2 -> 1`、ticks 400+
- [x] 2.4 `openspec validate fix-bridge-release-crt --strict`；写 `summary.md`
