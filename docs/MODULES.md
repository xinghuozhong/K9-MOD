# 模块索引与测试边界

游戏版本 0.03-fix4。主逻辑在 [mods/k9](../mods/k9/)，对原版的调用点在 [patches](../patches/)。运行时使用游戏原有的场景、槽位、装备与存档接口。

| 主题 | MOD 模块 | 重点入口与回归 |
| --- | --- | --- |
| 条例 | [k9_terms.gd](../mods/k9/k9_terms.gd) | factory/terms，双臂封锁和全身封闭双向互斥。terms |
| 装备 | [catalog.gd](../mods/k9/catalog.gd)、[equipment.gd](../mods/k9/equipment.gd) | player/restraint、body_parts。空槽、冲突和巡逻恢复。actions、route |
| 配发 | [distribution.gd](../mods/k9/distribution.gd) | factory/alert_rules、patrol_encounter、iron。开局、补件、押送者和警戒边界。distribution、encounters |
| 动作 | [actions.gd](../mods/k9/actions.gd) | player/player、escape_actions、techniques，factory/posture_controls、gate_rules。actions、interface |
| Plus | [plus.gd](../mods/k9/plus.gd) | pixel_top/thin_hook、factory/hook_trial、body_inspector。hooks、hooks_reload |
| 存档 | [save_codec.gd](../mods/k9/save_codec.gd) | factory/run_state、save_slots、gear_marks，player/escape_progress。save、reload、fix4、fix4_reload |
| 结局 | [ending.gd](../mods/k9/ending.gd) | 由玩家节点挂载。ending、ending_reload、ending_pending |
| 立绘 | [portrait_rules.gd](../mods/k9/portrait_rules.gd)、[portrait.gd](../mods/k9/portrait.gd)、[portrait_zoom.gd](../mods/k9/portrait_zoom.gd) | ending 延迟挂载至 CommandPanel。portrait、interface |
| 全流程 | [play](../tests/k9_play_test.gd)、[traversal](../tests/k9_traversal_test.gd) | play、play_reload、traversal |
| 安装与卸载 | [Installer.cs](../installer/Installer.cs)、[QA.cs](../installer/QA.cs) | Windows 临时副本，单独运行，见构建指南 |

## 修改前先看这些约定

- 存档通过 `k9.front`、`k9.hind`、`k9.tail` 映射，前后爪的 `light`、`standard`、`plus` 独立保存。不要用当前警戒或档位推断已穿装备。原版技能存档版本 2，K9 数据版本 1。
- 开局和预览共享种子。低于 50 不新抽取，剩一爪可以补件。满警戒新开局与满警戒押回分开判定。边界示例见 [玩家指南](../installer/游玩说明.txt)。
- 立绘按实际装备和姿势匹配。148 个常规文件名在 [slots.csv](../mods/k9/art/slots.csv)。额外头部后缀和跨姿势回退见 [素材说明](../mods/k9/art/README.md)。离线预览内嵌的 rows 数组需与 CSV 保持一致。
- 无图构建使用原版立绘。随包四图的专项回归在没有本地图时改用隔离的色块文件，仍会校验 16 次选图。若提供素材，原版的四图测试假定只有 RC1 的四张图。添加更多优先级更高的图时请同步更新用例。
- 选「结束并返回标题」不触发正常撤离。新增撤离、奖励与徽章规则不在当前版本范围。

## 自动测试能证明什么

`verify_dev.py` 以同一临时配置启动多个独立进程。成功需同时满足退出码正常、所有标记出现、完成清理、日志没有 ERROR 和 WARNING。

- 连续游玩用种子 701、700、1234，布置遭遇起点、体力、命中和挂钩条件，覆盖两次押回及跨进程读档。
- 走图用种子 701，在保留双爪和碰撞的情况下从出生点移动至出口。预开门、补体力、暂停巡逻和地板陷阱。这不是无辅助通关记录。
- 界面用模拟鼠标、键盘与手柄输入，检查五种视口下的控件边界。实际手柄、触屏、成品美术和多语言仍需人工复核。
- GitHub 工作流只运行无游戏检查。不要把本地完整回归的结果当作每个 PR 都通过的证明。
