using LaffeySpire2.LaffeySpire2Code.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace LaffeySpire2.LaffeySpire2Code.Combat;

public static class TemporaryHealth
{
	public static int Get(Creature creature) => creature.CombatState != null && creature.IsAlive
		? Math.Max(0, creature.GetPowerAmount<TemporaryHealthPower>())
		: 0;

	public static Task Gain(PlayerChoiceContext choiceContext, Creature creature, decimal amount, Creature? applier = null, CardModel? cardSource = null)
	{
		if (creature.CombatState == null || creature.IsDead || amount < 1)
			return Task.CompletedTask;

		return PowerCmd.Apply<TemporaryHealthPower>(choiceContext, creature, Math.Clamp(amount, 0m, 999999999m), applier, cardSource);
	}

	public static decimal Absorb(Creature creature, decimal amount)
	{
		int absorbed = Math.Min(Get(creature), (int)Math.Clamp(amount, 0m, 999999999m));
		if (absorbed == 0)
			return amount;

		creature.GetPower<TemporaryHealthPower>()!.Consume(absorbed);
		return amount - absorbed;
	}

	public static void Clear(Creature creature) => creature.GetPower<TemporaryHealthPower>()?.RemoveInternal();

	public static string Format(int currentHp, int temporaryHp, int maxHp) => temporaryHp > 0
		? $"{currentHp}(+{temporaryHp})/{maxHp}"
		: $"{currentHp}/{maxHp}";

	public static TemporaryHealthLayers GetLayers(int temporaryHp, int maxHp)
	{
		if (temporaryHp <= 0 || maxHp <= 0)
			return default;

		int layer = (temporaryHp - 1) / maxHp;
		int amount = (temporaryHp - 1) % maxHp + 1;
		return new(layer % 7, (layer % 7 + 6) % 7, layer > 0, (float)amount / maxHp);
	}
}

public readonly record struct TemporaryHealthLayers(int ColorIndex, int BackgroundColorIndex, bool HasBackground, float Fill);
