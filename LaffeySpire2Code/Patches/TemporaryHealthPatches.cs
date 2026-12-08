using Godot;
using HarmonyLib;
using LaffeySpire2.LaffeySpire2Code.Combat;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Patching.Models;

namespace LaffeySpire2.LaffeySpire2Code.Patches;

public sealed class TemporaryHealthLossPatch : IPatchMethod
{
	public static string PatchId => "laffey_temporary_health_loss";
	public static string Description => "Absorb committed HP loss after native damage mitigation";
	public static bool IsCritical => true;
	public static ModPatchTarget[] GetTargets() =>
	[
		new(typeof(Creature), nameof(Creature.LoseHpInternal), [typeof(decimal), typeof(ValueProp)])
	];

	[HarmonyPrefix]
	[HarmonyPriority(Priority.Last)]
	public static void Prefix(Creature __instance, ref decimal amount) => amount = TemporaryHealth.Absorb(__instance, amount);
}

public sealed class TemporaryHealthKillPatch : IPatchMethod
{
	public static string PatchId => "laffey_temporary_health_kill";
	public static string Description => "Keep explicit death commands independent of temporary health";
	public static bool IsCritical => true;
	public static ModPatchTarget[] GetTargets() =>
	[
		new(typeof(CreatureCmd), "KillWithoutCheckingWinCondition", [typeof(Creature), typeof(bool), typeof(int)])
	];

	[HarmonyPrefix]
	public static void Prefix(Creature creature) => TemporaryHealth.Clear(creature);
}

public sealed class TemporaryHealthBarPatch : IPatchMethod
{
	public static string PatchId => "laffey_temporary_health_bar";
	public static string Description => "Display temporary health as cycling left-origin rainbow layers";
	public static bool IsCritical => true;
	public static ModPatchTarget[] GetTargets() =>
	[
		new(typeof(NHealthBar), nameof(NHealthBar.RefreshValues)),
		new(typeof(NHealthBar), nameof(NHealthBar.SetCreature), [typeof(Creature)]),
		new(typeof(NHealthBar), "SetHpBarContainerSizeWithOffsetsImmediately", [typeof(Vector2)])
	];

	[HarmonyPostfix]
	[HarmonyPriority(Priority.Last)]
	public static void Postfix(NHealthBar __instance, Creature? ____creature, Control? ____hpForeground, MegaLabel? ____hpLabel) =>
		TemporaryHealthBar.Refresh(__instance, ____creature, ____hpForeground, ____hpLabel);
}
