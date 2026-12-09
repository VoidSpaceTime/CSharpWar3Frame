# 任务：clone-projectile-template-visual

## 0. 提案

- [x] 0.1 确认模板级 effectEntity 被多枚弹道共享
- [x] 0.2 按 backlog 顺序继续效果模块

## 1. 实施

- [x] 1.1 新增 `ProjectileVisualOwner`
- [x] 1.2 启动帧判断视觉归属并克隆模板外观
- [x] 1.3 模板实体保留
- [x] 1.4 回归 `PROJECTILE-template-visual-cloned`

## 2. 验证

- [x] 2.1 `correctness` 76/76
- [x] 2.2 Debug/Release 全量 179/179
- [x] 2.3 `openspec validate clone-projectile-template-visual --strict`
