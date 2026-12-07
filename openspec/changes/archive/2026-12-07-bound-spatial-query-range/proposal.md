# 提案：空间查询输入必须有界

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：空间模块梳理

## Why

`SpatialGrid` 的四个查询（`QueryCircle` / `QueryRect` / `QueryLine` / `QueryCone`）直接用浮点半径换算格子范围后双重循环：

- `radius = +∞` 时，格子范围变成 `int.MinValue..int.MaxValue`，循环规模约 1.8e19，直接卡死。
- 超大有限半径（如 1e9）同样展开成数亿格子，即使网格里只有几个实体。
- `NaN` 输入依赖浮点转 int 的未定义行为。

半径来自技能配置与公式解析，作者填错或公式返回异常值时没有护栏。

## What Changes

- 所有查询先做输入校验：中心/范围/半径非有限、半径为负、半宽/线宽为负时直接返回空。
- 格子范围转换增加 `int` 上下界夹紧，避免溢出。
- 新增 `MaxCellSpan = 4096`：格子跨度超过该值时改为扫描已占用格子（O(占用格子数)），结果仍按几何判定过滤，语义不变。
- 查询条件改为结构体谓词 + 泛型，热路径不产生委托分配。
- 回归 `SPATIAL-query-bounds`：`+∞` 与负半径返回空；`1e9` 有限半径走有界扫描并返回全部插入实体；`NaN` 矩形返回空。

## Non-Goals

- 不改 `GroupHelper` 的过滤语义、不改网格重建频率。
- 不引入浮动格子/四叉树等新索引结构。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `SpatialGrid` 四个查询增加输入校验与有界回退 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条 SPATIAL 回归 |

## Capabilities

- Modified Capabilities：`target-selection` 增加空间查询输入边界约束。

## 验收标准

1. `+∞`/`NaN`/负半径不进入格子循环，返回空。
2. 超大有限半径在有限时间内返回几何正确的集合。
3. Debug/Release 全量回归 156/156；`openspec validate bound-spatial-query-range --strict` 通过。

## 风险与回滚

- 回退路径按占用格子数扫描，实体数量大时比正常格子查询慢，但只在异常/超大范围输入时触发。回滚只需移除 `MaxCellSpan` 分支与输入校验。
