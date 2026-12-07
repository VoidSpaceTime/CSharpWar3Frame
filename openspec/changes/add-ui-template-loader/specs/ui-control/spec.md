## ADDED Requirements

### Requirement: 最小 UI 模板集与加载
项目 SHALL 提供最小 FDF 模板集，仅定义代码无法实现的帧行为：多行文本区 `WF_TEXTAREA` 及其滚动条。模板集 SHALL 通过 TOC 在地图内加载，加载 SHALL 在原生就绪后执行一次，重复调用幂等，非原生环境跳过，失败 MUST 只告警并允许控件退回默认模板。

#### Scenario: 非原生环境
- **WHEN** 在原生未就绪时调用模板加载
- **THEN** 不执行加载、不解锁模板状态、不报错

#### Scenario: 重复加载
- **WHEN** 原生就绪后多次调用加载
- **THEN** 只执行一次

### Requirement: 多行文本区使用模板创建
`UITextArea` SHALL 在原生环境按 `WF_TEXTAREA` 模板创建，换行、裁剪与滚动条由原生帧负责；非原生环境 SHALL 保留控件树行为。`ScrollContainer` 托管文本区时 SHALL 让文本区填满容器并禁用手动偏移。

#### Scenario: 托管文本区
- **WHEN** 调用 `ScrollContainer.AttachTextArea`
- **THEN** 文本区尺寸等于容器，`MaxScroll` 为 0
