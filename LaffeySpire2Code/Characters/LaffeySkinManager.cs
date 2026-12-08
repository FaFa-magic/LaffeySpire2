namespace LaffeySpire2.LaffeySpire2Code.Characters;

public enum LaffeySkin
{
	Default,
	VariantTwo,
	VariantThree,
	VariantFour,
	VariantFive,
	VariantSix,
	VariantEight,
	VariantNine,
	VariantTen,
	VariantEleven,
	VariantTwelve,
	VariantG,
	VariantH
}

public sealed record LaffeySkinDefinition(
	LaffeySkin Id,
	string Painting,
	string RewardBackground,
	string SpineSkeletonDataPath,
	string MerchantAnimPath,
	string RestSiteAnimPath);

public static class LaffeySkinManager
{
	private const string AnimationRoot = "res://LaffeySpire2/animations/characters/Laffey";
	private const string SceneRoot = "res://LaffeySpire2/scenes/characters";

	private static readonly IReadOnlyDictionary<LaffeySkin, LaffeySkinDefinition> Skins =
		new Dictionary<LaffeySkin, LaffeySkinDefinition>
		{
			[LaffeySkin.Default] = Create(LaffeySkin.Default, "lafei", ""),
			[LaffeySkin.VariantTwo] = Create(LaffeySkin.VariantTwo, "lafei_2", "_2"),
			[LaffeySkin.VariantThree] = Create(LaffeySkin.VariantThree, "lafei_3", "_3", "bg_101"),
			[LaffeySkin.VariantFour] = Create(LaffeySkin.VariantFour, "lafei_4", "_4", "bg_102"),
			[LaffeySkin.VariantFive] = Create(LaffeySkin.VariantFive, "lafei_5", "_5"),
			[LaffeySkin.VariantSix] = Create(LaffeySkin.VariantSix, "lafei_6", "_6", "bg_120"),
			[LaffeySkin.VariantEight] = Create(LaffeySkin.VariantEight, "lafei_8", "_8", "bg_113"),
			[LaffeySkin.VariantNine] = Create(LaffeySkin.VariantNine, "lafei_9", "_9", "bg_109"),
			[LaffeySkin.VariantTen] = Create(LaffeySkin.VariantTen, "lafei_10", "_10", "bg_158"),
			[LaffeySkin.VariantEleven] = Create(LaffeySkin.VariantEleven, "lafei_11", "_11"),
			[LaffeySkin.VariantTwelve] = Create(LaffeySkin.VariantTwelve, "lafei_12", "_12"),
			[LaffeySkin.VariantG] = Create(LaffeySkin.VariantG, "lafei_g", "_g"),
			[LaffeySkin.VariantH] = Create(LaffeySkin.VariantH, "lafei_h", "_h")
		};

	public static LaffeySkinDefinition GetDefinition(LaffeySkin skin) => Skins[skin];

	private static LaffeySkinDefinition Create(LaffeySkin id, string resourceName, string sceneSuffix, string rewardBackground = "harbor")
	{
		return new(
			id,
			resourceName,
			rewardBackground,
			$"{AnimationRoot}/{resourceName}_spine.tres",
			$"{SceneRoot}/laffey_merchant{sceneSuffix}.tscn",
			$"{SceneRoot}/laffey_rest_site{sceneSuffix}.tscn");
	}
}
