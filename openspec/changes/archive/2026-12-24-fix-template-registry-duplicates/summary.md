# 实施总结：模板手动注册拒绝重复与非法名称

`light` / `R1 Focused`，2026-12-24 用户批准继续处理 backlog。`UnitTemplate.Register`、`ItemTemplate.Register`、`AbilityTemplate.Register` 现在校验名称非空白、模板非空，并对同名已存在抛 `InvalidOperationException`、保留首次注册模板，不再静默覆盖。新增 `TEMPLATE-register-rejects-duplicates` 回归，全量 SDK 回归 **237/237** 通过（`correctness` 115），`openspec validate fix-template-registry-duplicates --strict` 通过。未启动 War3/WE，未创建 Git commit。
