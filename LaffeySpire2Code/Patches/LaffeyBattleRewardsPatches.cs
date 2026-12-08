using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using MegaCrit.Sts2.Core.Nodes.Screens;
using LaffeySpire2.LaffeySpire2Code.Nodes.Ui;
using STS2RitsuLib.Patching.Models;

namespace LaffeySpire2.LaffeySpire2Code.Patches;

public sealed class LaffeyBattleRewardsShownPatch : IPatchMethod
{
    public static string PatchId => "laffey_battle_rewards_shown";
    public static string Description => "Animate the Laffey battle results artwork";
    public static bool IsCritical => false;
    public static ModPatchTarget[] GetTargets() => [new(typeof(NRewardsScreen), nameof(NRewardsScreen.AfterOverlayShown))];
    [HarmonyPrefix]
    public static void Prefix(NRewardsScreen __instance) => NLaffeyBattleRewards.Find(__instance)?.ShowPresentation();
    [HarmonyPostfix]
    public static void Postfix(NRewardsScreen __instance, ref Tween? ____fadeTween) =>
        NLaffeyBattleRewards.Find(__instance)?.AnimatePresentation(ref ____fadeTween);
}

public sealed class LaffeyBattleRewardsHiddenPatch : IPatchMethod
{
    public static string PatchId => "laffey_battle_rewards_hidden";
    public static string Description => "Hide the Laffey artwork below other overlays";
    public static bool IsCritical => false;
    public static ModPatchTarget[] GetTargets() => [new(typeof(NRewardsScreen), nameof(NRewardsScreen.AfterOverlayHidden))];
    [HarmonyPostfix]
    public static void Postfix(NRewardsScreen __instance) => NLaffeyBattleRewards.Find(__instance)?.HidePresentation();
}

public sealed class LaffeyBattleRewardsProceedPatch : IPatchMethod
{
    public static string PatchId => "laffey_battle_rewards_proceed";
    public static string Description => "Keep the native proceed button in the Laffey results layout";
    public static bool IsCritical => false;
    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(NProceedButton), "get_ShowPos"), new(typeof(NProceedButton), "get_HidePos")];
    [HarmonyPrefix]
    public static bool Prefix(NProceedButton __instance, System.Reflection.MethodBase __originalMethod, ref Vector2 __result)
    {
        if (__instance.GetParent() is not NRewardsScreen screen ||
            NLaffeyBattleRewards.Find(screen) is not { } presentation) return true;
        __result = presentation.ProceedPosition(__originalMethod.Name == "get_HidePos");
        return false;
    }
}

public sealed class LaffeyBattleRewardsHoverTipPatch : IPatchMethod
{
    public static string PatchId => "laffey_battle_rewards_hover_tip";
    public static string Description => "Display reward button hovertips on the right side in Laffey's custom battle rewards screen";
    public static bool IsCritical => false;
    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(NHoverTipSet), nameof(NHoverTipSet.SetAlignment),
            [typeof(Control), typeof(HoverTipAlignment)])
    ];

    [HarmonyPrefix]
    public static bool Prefix(NHoverTipSet __instance, Control node, HoverTipAlignment alignment)
    {
        if (alignment != HoverTipAlignment.Left ||
            node is not NRewardButton button ||
            !IsInLaffeyRewards(button))
            return true;

        var rect = button.GetGlobalRect();
        float pad = 48f * Mathf.Max(0.5f, button.GetGlobalTransform().Scale.X);
        __instance.SetAlignment(
            new Rect2(rect.Position, new Vector2(rect.Size.X + pad, rect.Size.Y)),
            HoverTipAlignment.Right);
        return false;
    }

    private static bool IsInLaffeyRewards(Node node)
    {
        for (Node? current = node.GetParent(); current != null; current = current.GetParent())
        {
            if (current is NRewardsScreen screen)
                return NLaffeyBattleRewards.Find(screen) != null;
        }

        return false;
    }
}
