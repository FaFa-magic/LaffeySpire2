param(
    [string]$GameDataDir = 'D:/STEAM/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64',
    [string]$RitsuPath
)
$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (!$RitsuPath) {
    $project = [xml](Get-Content (Join-Path $projectRoot 'LaffeySpire2.csproj') -Raw)
    $version = ($project.Project.ItemGroup.PackageReference | Where-Object Include -EQ 'STS2.RitsuLib').Version
    $RitsuPath = Join-Path $env:USERPROFILE ".nuget/packages/sts2.ritsulib/$version/lib/net9.0/STS2-RitsuLib.dll"
}
$sdkDir = Join-Path 'C:/Program Files/dotnet/sdk' ((& dotnet --version).Trim())
Add-Type -Path (Join-Path $sdkDir 'Roslyn/bincore/Microsoft.CodeAnalysis.dll')
Add-Type -Path (Join-Path $sdkDir 'Roslyn/bincore/Microsoft.CodeAnalysis.CSharp.dll')
$parseOptions = [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default.WithLanguageVersion([Microsoft.CodeAnalysis.CSharp.LanguageVersion]::Preview)
$trees = [System.Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
$trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText('global using System; global using System.Collections.Generic; global using System.IO; global using System.Linq; global using System.Threading.Tasks;', $parseOptions))
foreach ($file in Get-ChildItem (Join-Path $projectRoot 'LaffeySpire2Code') -Recurse -Filter '*.cs') {
    $trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName), $parseOptions, $file.FullName))
}
$checks = @'
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LaffeySpire2.LaffeySpire2Code.Combat;
using LaffeySpire2.LaffeySpire2Code.Patches;
using LaffeySpire2.LaffeySpire2Code.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Content;

public static class TemporaryHealthChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static Creature Creature(int hp = 40, int maxHp = 60)
    {
        var player = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
        var creature = new Creature(player, hp, maxHp) { CombatState = new CombatState() };
        AccessTools.Field(typeof(Player), "<Creature>k__BackingField").SetValue(player, creature);
        return creature;
    }

    private static void Grant(Creature creature, int amount)
    {
        var existing = creature.GetPower<TemporaryHealthPower>();
        if (existing == null) ModelDb.Power<TemporaryHealthPower>().ToMutable().ApplyInternal(creature, amount);
        else existing.SetAmount(existing.Amount + amount);
    }

    private static DamageResult Lose(Creature creature, decimal amount, ValueProp props = ValueProp.Unblockable | ValueProp.Unpowered)
    {
        TemporaryHealthCalculationPatch.Prefix(out var state);
        int before = TemporaryHealth.Get(creature);
        TemporaryHealthLossPatch.Prefix(creature, true, ref amount);
        var hp = creature.LoseHpInternal(amount, true);
        var result = new DamageResult(creature, props) { UnblockedDamage = hp.hpLost, WasTargetKilled = hp.killed, OverkillDamage = hp.overkillAmount };
        var results = new DamageResults { original = result };
        TemporaryHealthCalculationPatch.Postfix(results);
        TemporaryHealthCalculationPatch.Finalizer(state);
        Check(TemporaryHealth.Get(creature) == before, "Forecast changed temporary HP.");
        TemporaryHealthCommitPatch.Prefix(results, out var applying);
        TemporaryHealthCalculationPatch.Commit(results);
        decimal committed = result.UnblockedDamage;
        TemporaryHealthLossPatch.Prefix(creature, false, ref committed);
        creature.LoseHpInternal(committed);
        TemporaryHealthCommitPatch.Finalizer(applying);
        return result;
    }

    private static void SeedWireIds()
    {
        ModelIdSerializationCache.ResetForTest();
        foreach (string kind in new[] { "Category", "Entry" })
        {
            string stem = char.ToLowerInvariant(kind[0]) + kind.Substring(1);
            var names = (List<string>)AccessTools.Field(typeof(ModelIdSerializationCache), "_netIdTo" + kind + "NameMap").GetValue(null)!;
            var ids = (Dictionary<string, int>)AccessTools.Field(typeof(ModelIdSerializationCache), "_" + stem + "NameToNetIdMap").GetValue(null)!;
            foreach (var model in ModelDb.All.OrderBy(model => model.Id.ToString(), StringComparer.Ordinal))
            {
                string name = kind == "Category" ? model.Id.Category : model.Id.Entry;
                if (!ids.ContainsKey(name)) { ids[name] = names.Count; names.Add(name); }
            }
            AccessTools.PropertySetter(typeof(ModelIdSerializationCache), kind + "IdBitSize").Invoke(null,
                new object[] { Math.Max(1, (int)Math.Ceiling(Math.Log2(names.Count))) });
        }
        AccessTools.Field(typeof(ModelIdSerializationCache), "_initialized").SetValue(null, true);
    }

    private static byte[] Packet(Creature creature)
    {
        var state = new NetFullCombatState.CreatureState
        {
            playerId = 1, currentHp = creature.CurrentHp, maxHp = creature.MaxHp, block = creature.Block,
            powers = creature.Powers.Select(power => new NetFullCombatState.PowerState { id = power.Id, amount = power.Amount }).ToList()
        };
        var writer = new PacketWriter();
        state.Serialize(writer);
        return writer.Buffer.Take((writer.BitPosition + 7) / 8).ToArray();
    }

    public static void Run()
    {
        ModelDb.Inject(typeof(TemporaryHealthPower));
        ModelDb.Inject(typeof(BufferPower));
        SeedWireIds();
        Check(ModContentRegistry.GetFixedPublicEntry("LaffeySpire2", typeof(TemporaryHealthPower)) == "LAFFEY_SPIRE2_POWER_TEMPORARY_HEALTH_POWER", "Wrong power localization ID.");
        foreach (var target in TemporaryHealthCalculationPatch.GetTargets().Concat(TemporaryHealthCommitPatch.GetTargets()).Concat(TemporaryHealthLossPatch.GetTargets()).Concat(TemporaryHealthKillPatch.GetTargets()).Concat(TemporaryHealthBarPatch.GetTargets()))
            Check(AccessTools.Method(target.TargetType, target.MethodName, target.ParameterTypes) != null, "Missing native patch target.");
        foreach (string field in new[] { "_creature", "_hpForeground", "_hpLabel" })
            Check(AccessTools.Field(typeof(NHealthBar), field) != null, "Missing health bar injection field.");
        Check(!ModelDb.Power<TemporaryHealthPower>().ShouldScaleInMultiplayer, "Temporary HP must not scale with party size.");

        var creature = Creature();
        int hpEvents = 0, powerEvents = 0;
        creature.CurrentHpChanged += (_, _) => hpEvents++;
        creature.PowerDecreased += (_, _) => powerEvents++;
        Grant(creature, 30);
        var result = Lose(creature, 20);
        Check(creature.CurrentHp == 40 && TemporaryHealth.Get(creature) == 10 && result.UnblockedDamage == 0
            && !result.WasTargetKilled && hpEvents == 0 && powerEvents == 1, "Temporary HP loss altered real HP or failed to notify UI.");
        result = Lose(creature, 15);
        Check(creature.CurrentHp == 35 && TemporaryHealth.Get(creature) == 0 && !creature.HasPower<TemporaryHealthPower>()
            && result.UnblockedDamage == 5 && !result.WasTargetKilled && hpEvents == 1, "Spillover loss is wrong.");
        Grant(creature, 30);
        result = Lose(creature, 70);
        Check(creature.IsDead && result.WasTargetKilled && result.UnblockedDamage == 35 && result.OverkillDamage == 5, "Lethal or overkill metadata is wrong.");

        creature = Creature();
        Grant(creature, 30);
        creature.GainBlockInternal(12);
        var props = ValueProp.Move;
        decimal blocked = creature.DamageBlockInternal(20, props);
        Lose(creature, 20 - blocked, props);
        Check(creature.Block == 0 && creature.CurrentHp == 40 && TemporaryHealth.Get(creature) == 22, "Block was not consumed first.");
        creature.HealInternal(5);
        Check(creature.CurrentHp == 45 && TemporaryHealth.Get(creature) == 22 && creature.MaxHp == 60, "Healing changed temporary HP or maximum HP.");
        Lose(creature, 0);
        Lose(creature, -1);
        Lose(creature, 0.9m);
        Check(TemporaryHealth.Get(creature) == 22, "Zero, negative or fractional damage consumed HP.");
        Lose(creature, 2.9m);
        Check(TemporaryHealth.Get(creature) == 20 && creature.CurrentHp == 45, "Fractional loss differs from native integer truncation.");
        Grant(creature, 100);
        Check(TemporaryHealth.Get(creature) == 120 && creature.MaxHp == 60, "Stacking or overcap failed.");

        var buffer = ModelDb.Power<BufferPower>().ToMutable();
        buffer.ApplyInternal(creature, 1);
        decimal reduced = buffer.ModifyHpLostAfterOstyLate(creature, 100, props, null, null);
        Lose(creature, reduced, props);
        Check(TemporaryHealth.Get(creature) == 120 && creature.CurrentHp == 45, "Buffer did not protect temporary HP.");
        buffer.RemoveInternal();
        TemporaryHealthKillPatch.Prefix(creature);
        result = Lose(creature, creature.CurrentHp);
        Check(creature.IsDead && !creature.HasPower<TemporaryHealthPower>() && result.WasTargetKilled, "Explicit death was blocked by temporary HP.");

        creature = Creature();
        Grant(creature, 400);
        creature.Player!.AfterCombatEnd();
        Check(creature.CurrentHp == 40 && creature.MaxHp == 60 && !creature.HasPower<TemporaryHealthPower>(), "Temporary HP escaped combat or cleanup changed real HP.");
        Grant(creature, 30);
        creature.Reset();
        Check(!creature.HasPower<TemporaryHealthPower>(), "Combat reset leaked temporary HP.");
        Grant(creature, 30);
        creature.CombatState = null;
        Lose(creature, 10);
        Check(creature.CurrentHp == 30 && TemporaryHealth.Get(creature) == 0, "Temporary HP worked outside combat.");
        Console.WriteLine("PASS: native HP loss and death metadata, block and Buffer precedence, fractional loss, stacking, healing, UI events, combat teardown/reset and out-of-combat guard.");

        Check(TemporaryHealth.Format(40, 30, 60) == "40(+30)/60" && TemporaryHealth.Format(40, 0, 60) == "40/60", "Wrong HP label format.");
        foreach (int maxHp in new[] { 1, 2, 3, 60, 999999999 })
        {
            foreach (int amount in new[] { 1, maxHp, 999999999, int.MaxValue })
            {
                var layers = TemporaryHealth.GetLayers(amount, maxHp);
                long layer = ((long)amount - 1) / maxHp;
                Check(layers.ColorIndex == layer % 7 && layers.BackgroundColorIndex == (layer + 6) % 7
                    && layers.HasBackground == (layer > 0) && layers.Fill > 0 && layers.Fill <= 1, "Layer overflow or invalid fill.");
            }
        }
        Check(TemporaryHealth.GetLayers(30, 60) == new TemporaryHealthLayers(0, 6, false, .5f), "30/60 must be half orange.");
        Check(TemporaryHealth.GetLayers(90, 60) == new TemporaryHealthLayers(1, 0, true, .5f), "90/60 must be half yellow over full orange.");
        Check(TemporaryHealth.GetLayers(420, 60) == new TemporaryHealthLayers(6, 5, true, 1), "Violet must be followed by red.");
        Check(TemporaryHealth.GetLayers(450, 60) == new TemporaryHealthLayers(0, 6, true, .5f), "Red must be followed by orange.");
        Check(TemporaryHealth.GetLayers(0, 60).Fill == 0 && TemporaryHealth.GetLayers(30, 0).Fill == 0, "Empty layers or zero maximum are invalid.");
        Console.WriteLine("PASS: HP text, half-width fill, full-layer boundaries, orange/yellow/green/blue/indigo/violet/red cycles, second cycle and extreme integer inputs.");

        var host = Creature();
        var peer = Creature();
        Grant(host, 450);
        Grant(peer, 450);
        foreach (decimal loss in new[] { 0m, .5m, 17m, 60m, 130m, 200m, 4.5m, 60m })
        {
            var a = Lose(host, loss);
            var b = Lose(peer, loss);
            Check(a.UnblockedDamage == b.UnblockedDamage && a.WasTargetKilled == b.WasTargetKilled
                && a.OverkillDamage == b.OverkillDamage && Packet(host).SequenceEqual(Packet(peer)), "Peer state differs after identical loss.");
            var reader = new PacketReader();
            reader.Reset(Packet(host));
            var decoded = new NetFullCombatState.CreatureState();
            decoded.Deserialize(reader);
            Check(decoded.currentHp == host.CurrentHp && decoded.maxHp == host.MaxHp
                && decoded.powers.Sum(power => power.amount) == TemporaryHealth.Get(host), "Native packet lost temporary HP.");
        }
        Console.WriteLine("PASS: deterministic peer traces and native CreatureState/PowerState network round-trips; no local-only gameplay state.");
    }
}
'@
$trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($checks, $parseOptions))
$references = [System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
$refRoot = Get-ChildItem 'C:/Program Files/dotnet/packs/Microsoft.NETCore.App.Ref' -Directory | Where-Object Name -Like '9.*' | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
foreach ($file in Get-ChildItem (Join-Path $refRoot.FullName 'ref/net9.0') -Filter '*.dll') {
    $references.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($file.FullName))
}
$paths = @((Join-Path $GameDataDir 'sts2.dll'), (Join-Path $GameDataDir '0Harmony.dll'), (Join-Path $GameDataDir 'GodotSharp.dll'))
$paths += (Get-ChildItem (Split-Path $RitsuPath) -Filter '*.dll').FullName
foreach ($path in $paths) {
    $references.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($path))
    [void][Reflection.Assembly]::LoadFrom($path)
}
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$compilation = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('LaffeyTemporaryHealthChecks', $trees, $references, $options)
$stream = [IO.MemoryStream]::new()
$result = $compilation.Emit($stream)
if (!$result.Success) {
    $result.Diagnostics | Where-Object Severity -EQ 'Error' | ForEach-Object { $_.ToString() }
    throw 'Temporary health checks did not compile.'
}
$assembly = [Reflection.Assembly]::Load($stream.ToArray())
$assembly.GetType('TemporaryHealthChecks').GetMethod('Run').Invoke($null, $null)
Write-Output 'PASS: production compilation and native API targets. No DLL or PCK written. UI rendering and live two-client multiplayer remain unverified.'
