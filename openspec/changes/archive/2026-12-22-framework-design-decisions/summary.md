# 裁决总结：framework-design-decisions

- D1：已由既有启动链变更解决，`Projects/demo` 与 `Projects/test` 均调用 `Game.War3Init()`，`StartupRegression` 守护。
- D2：已由 `fix-native-health-scale` 等变更解决，原生上限统一 10000，资源属性首次重算对齐 final 并有客户端验证。
- D3：用户裁决方案 A（初始化读原生 `GetPlayerAlliance`），已由 `fix-player-alliance-init` 实施并归档。
- D4：用户同意“默认 Interval + order < 132 + 生成器诊断”，已建立 spec 方案 `define-event-listener-contract` 待审核。
- D5：用户同意“主 tick 脏投影 + 子控件使用自身 Handle 作原生父节点”，已建立 spec 方案 `define-ui-tick-projection` 待审核。
- 本变更为纯设计决策记录，未改代码；后续 D4/D5 在各自 change 中实施。
