param(
    [string]$GameDataDir = 'D:/STEAM/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64'
)
$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$project = [xml](Get-Content (Join-Path $projectRoot 'LaffeySpire2.csproj') -Raw)
$ritsuVersion = ($project.Project.ItemGroup.PackageReference | Where-Object Include -EQ 'STS2.RitsuLib').Version
$ritsuDir = Join-Path $env:USERPROFILE ".nuget/packages/sts2.ritsulib/$ritsuVersion/lib/net9.0"
$sdkDir = Join-Path 'C:/Program Files/dotnet/sdk' ((& dotnet --version).Trim())
Add-Type -Path (Join-Path $sdkDir 'Roslyn/bincore/Microsoft.CodeAnalysis.dll')
Add-Type -Path (Join-Path $sdkDir 'Roslyn/bincore/Microsoft.CodeAnalysis.CSharp.dll')
$parseOptions = [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default.WithLanguageVersion([Microsoft.CodeAnalysis.CSharp.LanguageVersion]::Preview)
$globalSource = 'global using System; global using System.Collections.Generic; global using System.IO; global using System.Linq; global using System.Threading.Tasks;'
$trees = [System.Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
$trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($globalSource, $parseOptions))
foreach ($file in Get-ChildItem (Join-Path $projectRoot 'LaffeySpire2Code') -Recurse -Filter '*.cs') {
    $trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName), $parseOptions, $file.FullName))
}
$references = [System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
$refRoot = Get-ChildItem 'C:/Program Files/dotnet/packs/Microsoft.NETCore.App.Ref' -Directory | Where-Object Name -Like '9.*' | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
foreach ($file in Get-ChildItem (Join-Path $refRoot.FullName 'ref/net9.0') -Filter '*.dll') {
    $references.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($file.FullName))
}
$paths = @((Join-Path $GameDataDir 'sts2.dll'), (Join-Path $GameDataDir '0Harmony.dll'), (Join-Path $GameDataDir 'GodotSharp.dll'))
$paths += (Get-ChildItem $ritsuDir -Filter '*.dll').FullName
foreach ($path in $paths) {
    $references.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($path))
    [void][Reflection.Assembly]::LoadFrom($path)
}
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$production = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('LaffeyRelicProductionChecks', $trees, $references, $options)
$errors = @($production.GetDiagnostics() | Where-Object Severity -EQ 'Error')
if ($errors.Count -gt 0) {
    $errors | Select-Object -First 12 | ForEach-Object { $_.ToString() }
    throw "Production compilation failed: $($errors.Count) errors."
}
Write-Output "PASS: $($trees.Count - 1) production sources against installed game and complete RitsuLib $ritsuVersion assemblies."
$checks = @'
using System.Runtime.CompilerServices;
using HarmonyLib;
using LaffeySpire2.LaffeySpire2Code.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace LaffeySpire2.LaffeySpire2Code.Characters
{
    public static class LaffeyCharacter { public const string CharacterId = "Laffey"; }
}

namespace LaffeySpire2.LaffeySpire2Code.Relics
{
    public sealed class HuggyPillowOfBravery { }
}

namespace MegaCrit.Sts2.Core.Commands
{
    public static class CreatureCmd
    {
        public static int Calls;
        public static Task<decimal> GainBlock(Creature creature, BlockVar block, CardPlay? play)
        {
            if (block.Props != ValueProp.Unpowered || play != null) throw new InvalidOperationException("Wrong block source.");
            Calls++;
            creature.GainBlockInternal(block.BaseValue);
            return Task.FromResult(block.BaseValue);
        }
    }
}

public static class RelicChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static Creature Creature()
    {
        var player = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
        var creature = new Creature(player, 60, 60) { CombatState = new CombatState() };
        AccessTools.Field(typeof(Player), "<Creature>k__BackingField").SetValue(player, creature);
        return creature;
    }

    private static T Relic<T>(Creature owner) where T : RelicModel
    {
        var relic = (T)ModelDb.Relic<T>().ToMutable();
        relic.Owner = owner.Player!;
        return relic;
    }

    private static void Vulnerable(Creature creature, int amount)
    {
        creature.GetPower<VulnerablePower>()?.RemoveInternal();
        if (amount > 0) ModelDb.Power<VulnerablePower>().ToMutable().ApplyInternal(creature, amount);
    }

    public static async Task Run()
    {
        ModelDb.Inject(typeof(SlumberBlanket));
        ModelDb.Inject(typeof(UnsinkableOath));
        ModelDb.Inject(typeof(VulnerablePower));
        Check(ModelDb.Relic<SlumberBlanket>().Rarity == RelicRarity.Uncommon, "Wrong blanket rarity.");
        Check(ModelDb.Relic<UnsinkableOath>().Rarity == RelicRarity.Rare, "Wrong oath rarity.");
        var context = new ThrowingPlayerChoiceContext();
        foreach (int initial in new[] { 0, 1, 12, 15, 16, 17, 100 })
        {
            var owner = Creature();
            var ally = Creature();
            var relic = Relic<SlumberBlanket>(owner);
            owner.GainBlockInternal(initial);
            int flashes = 0;
            relic.Flashed += (_, _) => flashes++;
            await relic.BeforeSideTurnEndEarly(context, CombatSide.Enemy, new[] { owner });
            await relic.BeforeSideTurnEndEarly(context, CombatSide.Player, new[] { ally });
            Check(owner.Block == initial && flashes == 0, "Another side or player's turn triggered block.");
            int calls = CreatureCmd.Calls;
            await relic.BeforeSideTurnEndEarly(context, CombatSide.Player, new[] { owner, ally });
            Check(owner.Block == initial + (initial < 16 ? 4 : 0) && ally.Block == 0
                && flashes == (initial < 16 ? 1 : 0) && CreatureCmd.Calls - calls == flashes, "Block boundary, ownership or flash mismatch.");
        }
        var repeatedOwner = Creature();
        var repeated = Relic<SlumberBlanket>(repeatedOwner);
        for (int i = 0; i < 5; i++)
            await repeated.BeforeSideTurnEndEarly(context, CombatSide.Player, new[] { repeatedOwner });
        Check(repeatedOwner.Block == 16, "Extra owner turns or live block checks failed.");
        repeatedOwner.SetCurrentHpInternal(0);
        repeatedOwner.LoseBlockInternal(16);
        await repeated.BeforeSideTurnEndEarly(context, CombatSide.Player, new[] { repeatedOwner });
        Check(repeatedOwner.Block == 0, "Dead owner gained block.");
        Console.WriteLine("PASS: blanket boundaries including 15->19 and 16->16, owning-player and side guards, extra owner turns, native block mutation and dead-owner exclusion (block command replaced by a test double).");

        foreach (int stacks in new[] { 0, 1, 2, 3, 4, 100 })
        {
            var owner = Creature();
            var ally = Creature();
            var relic = Relic<UnsinkableOath>(owner);
            Vulnerable(owner, stacks);
            Vulnerable(ally, 10);
            int before = owner.GetPowerAmount<VulnerablePower>();
            foreach (var props in new[] { ValueProp.Move, ValueProp.Unpowered, ValueProp.Unblockable | ValueProp.Unpowered })
            {
                decimal scale = relic.ModifyDamageMultiplicative(owner, 10, props, ally, null, null);
                Check(scale == (stacks >= 3 ? .6M : 1M), "Vulnerable threshold or damage type failed.");
                Check(relic.ModifyDamageMultiplicative(ally, 10, props, owner, null, null) == 1M, "Outgoing or ally damage changed.");
                Check(relic.ModifyDamageMultiplicative(null, 10, props, owner, null, null) == 1M, "Untargeted preview changed.");
                Check(relic.ModifyDamageMultiplicative(owner, 10, props, null, null, null) == scale, "Sourceless damage differs.");
            }
            decimal vulnerableScale = owner.GetPower<VulnerablePower>()?.ModifyDamageMultiplicative(owner, 10, ValueProp.Move, null, null, null) ?? 1M;
            decimal damage = 10 * vulnerableScale * relic.ModifyDamageMultiplicative(owner, 10, ValueProp.Move, null, null, null);
            Check(damage == (stacks == 0 ? 10M : stacks < 3 ? 15M : 9M), "Native Vulnerable and oath did not multiply.");
            Check(owner.GetPowerAmount<VulnerablePower>() == before, "Preview consumed Vulnerable.");
            var peer = Creature();
            var peerRelic = Relic<UnsinkableOath>(peer);
            Vulnerable(peer, stacks);
            Check(peerRelic.ModifyDamageMultiplicative(peer, 10, ValueProp.Move, null, null, null)
                == relic.ModifyDamageMultiplicative(owner, 10, ValueProp.Move, null, null, null), "Identical peer state differs.");
            Vulnerable(owner, 2);
            Check(relic.ModifyDamageMultiplicative(owner, 10, ValueProp.Move, ally, null, null) == 1M, "Dropping below threshold did not disable reduction.");
        }
        Console.WriteLine("PASS: oath at 0/1/2/3/4/100 Vulnerable, all incoming damage types, no effect on ally/outgoing/untargeted damage, native 1.5x Vulnerable times 0.6x reduction, live threshold changes and deterministic peer factors.");
    }
}
'@
$testTrees = [System.Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
$testTrees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($globalSource, $parseOptions))
foreach ($relative in @('Relics/SlumberBlanket.cs', 'Relics/UnsinkableOath.cs', 'Relics/LaffeyRelicModel.cs', 'Characters/LaffeyRelicPool.cs')) {
    $path = Join-Path $projectRoot "LaffeySpire2Code/$relative"
    $testTrees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($path), $parseOptions, $path))
}
$testTrees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($checks, $parseOptions))
$unit = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('LaffeyRelicUnitChecks', $testTrees, $references, $options)
$stream = [IO.MemoryStream]::new()
$result = $unit.Emit($stream)
if (!$result.Success) {
    $result.Diagnostics | Where-Object Severity -EQ 'Error' | Select-Object -First 12 | ForEach-Object { $_.ToString() }
    throw 'Relic unit checks did not compile.'
}
$assembly = [Reflection.Assembly]::Load($stream.ToArray())
$task = $assembly.GetType('RelicChecks').GetMethod('Run').Invoke($null, $null)
$null = $task.GetAwaiter().GetResult()
foreach ($language in @('zhs', 'eng')) {
    $localized = Get-Content (Join-Path $projectRoot "LaffeySpire2/localization/$language/relics.json") -Raw | ConvertFrom-Json -AsHashtable
    foreach ($relic in @('SLUMBER_BLANKET', 'UNSINKABLE_OATH')) {
        foreach ($field in @('title', 'description', 'flavor')) {
            if (!$localized.ContainsKey("LAFFEY_SPIRE2_RELIC_$relic.$field")) { throw "Missing localization: $language/$relic.$field" }
        }
    }
}
Write-Output 'PASS: relic localization. No DLL or PCK written. No live game or two-client multiplayer test performed.'
