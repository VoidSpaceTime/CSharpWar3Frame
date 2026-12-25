# 提案：模板手动注册拒绝重复与非法名称

## 元信息

- **Change ID**：`fix-template-registry-duplicates`
- **提案等级**：`light`
- **复盘强度**：`R1 Focused`
- **状态**：已实施并验证（2026-12-24 用户批准继续处理 backlog）
- **日期**：2026-12-24
- **来源**：backlog P3「模板 Register 静默覆盖同名项」

## Why

`UnitTemplate.Register` 与 `ItemTemplate.Register` 当前直接 `_templates[name] = template`，重复注册会静默覆盖已有模板；`UnitTemplate` / `ItemTemplate` 也未校验空白名称。`AbilityTemplate.Register` 只校验了保留前缀，同样会静默覆盖。注册错误难以发现，可能让某个后来注册项替换既有模板。

## What Changes

1. `UnitTemplate.Register`、`ItemTemplate.Register`、`AbilityTemplate.Register` 校验名称非空白、模板非空。
2. 三个注册表遇到同名已存在时抛 `InvalidOperationException`，保留原模板不被覆盖。
3. 增加回归：重复注册被拒绝且原模板保留，空白名称被拒绝。
4. 不影响生成器自动注册（生成器已在编译期诊断同名模板）。

## Capabilities

### Modified Capabilities

- `generated-registration`：模板手动注册的重复/非法名称拒绝契约。

## Impact

- `War3Frame/`：`Src/TemplateInit/{Unit,Item,Ability}TemplateAttribute.cs`。
- `Projects/Regression/`：新增模板注册回归。
- 其他区域不受影响。

## 验收标准

1. 同名重复 `Register` 抛 `InvalidOperationException` 且保留首次注册模板。
2. 空白名称抛 `ArgumentException`。
3. 全量 SDK 回归与 `openspec validate fix-template-registry-duplicates --strict` 通过。
