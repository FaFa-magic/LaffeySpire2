# 临时生命

在卡牌、遗物或能力的同步执行流程中调用 `await TemporaryHealth.Gain(choiceContext, target, amount, applier, cardSource)`，或使用官方 `PowerCmd.Apply<TemporaryHealthPower>`。每层能力代表一点临时生命，可叠加，不增加真实生命或最大生命，不按多人数量放大。

生命条显示为 `40(+30)/60`。每个最大生命值为一层，颜色按橙、黄、绿、蓝、靛、紫、红循环：30/60 为半条橙色；90/60 为整条橙色上覆盖左半条黄色；420/60 为整条红色；450/60 为整条红色上覆盖左半条橙色。任何数量最多只创建两个色带，不为每一层创建节点。

## 接入

- 官方伤害依次经过格挡、减伤、伤害转移和 Buffer 等生命损失钩子，最后调用 `Creature.LoseHpInternal`。限定 Prefix 在这个实际扣血入口先消耗临时生命，再把剩余损失交回官方处理。预览和生命损失修改钩子不修改临时生命，不保存待扣减状态。临时生命的减少不视作真实生命损失，相关受伤钩子、统计和死亡结果保持官方真实生命语义。
- 消耗使用官方 `PowerModel.SetAmount` 与 `RemoveInternal`，准确扣除抵消值，触发原生数量变化及移除事件，不经过可能改变消耗量的能力施加倍率；此能力没有额外的 `AfterRemoved` 状态。获得临时生命仍经过官方能力施加流程。
- 官方 `KillWithoutCheckingWinCondition` 用于主动击杀和灾厄等死亡流程，在其执行前清除临时生命，避免生命尚大于零却进入死亡处理。治疗只恢复真实生命，降低生命上限不由临时生命抵消。
- 临时生命保存在战斗能力的 `Amount` 中，没有本地玩家特判、额外随机数或外部状态表。沿用原生能力登记、确定性执行和 `NetFullCombatState.PowerState` 校验；官方 `Player.AfterCombatEnd`、`Creature.Reset` 会移除能力，战后不带出。
- 参考 RitsuLib `NHealthBarForecastPatchHelper` 的做法，复制官方 `NinePatchRect`，沿用原血条的纹理、遮罩和尺寸。项目依赖的 RitsuLib 0.5.20 `FromLeft` 预测色带会被剩余真实生命裁剪，不能直接表达独立临时生命层；因此单独绘制两个覆盖色带，按最大生命计算比例，并用裁剪容器保证少量临时生命不会被九宫格最小边距放大。只改战斗生命条，不将临时生命冒充顶部栏的真实生命。无限生命显示保持原样。

所有补丁为 Prefix 或 Postfix，无 Transpiler；未修改官方或 RitsuLib。

## 验证

运行 `docs/temporary-health/Verify.ps1`，在内存中编译生产源码并使用实际游戏 DLL 检查原生扣血结果、溢出伤害与死亡标记、格挡和 Buffer 优先、叠加、小数截断、治疗、界面通知、战后及重置清理、战外保护、颜色分层边界和循环、极端整数、两端确定性操作及原生 CreatureState/PowerState 网络往返。不写出 DLL 或 PCK。

测试直接调用生产补丁与官方扣血方法，不在 PowerShell 中注入 Harmony。尚未执行 Godot 场景渲染、真实双客户端联机和整局实测。
