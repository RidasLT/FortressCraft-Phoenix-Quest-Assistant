param([Parameter(Mandatory)][string]$GamePath)
# Run in a fresh PowerShell 7 process. Read installed XML, not Unity or player data.
$ErrorActionPreference = 'Stop'
$engine = Get-Content "$PSScriptRoot/../QuestAssistant/src/QuestEngine.cs" -Raw
Add-Type ($engine + @"
public class CraftCost {
    public string Name, Key;
    public int ItemType = -1;
    public ushort CubeType, CubeValue;
    public uint Amount;
}
public class CraftData {
    public static Dictionary<string,List<CraftData>> mRecipesForSet = new();
    public string Key,CraftedKey,CraftedName;
    public List<CraftCost> Costs = new();
    public int CraftedAmount, CraftableItemType = -1;
    public ushort CraftableCubeType, CraftableCubeValue;
}
public class GenericAutoCrafterNew {
    public static Dictionary<string,GenericAutoCrafterNew> mMachinesByKey = new();
    public CraftData Recipe;
    public bool OptionalIngredients;
}
public class WorldScript {
    public static WorldScript mLocalPlayer = new();
    public WorldScript mInventory => this;
    public int[] bag = new int[100];
    public int GetItemCount(int id, bool reverse, bool one) => bag[id];
    public int GetCubeTypeCountValue(ushort cube, ushort value) => bag[cube];
}
public class Fixture {
    readonly InferSSD.QuestEngine engine = new();
    public void Reset() => engine.Clear();
    public string Read(string text) {
        var result = engine.Describe(text);
        if(result == null) return "hidden";
        string view = result.Title;
        foreach(var r in result.Rows)
            view += "|" + r.Cost.Key + "=" + r.Count + "/" + r.Required + (r.Enough(r.Count)?"+":"-");
        return view;
    }
}
"@)
$data = Join-Path $GamePath 'Default/Data'
$lang = [xml](Get-Content "$GamePath/Default/Lang/master_language_data.xml" -Raw)
function MissionText([string]$key) {
    $lang.SelectSingleNode("//string[@name='MISSION_$key']").InnerText
}
function RecipeData($node, [int]$outputId) {
    $recipe = [CraftData]::new()
    $recipe.Key = $node.Key
    $recipe.CraftedKey = $node.CraftedKey
    $recipe.CraftedName = $node.CraftedKey
    $recipe.CraftedAmount = $node.CraftedAmount
    $recipe.CraftableCubeType = $outputId
    foreach ($entry in $node.Costs.CraftCost) {
        $cost = [CraftCost]::new()
        $cost.Key = $entry.Key
        $cost.Amount = $entry.Amount
        if ($entry.Key -eq 'BasicConveyorBelt') { $cost.CubeType = 1 }
        elseif ($entry.Key -eq 'TinPlate') { $cost.ItemType = 2 }
        elseif ($entry.Key -eq 'CopperWire') { $cost.ItemType = 3 }
        else { $cost.ItemType = 4 }
        $recipe.Costs.Add($cost)
    }
    $recipe
}
$machine = [GenericAutoCrafterNew]::new()
$machine.Recipe = RecipeData ([xml](Get-Content "$data/GenericAutoCrafter/ConveyorCrafter.xml" -Raw)).GenericAutoCrafterDataEntry.Recipe 5
[GenericAutoCrafterNew]::mMachinesByKey['ConveyorCrafter'] = $machine
$recipes = [xml](Get-Content "$data/ManufacturerRecipes.xml" -Raw)
$id = 10
[CraftData]::mRecipesForSet['Manufacturer'] = [Collections.Generic.List[CraftData]]::new()
foreach ($key in 'VeinAnalyser','BasicExtractorMotor_Recipe','CargoLiftControllerPlacement','Orbital Strike Controller','Orbital Energy Transmitter Component','ConveyorCrafter_CD') {
    $r = RecipeData $recipes.SelectSingleNode("//CraftData[Key='$key']") $id
    if ($key -eq 'ConveyorCrafter_CD') { $r.CraftedName = 'Conveyor Crafter' }
    [CraftData]::mRecipesForSet['Manufacturer'].Add($r)
    $id++
}
$coil = RecipeData ([xml](Get-Content "$data/CoilerRecipes.xml" -Raw)).SelectSingleNode("//CraftData[Key='copper coil']") 0
$coil.CraftableItemType = 6
[CraftData]::mRecipesForSet['Coiler'] = [Collections.Generic.List[CraftData]]::new()
[CraftData]::mRecipesForSet['Coiler'].Add($coil)
$bag = [WorldScript]::mLocalPlayer.bag
$bag[1]=9; $bag[2]=2; $bag[3]=1; $bag[5]=40
$test = [Fixture]::new()
function Check([string]$text,[string]$expected) {
    $actual = $test.Read($text)
    if (!$actual.Contains($expected)) { throw "Expected $expected in $actual for $text" }
    "PASS $actual"
}
$belts = 'Chapter 2: ' + (MissionText Starter_MakeBelts)
Check ($belts -f 0,5) 'BasicConveyorBelt=9/5+|TinPlate=2/5-|CopperWire=1/5-'
Check ($belts -f 2,5) 'TinPlate=2/3-'
Check ($belts -f 3,5) 'TinPlate=2/2+|CopperWire=1/2-'
$bag[3]=2
Check ($belts -f 3,5) 'CopperWire=2/2+'
Check ($belts -f 5,5) 'hidden'
Check ($belts -f 6,5) '(per craft)'
Check ($belts -f 0,0) '(per craft)'
Check ($belts -f '?',5) '(per craft)'
Check ($belts -f 1,8) 'TinPlate=2/7-'
Check 'Chapter 2: Place a Conveyor Crafter.' '(per craft):|BasicConveyorCrafter=0/1-'
Check 'Supply wire to an unknown machine. 1/5' 'hidden'
$bag[6]=12
Check (MissionText Starter_MakeCoils) 'CopperWire=2/8-'
$bag[6]=19
Check (MissionText Starter_MakeCoils) 'CopperWire=2/1+'
$bag[6]=20
Check (MissionText Starter_MakeCoils) 'hidden'
$bag[6]=14
Check (MissionText Starter_MakeCoils) 'CopperWire=2/6-'
Check ((MissionText Vein_Analysers_Progress) -f 1) 'CopperWire=2/8-'
$bag[10]=1
Check ((MissionText Vein_Analysers_Progress) -f 1) 'CopperWire=2/4-'
Check ((MissionText Phoenix_Extractors_Progress) -f 1) 'IronGearBox=0/6-'
Check (MissionText Chapter6_CraftLift) 'IronGearBox=0/3-'
$bag[14]=10
Check ((MissionText Chapter9_ControllerComponents) -f 128) 'UltimateExperimentalPod=0/118-'
$machine.Recipe.CraftedAmount=2
$test.Reset()
Check ($belts -f 0,5) 'BasicConveyorBelt=9/3+'
$machine.Recipe.CraftedAmount=0
$test.Reset()
Check ($belts -f 0,5) '(per craft)'
