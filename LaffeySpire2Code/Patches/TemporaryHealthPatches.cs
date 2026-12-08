using System.Runtime.CompilerServices;
using System.Threading;
using Godot;
using HarmonyLib;
using LaffeySpire2.LaffeySpire2Code.Combat;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Patching.Models;

namespace LaffeySpire2.LaffeySpire2Code.Patches;

public sealed class TemporaryHealthCalculationPatch : IPatchMethod
{
	[ThreadStatic]
	private static Dictionary<Creature, int>? _absorption;

	private static readonly ConditionalWeakTable<DamageResult, Dictionary<Creature, int>> Pending = new();

	public static string PatchId => "laffey_temporary_health_calculation";
	public static string Description => "Track absorption for each native damage calculation";
	public static bool IsCritical => true;
	public static ModPatchTarget[] GetTargets() => [new(typeof(CreatureCmd), "GetDamageResults")];

	[HarmonyPrefix]
	public static void Prefix(out Dictionary<Creature, int>? __state)
	{
		__state = _absorption;
		_absorption = new();
	}

	[HarmonyPostfix]
	public static void Postfix(DamageResults __result)
	{
		if (_absorption is { Count: > 0 } amounts)
			Pending.Add(__result.original, amounts);
	}

	[HarmonyFinalizer]
	public static void Finalizer(Dictionary<Creature, int>? __state) => _absorption = __state;

	internal static decimal PreviewLoss(Creature creature, decimal amount)
	{
		int reserved = _absorption?.GetValueOrDefault(creature) ?? 0;
		int absorbed = Math.Min(Math.Max(0, TemporaryHealth.Get(creature) - reserved), (int)Math.Clamp(amount, 0m, 999999999m));
		if (absorbed > 0 && _absorption != null)
			_absorption[creature] = reserved + absorbed;
		return amount - absorbed;
	}

	internal static void Commit(DamageResults results)
	{
		if (!Pending.TryGetValue(results.original, out var amounts))
			return;

		Pending.Remove(results.original);
		foreach (var (creature, amount) in amounts)
			TemporaryHealth.Absorb(creature, amount);
	}
}

public sealed class TemporaryHealthLossPatch : IPatchMethod
{
	public static string PatchId => "laffey_temporary_health_loss";
	public static string Description => "Include temporary health in the native HP loss and overkill forecast";
	public static bool IsCritical => true;
	public static ModPatchTarget[] GetTargets() =>
		[new(typeof(Creature), nameof(Creature.LoseHpInternal), [typeof(decimal), typeof(bool)])];

	[HarmonyPrefix]
	[HarmonyPriority(Priority.Last)]
	public static void Prefix(Creature __instance, bool dryRun, ref decimal amount)
	{
		if (dryRun)
			amount = TemporaryHealthCalculationPatch.PreviewLoss(__instance, amount);
		else if (!TemporaryHealthCommitPatch.IsApplyingDamage)
			amount = TemporaryHealth.Absorb(__instance, amount);
	}
}

public sealed class TemporaryHealthCommitPatch : IPatchMethod
{
	private static readonly AsyncLocal<bool> ApplyingDamage = new();
	internal static bool IsApplyingDamage => ApplyingDamage.Value;

	public static string PatchId => "laffey_temporary_health_commit";
	public static string Description => "Consume the temporary health absorbed by the committed damage result";
	public static bool IsCritical => true;
	public static ModPatchTarget[] GetTargets() => [new(typeof(CreatureCmd), "ApplyDamageResults")];

	[HarmonyPrefix]
	public static void Prefix(DamageResults results, out bool __state)
	{
		__state = ApplyingDamage.Value;
		ApplyingDamage.Value = true;
		TemporaryHealthCalculationPatch.Commit(results);
	}

	[HarmonyFinalizer]
	public static void Finalizer(bool __state) => ApplyingDamage.Value = __state;
}

public sealed class TemporaryHealthKillPatch : IPatchMethod
{
	public static string PatchId => "laffey_temporary_health_kill";
	public static string Description => "Keep explicit death commands independent of temporary health";
	public static bool IsCritical => true;
	public static ModPatchTarget[] GetTargets() =>
	[
		new(typeof(CreatureCmd), "KillWithoutCheckingWinCondition", [typeof(Creature), typeof(CardModel), typeof(bool), typeof(int)])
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
