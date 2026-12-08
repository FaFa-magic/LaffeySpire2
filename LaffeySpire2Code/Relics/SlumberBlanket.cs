using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace LaffeySpire2.LaffeySpire2Code.Relics;

public sealed class SlumberBlanket : LaffeyRelicModel
{
	public override RelicRarity Rarity => RelicRarity.Uncommon;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
		[new DynamicVar("BlockThreshold", 16M), new BlockVar(4M, ValueProp.Unpowered)];

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
		[HoverTipFactory.Static(StaticHoverTip.Block)];

	public override async Task BeforeSideTurnEndEarly(
		PlayerChoiceContext choiceContext,
		CombatSide side,
		IEnumerable<Creature> participants)
	{
		Creature creature = Owner.Creature;
		if (side != CombatSide.Player || !participants.Contains(creature) || creature.IsDead
			|| creature.Block >= DynamicVars["BlockThreshold"].IntValue)
			return;

		Flash();
		await CreatureCmd.GainBlock(creature, DynamicVars.Block, null);
	}
}
