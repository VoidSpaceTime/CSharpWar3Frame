## ADDED Requirements

### Requirement: Handle 引用查询边界安全

`JassVM.GetHandleReference` SHALL 校验 JassVM 可用、handle 不低于 `0x100000`、索引位于 `[0, size)`；非法或不满足条件时 MUST 返回 0 且不得解引用无效内存。合法索引 0（handle `0x100000`） MUST 正常返回引用数。`JassVM.SetHandleReference` 在目标函数指针或 `handleContext` 为 0 时 MUST 直接跳过，不得调用 fastcall 转移桩。

#### Scenario: 合法索引 0 与上界

- **WHEN** 使用 handle `0x100000` 查询引用计数，且 `size > 0`
- **THEN** 返回索引 0 的引用计数，不因下界判断误拒绝
- **AND** handle `>= 0x100000 + size` 返回 0

#### Scenario: 空指针保护

- **WHEN** `RealJassVM`、目标函数指针或 `handleContext` 为 0
- **THEN** `GetHandleReference` 返回 0，`SetHandleReference` 不执行 fastcall 调用
