# 任务：bound-spatial-query-range

## 0. 提案

- [x] 0.1 确认 `+∞` 半径会把格子循环放大到 int 全域
- [x] 0.2 用户要求查看空间模块

## 1. 实施

- [x] 1.1 四个查询增加非有限/负值输入校验
- [x] 1.2 格子坐标转换夹紧到 int 范围
- [x] 1.3 `MaxCellSpan=4096` 超出时回退到扫描已占用格子
- [x] 1.4 结构体谓词 + 泛型避免委托分配
- [x] 1.5 回归：`SPATIAL-query-bounds`

## 2. 验证

- [x] 2.1 `correctness` 53/53
- [x] 2.2 Debug/Release 全量 156/156
- [x] 2.3 `openspec validate bound-spatial-query-range --strict`
