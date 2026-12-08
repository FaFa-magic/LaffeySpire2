using LaffeySpire2.LaffeySpire2Code.Combat;
using LaffeySpire2.LaffeySpire2Code.Powers;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace LaffeySpire2.LaffeySpire2Code.Potions;

public sealed class CarrotSoda : LaffeyPotionModel
{
	public override PotionRarity Rarity => PotionRarity.Common;
	public override PotionUsage Usage => PotionUsage.CombatOnly;
	public override TargetType TargetType => TargetType.Self;

	protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<TemporaryHealthPower>(12M)];

	protected override IEnumerable<IHoverTip> AdditionalHoverTips => [HoverTipFactory.FromPower<TemporaryHealthPower>(DynamicVars["TemporaryHealthPower"].IntValue)];

	protected override Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
	{
		AssertValidForTargetedPotion(target);
		return TemporaryHealth.Gain(choiceContext, target, DynamicVars["TemporaryHealthPower"].BaseValue, Owner.Creature);
	}
}
