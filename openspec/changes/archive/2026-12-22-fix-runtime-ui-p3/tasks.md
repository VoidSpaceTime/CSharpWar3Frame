# Tasks

## 1. EffectNativeSystem 删除列表

- [x] 1.1 `EffectNativeSystem.OnUpdate` 开头清空 `_toDelete`。
- [x] 1.2 增加回归：连续两轮处理无效/销毁特效后 `_toDelete` 为空且行为不变。

## 2. FrameHelper API 边界

- [x] 2.1 移除 `FrameHelper.SetPriority`，确认仓库内无引用。
- [x] 2.2 增加静态检查回归：`FrameHelper` 不公开 `SetPriority`。

## 3. TriggerSpecBuilder 显式事件选择

- [x] 3.1 `OnEvent<T>()`/`OnAnyEvent()` 标记已选择事件；`Build()` 未选择时抛 `InvalidOperationException`。
- [x] 3.2 增加回归：未选择事件时 `Register` 抛异常且不创建规则；`OnAnyEvent()` 正常注册全局规则。

## 4. 验证与归档

- [x] 4.1 Release 重建与全量 SDK 回归通过。
- [x] 4.2 `openspec validate fix-runtime-ui-p3 --strict`，写 `summary.md` 并归档。
- [x] 4.3 清理临时产物；不创建 Git commit。
