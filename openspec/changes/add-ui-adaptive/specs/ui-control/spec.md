## ADDED Requirements

### Requirement: UI 按 4:3 逻辑空间做自适应换算
系统 SHALL 提供 `UIAdaptive` 换算：以 `clientWidth/4 × clientHeight/3` 为 4:3 逻辑空间，把按比例设计的数值换算到当前客户区。客户区尺寸 SHALL 来自 `DzGetClientWidth` / `DzGetClientHeight`，并在原生注册与窗口 resize 时刷新。尺寸非有限或非正数时 MUST 回退到 4:3（换算为单位 1）。横向与纵向换算 SHALL 可逆。

#### Scenario: 16:9 客户区
- **WHEN** 客户区为 1600×900，调用 `ScaleX(0.1)` 与 `ScaleY(0.1)`
- **THEN** 横向结果为 0.075，纵向保持 0.1，且 `UnscaleX` 可还原 0.1

#### Scenario: 非法客户区
- **WHEN** 客户区宽高为 0 或非有限值
- **THEN** 换算退化为单位换算（输入原样返回）

#### Scenario: 窗口 resize
- **WHEN** 收到 resize 事件
- **THEN** 客户区尺寸刷新，后续换算使用新尺寸
