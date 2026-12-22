param(
    [Parameter(Mandatory)][string]$GamePath,
    # Optional: ResearchIconAtlas entry names (one per line), from tests/AtlasKeys.py. Enables icon availability checks.
    [string]$AtlasKeys,
    # Optional: the v0.1.3 QuestEngine.cs. Every mission text that is not a production chain must behave identically.
    [string]$Baseline
)
# Run in a fresh PowerShell 7 process. Reads installed XML (items, terrain, recipe sets, auto-crafters, language),
# not Unity, the game process or player data. Inventory is simulated.
$ErrorActionPreference = 'Stop'
$src = "$PSScriptRoot/../QuestAssistant/src"
$strip = '(?m)^using [^;]+;\r?\n'
$code = ((Get-Content "$src/QuestEngine.cs" -Raw) + (Get-Content "$src/ProductionChain.cs" -Raw) +
    (Get-Content "$PSScriptRoot/NativeFixture.cs" -Raw)) -replace $strip, ''
if ($Baseline) {
    $code += ((Get-Content $Baseline -Raw) -replace $strip, '' -replace 'namespace InferSSD', 'namespace InferSSD.Baseline') + @"
public class BaselineFixture {
    readonly InferSSD.Baseline.QuestEngine engine = new();
    public string Read(string text) {
        var result = engine.Describe(text);
        if (result == null) return "hidden";
        string view = result.Title;
        foreach (var r in result.Rows) view += "|" + r.Cost.Key + "=" + r.Count + "/" + r.Required + (r.Enough(r.Count) ? "+" : "-");
        return view;
    }
}
"@
}
$usings = "using System;`nusing System.Collections.Generic;`nusing System.Globalization;`nusing System.IO;`nusing System.Linq;`nusing System.Text.RegularExpressions;`nusing System.Xml.Linq;`n"
Add-Type -TypeDefinition ($usings + $code) -ReferencedAssemblies System.Xml.XDocument, System.Xml.ReaderWriter, System.Linq, System.Collections, System.Text.RegularExpressions, System.Runtime, System.Private.CoreLib
$data = Join-Path $GamePath 'Default/Data'
[Native]::Load($data)
if ($AtlasKeys) { [Native]::Atlas = [Collections.Generic.HashSet[string]]::new([string[]](Get-Content $AtlasKeys), [StringComparer]::InvariantCultureIgnoreCase) }
$lang = [xml](Get-Content "$GamePath/Default/Lang/master_language_data.xml" -Raw)
function MissionText([string]$key) {
    $lang.SelectSingleNode("//string[@name='MISSION_$key']").InnerText
}
function Output([string]$set, [string]$key) {
    [CraftData]::mRecipesForSet[$set].Find({ param($r) $r.Key -eq $key }).CraftedKey
}
function Hold([string]$key, [int]$count) { [Native]::Set($key, $count) }
$test = [Fixture]::new()
$script:count = 0
function Check([string]$text, [string]$expected) {
    $actual = $test.Read($text)
    if (!$actual.Contains($expected)) { throw "Expected $expected in $actual for $text" }
    $script:count++; "PASS $actual"
}
function Chain([string]$text, [string]$expected) {
    $actual = $test.Chain($text)
    if (!$actual.Contains($expected)) { throw "Expected $expected in $actual for $text" }
    $script:count++; "PASS $actual"
}
function Pass([string]$what) { $script:count++; "PASS $what" }

# ---- v0.1.3 regression checks: same inputs and expectations, now against the real linked catalog ----
$conveyor = [GenericAutoCrafterNew]::mMachinesByKey['ConveyorCrafter']
Hold BasicConveyorBelt 9; Hold TinPlate 2; Hold CopperWire 1; Hold RegularConveyorBelt 40
$belts = 'Chapter 2: ' + (MissionText Starter_MakeBelts)
Check ($belts -f 0,5) 'BasicConveyorBelt=9/5+|TinPlate=2/5-|CopperWire=1/5-'
Check ($belts -f 2,5) 'TinPlate=2/3-'
Check ($belts -f 3,5) 'TinPlate=2/2+|CopperWire=1/2-'
Hold CopperWire 2
Check ($belts -f 3,5) 'CopperWire=2/2+'
Check ($belts -f 5,5) 'hidden'
Check ($belts -f 6,5) '(per craft)'
Check ($belts -f 0,0) '(per craft)'
Check ($belts -f '?',5) '(per craft)'
Check ($belts -f 1,8) 'TinPlate=2/7-'
Check 'Chapter 2: Place a Conveyor Crafter.' '(per craft):|BasicConveyorCrafter=0/1-'
Check 'Supply wire to an unknown machine. 1/5' 'hidden'
Hold CopperCoil 12
Check (MissionText Starter_MakeCoils) 'CopperWire=2/8-'
Hold CopperCoil 19
Check (MissionText Starter_MakeCoils) 'CopperWire=2/1+'
Hold CopperCoil 20
Check (MissionText Starter_MakeCoils) 'hidden'
Hold CopperCoil 14
Check (MissionText Starter_MakeCoils) 'CopperWire=2/6-'
Check ((MissionText Vein_Analysers_Progress) -f 1) 'CopperWire=2/8-'
Hold (Output Manufacturer VeinAnalyser) 1
Check ((MissionText Vein_Analysers_Progress) -f 1) 'CopperWire=2/4-'
Check ((MissionText Phoenix_Extractors_Progress) -f 1) 'IronGearBox=0/6-'
Check (MissionText Chapter6_CraftLift) 'IronGearBox=0/3-'
Hold (Output Manufacturer 'Orbital Energy Transmitter Component') 10
Check ((MissionText Chapter9_ControllerComponents) -f 128) 'UltimateExperimentalPod=0/118-'
$conveyor.Recipe.CraftedAmount = 2
$test.Reset()
Check ($belts -f 0,5) 'BasicConveyorBelt=9/3+'
$conveyor.Recipe.CraftedAmount = 0
$test.Reset()
Check ($belts -f 0,5) '(per craft)'
$conveyor.Recipe.CraftedAmount = 1
$test.Reset()
$legacy = $script:count
"$legacy v0.1.3 quantity checks passed"

# ---- v0.1.4 production chains ----
$coils = MissionText Starter_MakeCoils
# Owner's in-game example: Copper Wire 3 held, no coils yet.
Hold CopperWire 3; Hold CopperCoil 0
Chain $coils 'materials 20 to make|machine=Coiler Plant@Coiler Plant|output=Copper Coil@Copper Coil 0/20 inventory-|dest=ServoMotor Maker@ServoMotor Maker'
Check $coils 'CopperWire=3/20-'
Hold CopperCoil 17
Chain $coils 'materials 3 to make|machine=Coiler Plant@Coiler Plant|output=Copper Coil@Copper Coil 17/20 inventory-'
Check $coils 'CopperWire=3/3+'
Hold CopperCoil 20
Chain $coils 'hidden'
Hold CopperCoil 25
Chain $coils 'hidden'
Hold CopperCoil 0
Pass 'Copper Coil chain: Copper Wire -> Coiler Plant -> Copper Coil held/20 -> Servomotor Maker; 20 validated by servomotormaker_cs cost'

# Production machine and output product resolution, from native recipe sets and auto-crafters.
Chain (MissionText Starter_StampTin) 'materials per craft|machine=Stamper Plant@Stamper Plant|output=Tin Plate@Tin Plate no-target'
Chain (MissionText Chapter7_BasicFluidHandling) 'machine=Pipe Extrusion Plant@Pipe Extrusion Plant|output=Iron Pipe@Iron Pipe no-target'
Chain (MissionText Chapter7_FirstClock) 'machine=Crystal Clock Maker@Crystal Clock Maker|output=Crystal Clock@Crystal Clock no-target'
Chain (MissionText Chapter8_Build_Steel_Alloy_Smelter) 'machine=Steel Alloy Smelter@Steel Alloy Smelter|output=Low Grade Steel Bar@Steel Bar no-target'
Chain (MissionText Chapter6_Enriched_Coal) 'machine=Coal Enricher@Coal Enricher|output=Enriched Coal@Enriched Coal no-target'
Chain (MissionText Chapter7_GenerateResinPower) 'machine=Resin Coal Infuser@Resin Coal Infuser|output=Resin-Infused Coal@Resin-Infused Coal no-target'
Chain (MissionText Chapter8_Build_Advanced_Machine_Block_Assembler) 'machine=Advanced Machine Block Assembler@Advanced Machine Block Assembler|output=Advanced Machine Block@Advanced Machine Block no-target'
Chain (MissionText Chapter7_Fuel_Turbine) 'machine=Refinery Controller@Refinery Controller|output=High Energy Composite Fuel@High Energy Composite Fuel no-target'
foreach ($key in 'Starter_StampTin','Chapter7_BasicFluidHandling','Chapter7_FirstClock','Chapter8_Build_Steel_Alloy_Smelter',
                 'Chapter6_Enriched_Coal','Chapter7_GenerateResinPower','Chapter8_Build_Advanced_Machine_Block_Assembler','Chapter7_Fuel_Turbine') {
    if ($test.Chain((MissionText $key)).Contains('|dest=')) { throw "${key}: destination invented" }
}
Pass 'no destination is shown where the mission names no native consumer of the product'

# Multiple ingredients and recipe choice.
Hold LowGradeSteelBar 1; Hold CrystalClock 3
Check (MissionText Chapter8_Build_Advanced_Machine_Block_Assembler) '(per craft):|LowGradeSteelBar=1/2-|CrystalClock=3/2+'
Check (MissionText Chapter7_Fuel_Turbine) '|RefinedLiquidResin=0/1-|EmptyFuelCanister=0/1-'
Check (MissionText Chapter8_Build_Steel_Alloy_Smelter) '|IronBar=0/1-|NickelBar=0/1-'
Check (MissionText Chapter7_FirstClock) '|CrystalDeposit=0/5-'
Chain ($belts -f 1,5) 'materials 4 to make|machine=Conveyor Crafter@ConveyorCrafter|output=Conveyor Belt@Conveyor Belt 1/5 counter-'
Pass 'three-input belt chain counts the quest counter (1/5), not the 40 belts in the inventory'
# Multi-output recipe: 20 coils at 2 per craft need 10 crafts.
$coil = [CraftData]::mRecipesForSet['Coiler'].Find({ param($r) $r.Key -eq 'copper coil' })
$coil.CraftedAmount = 2; $test.Reset()
Check $coils 'CopperWire=3/10-'
Chain $coils 'materials 20 to make'
$coil.CraftedAmount = 1; $test.Reset()

# Destination validation: a quest number is a target only when it equals the destination's native cost.
Chain 'Feed Copper Wire into a Coiler Plant. Collect 20 Copper Coils.' 'output=Copper Coil@Copper Coil no-target'
Chain 'Feed Copper Wire into a Coiler Plant. Collect 7 Copper Coils for a Servomotor Maker.' 'output=Copper Coil@Copper Coil no-target|dest=ServoMotor Maker@ServoMotor Maker'
Chain 'Feed Copper Wire into a Coiler Plant to make Copper Coils for a Servomotor Maker.' 'materials per craft|machine=Coiler Plant@Coiler Plant|output=Copper Coil@Copper Coil no-target|dest=ServoMotor Maker'
Pass 'unvalidated quest numbers are ignored; destination kept, quantities fall back to one craft'

# Unsupported and ambiguous objectives keep the v0.1.3 behaviour.
Chain (MissionText Starter_ExtrudeCopper) 'hidden'
Chain (MissionText Starter_Smelt_Copper) 'hidden'
Chain (MissionText Starter_PlaceMaker) 'hidden'
Chain (MissionText Starter_BuildMaker) 'flat'
Check (MissionText Starter_BuildMaker) 'ServoMotor Maker (per craft):|CopperCoil=0/20-|TinHousing=0/1-'
Chain 'Feed Tin Bars into a Stamper Plant and Copper Bars into an Extrusion Plant to make Tin Plates and Copper Wire.' 'hidden'
Chain 'Feed Coal into the Construction Paste Grinder.' 'hidden'
Pass 'unsupported (unnamed product, no machine, build-cost wording, two machines, optional-ingredient machine) -> v0.1.3 path'

# Quest transitions through Chapter 2: each text resolves independently; finished objectives hide.
Hold TinBar 4; Hold CopperCoil 0
$steps = @(
    @((MissionText Starter_StampTin), 'machine=Stamper Plant'),
    @((MissionText Starter_ExtrudeCopper), 'hidden'),
    @(($belts -f 0,5), 'Conveyor Belt 0/5 counter-'),
    @(($belts -f 4,5), 'materials 1 to make'),
    @(($belts -f 5,5), 'hidden'),
    @($coils, 'Copper Coil 0/20 inventory-'),
    @((MissionText Starter_MakeHousing), 'flat'),
    @((MissionText Starter_BuildMaker), 'flat'),
    @((MissionText Starter_PlaceMaker), 'hidden'))
foreach ($s in $steps) { Chain $s[0] $s[1] | Out-Null }
foreach ($s in $steps) { Chain $s[0] $s[1] | Out-Null }
Pass "quest transitions: $($steps.Count) Chapter 2 steps in order, twice, from cached entries"
Hold CopperCoil 5
Chain $coils 'materials 15 to make|machine=Coiler Plant@Coiler Plant|output=Copper Coil@Copper Coil 5/20 inventory-'
Pass 'cached chain re-evaluates the inventory target on the next tick'

# Native icons: every row of every chain maps to a native item, block or recipe-set icon.
$chainKeys = 'Starter_MakeCoils','Starter_StampTin','Chapter7_BasicFluidHandling','Chapter7_FirstClock','Chapter8_Build_Steel_Alloy_Smelter',
    'Chapter6_Enriched_Coal','Chapter7_GenerateResinPower','Chapter8_Build_Advanced_Machine_Block_Assembler','Chapter7_Fuel_Turbine'
$icons = 0
foreach ($key in $chainKeys) {
    foreach ($row in $test.Icons((MissionText $key))) { if ($row -like '*@<missing>') { throw "${key}: no native icon for $row" }; $icons++ }
}
foreach ($row in $test.Icons(($belts -f 1,5))) { if ($row -like '*@<missing>') { throw "belts: no native icon for $row" }; $icons++ }
Pass "native icons: $icons chain rows resolved$(if ($AtlasKeys) { ' and present in the extracted ResearchIconAtlas' } else { ' (atlas list not given: keys only)' })"
# Recipe-set machines whose block has no icon of its own fall back to RecipeSet.Icon (as HandbookManager does).
foreach ($set in [CraftData]::mRecipeSets) {
    if (!$AtlasKeys -or $set.Id -eq 'Manufacturer') { continue }
    if (![Native]::Atlas.Contains($set.Icon)) { throw "recipe set $($set.Id): icon $($set.Icon) not in atlas" }
}
Pass 'every recipe-set machine has a native fallback icon (RecipeSet.Icon)'

# Full language file: exactly these missions become production chains; with -Baseline, every other one
# produces the same rows and quantities as v0.1.3.
$expected = @($chainKeys) + 'Starter_MakeBelts' | Sort-Object
$found = @(); $same = 0; $differ = @()
$old = if ($Baseline) { [BaselineFixture]::new() }
foreach ($n in $lang.SelectNodes("//string[starts-with(@name,'MISSION_')]")) {
    $t = $n.InnerText.Trim()
    try { $t = $t -f 1, 5, 9, 13 } catch {}
    $c = $test.Chain($t)
    if ($c -notin 'flat', 'hidden') { $found += $n.name.Substring(8); continue }
    if ($old) { if ($old.Read($t) -eq $test.Read($t)) { $same++ } else { $differ += $n.name } }
}
if ((Compare-Object $expected ($found | Sort-Object))) { throw "chain missions differ: $($found -join ', ')" }
Pass "language scan: $($found.Count) production-chain missions, as expected"
if ($old) {
    if ($differ) { throw "non-chain missions changed vs v0.1.3: $($differ -join ', ')" }
    Pass "baseline: all $same other mission texts identical to v0.1.3"
}

# Performance: a text is resolved once; ticks reuse the entry and the same Recipe object.
$test.Reset()
$before = $test.Resolutions
$unsupported = MissionText Starter_ExtrudeCopper
$sw = [Diagnostics.Stopwatch]::StartNew()
foreach ($i in 1..5000) { $null = $test.Read($unsupported); $null = $test.Read($coils) }
$sw.Stop()
$resolved = $test.Resolutions - $before
if ($resolved -ne 2) { throw "expected 2 resolutions for 10000 ticks, got $resolved" }
$null = $test.Same($coils)
if (!$test.Same($coils)) { throw 'unchanged tick rebuilt the Recipe' }
Hold CopperCoil 6
if ($test.Same($coils)) { throw 'changed inventory reused a stale Recipe' }
$test.Reset()
$sw2 = [Diagnostics.Stopwatch]::StartNew(); $null = $test.Read($coils); $sw2.Stop()
Pass ("performance: 10000 ticks -> $resolved resolutions in {0:N0} ms (v0.1.3 re-resolved unsupported rows each tick); one cold resolve {1:N1} ms; Recipe reused until counts change" -f $sw.ElapsedMilliseconds, $sw2.Elapsed.TotalMilliseconds)

"$script:count quest checks passed ($legacy v0.1.3 + $($script:count - $legacy) v0.1.4)"
