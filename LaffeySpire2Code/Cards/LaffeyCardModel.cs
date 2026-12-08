using LaffeySpire2.LaffeySpire2Code.Characters;
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace LaffeySpire2.LaffeySpire2Code.Cards;

[RegisterCard(typeof(LaffeyCardPool), Inherit = true)]
public abstract class LaffeyCardModel : ModCardTemplate
{
	protected LaffeyCardModel(int energyCost, CardType type, CardRarity rarity, TargetType targetType, bool shouldShowInCardLibrary = true)
		: base(energyCost, type, rarity, targetType, shouldShowInCardLibrary)
	{
	}

	public override CardAssetProfile AssetProfile => new(
		PortraitPath: $"res://LaffeySpire2/images/cards/{GetType().Name}.png",
		OverlayScenePath: "res://LaffeySpire2/scenes/ui/laffey_card_banner_layout.tscn",
		BannerTexturePath: "res://LaffeySpire2/images/card_frames/laffey_Banner.png",
		AncientBannerPath: "res://LaffeySpire2/images/card_frames/laffey_Banner.png",
		AncientBorderPath: "res://LaffeySpire2/images/card_frames/janus_ancient.png",
		AncientBorderMaterialPath: "res://LaffeySpire2/materials/cards/janus_ancient_border_opaque.tres",
		FramePath: Type switch
		{
			CardType.Attack => "res://LaffeySpire2/images/card_frames/laffey_attack.png",
			CardType.Skill => "res://LaffeySpire2/images/card_frames/laffey_skill.png",
			CardType.Power => "res://LaffeySpire2/images/card_frames/laffey_power.png",
			_ => ""
		}
	);
}
