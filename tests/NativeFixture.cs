// Test-only stand-ins for the game types QuestEngine.cs and ProductionChain.cs use, loaded from the
// installed Default/Data XML the way the game links them (CraftData.LinkEntries, MaterialData,
// GenericAutoCrafterNew.LoadEntries). No Unity, no game process, no save data.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

public class CraftCost {
    public string Name, Key;
    public int ItemType = -1;
    public ushort CubeType, CubeValue;
    public uint Amount;
}
public class RecipeSet { public string Id, Name, FileName, Icon, MachineKey; }
public class CraftData {
    public static Dictionary<string, List<CraftData>> mRecipesForSet = new(StringComparer.InvariantCultureIgnoreCase);
    public static List<RecipeSet> mRecipeSets = new();
    public string Key, CraftedKey, CraftedName, RecipeSet;
    public List<CraftCost> Costs = new();
    public int CraftedAmount = 1, CraftableItemType = -1;
    public ushort CraftableCubeType, CraftableCubeValue;
}
public class GenericAutoCrafterDataEntry {
    public string FriendlyName, Value;
    public ushort CubeValue;
    public CraftData Recipe;
    public bool OptionalIngredients;
}
public class GenericAutoCrafterNew {
    public static Dictionary<string, GenericAutoCrafterDataEntry> mMachinesByKey = new();
}
public class TerrainDataEntry {
    public ushort CubeType, DefaultValue;
    public string Key, Name, IconName;
    public List<TerrainDataValueEntry> Values;
}
public class TerrainDataValueEntry {
    public ushort Value;
    public string Key, Name, IconName;
    public TerrainDataEntry Parent;
}
public static class TerrainData {
    public static Dictionary<string, TerrainDataEntry> mEntriesByKey = new(StringComparer.InvariantCultureIgnoreCase);
    public static Dictionary<string, TerrainDataValueEntry> mEntryValuesByKey = new(StringComparer.InvariantCultureIgnoreCase);
    public static Dictionary<ushort, TerrainDataEntry> mEntries = new();
    public static void GetCubeByKey(string key, out TerrainDataEntry entry, out TerrainDataValueEntry valueEntry) {
        valueEntry = null;
        if (key != null && mEntriesByKey.TryGetValue(key, out entry)) return;
        if (key != null && mEntryValuesByKey.TryGetValue(key, out valueEntry)) { entry = valueEntry.Parent; return; }
        entry = null;
    }
    // Same order as TerrainData.GetIconNameForValue (stages are not used by any chain entity here).
    public static string GetIconNameForValue(ushort type, ushort value) {
        if (!mEntries.TryGetValue(type, out var e)) return "unknown";
        if (e.Values != null) foreach (var v in e.Values) if (v.Value == value) return v.IconName;
        return e.IconName;
    }
}
public class ItemEntry {
    public static Dictionary<string, ItemEntry> mEntriesByKey = new(StringComparer.InvariantCultureIgnoreCase);
    public static Dictionary<int, ItemEntry> mEntriesById = new();
    public int ItemID;
    public string Key, Name, Sprite;
}
public class WorldScript {
    public static WorldScript mLocalPlayer = new();
    public WorldScript mInventory => this;
    public Dictionary<int, int> items = new();
    public Dictionary<(ushort, ushort), int> cubes = new();
    public int GetItemCount(int id, bool reverse, bool one) => items.TryGetValue(id, out int n) ? n : 0;
    public int GetCubeTypeCountValue(ushort cube, ushort value) => cubes.TryGetValue((cube, value), out int n) ? n : 0;
}

public static class Native {
    static string V(XElement e, string name) => e.Element(name)?.Value?.Trim();
    static ushort U(XElement e, string name) => ushort.TryParse(V(e, name), out var v) ? v : (ushort)0;

    public static void Load(string data) {
        foreach (var e in XDocument.Load(Path.Combine(data, "Items.xml")).Root.Elements("ItemEntry")) {
            var item = new ItemEntry { ItemID = int.Parse(V(e, "ItemID")), Key = V(e, "Key"), Name = V(e, "Name"), Sprite = V(e, "Sprite") };
            ItemEntry.mEntriesByKey[item.Key] = item;
            ItemEntry.mEntriesById[item.ItemID] = item;
        }
        foreach (var e in XDocument.Load(Path.Combine(data, "TerrainData.xml")).Root.Elements("TerrainDataEntry")) {
            var entry = new TerrainDataEntry { CubeType = U(e, "CubeType"), DefaultValue = U(e, "DefaultValue"),
                Key = V(e, "Key"), Name = V(e, "Name"), IconName = V(e, "IconName") };
            // TerrainData load: an empty IconName defaults to the Name (entries and values).
            if (string.IsNullOrEmpty(entry.IconName)) entry.IconName = entry.Name;
            TerrainData.mEntriesByKey[entry.Key] = entry;
            TerrainData.mEntries[entry.CubeType] = entry;
            var values = e.Element("Values");
            if (values == null) continue;
            entry.Values = new();
            foreach (var v in values.Elements("ValueEntry")) {
                var value = new TerrainDataValueEntry { Value = U(v, "Value"), Key = V(v, "Key"), Name = V(v, "Name"), IconName = V(v, "IconName"), Parent = entry };
                if (string.IsNullOrEmpty(value.IconName)) value.IconName = value.Name;
                entry.Values.Add(value);
                if (value.Key != null) TerrainData.mEntryValuesByKey[value.Key] = value;
            }
        }
        foreach (var s in XDocument.Load(Path.Combine(data, "RecipeSets.xml")).Root.Elements("RecipeSet")) {
            var set = new RecipeSet { Id = V(s, "Id"), Name = V(s, "Name"), FileName = V(s, "FileName"), Icon = V(s, "Icon"), MachineKey = V(s, "MachineKey") };
            CraftData.mRecipeSets.Add(set);
            var path = Path.Combine(data, set.FileName);
            if (!File.Exists(path)) continue;
            CraftData.mRecipesForSet[set.Id] = XDocument.Load(path).Root.Elements("CraftData").Select(r => Recipe(r, set.Id)).ToList();
        }
        foreach (var path in Directory.GetFiles(Path.Combine(data, "GenericAutoCrafter"), "*.xml")) {
            var root = XDocument.Load(path).Root;
            if (V(root, "Retired") == "true") continue;
            var machine = new GenericAutoCrafterDataEntry { FriendlyName = V(root, "FriendlyName"), Value = V(root, "Value"),
                OptionalIngredients = V(root, "OptionalIngredients") == "true",
                Recipe = root.Element("Recipe") == null ? null : Recipe(root.Element("Recipe"), "GenericAutoCrafter") };
            if (TerrainData.mEntryValuesByKey.TryGetValue(machine.Value ?? "", out var tv)) machine.CubeValue = tv.Value;
            GenericAutoCrafterNew.mMachinesByKey[Path.GetFileNameWithoutExtension(path)] = machine;
        }
    }

    static CraftData Recipe(XElement r, string set) {
        var recipe = new CraftData { Key = V(r, "Key"), CraftedKey = V(r, "CraftedKey"), RecipeSet = set };
        if (int.TryParse(V(r, "CraftedAmount"), out int amount)) recipe.CraftedAmount = amount;
        recipe.CraftedName = NameOf(recipe.CraftedKey);
        Ids(recipe.CraftedKey, out recipe.CraftableItemType, out recipe.CraftableCubeType, out recipe.CraftableCubeValue);
        foreach (var c in r.Element("Costs")?.Elements("CraftCost") ?? Enumerable.Empty<XElement>()) {
            var cost = new CraftCost { Key = V(c, "Key"), Amount = uint.Parse(V(c, "Amount")) };
            cost.Name = NameOf(cost.Key);
            Ids(cost.Key, out cost.ItemType, out cost.CubeType, out cost.CubeValue);
            recipe.Costs.Add(cost);
        }
        return recipe;
    }

    // MaterialData.GetNameByKey / GetItemIdOrCubeValues.
    public static string NameOf(string key) {
        if (key == null) return null;
        if (ItemEntry.mEntriesByKey.TryGetValue(key, out var item)) return item.Name;
        TerrainData.GetCubeByKey(key, out var entry, out var value);
        return value?.Name ?? entry?.Name ?? "Unrecognised material";
    }
    public static bool Ids(string key, out int item, out ushort cube, out ushort value) {
        item = -1; cube = value = 0;
        if (key == null) return false;
        if (ItemEntry.mEntriesByKey.TryGetValue(key, out var i)) { item = i.ItemID; return true; }
        TerrainData.GetCubeByKey(key, out var entry, out var v);
        if (entry == null) return false;
        cube = entry.CubeType;
        value = v?.Value ?? entry.DefaultValue;
        return true;
    }

    public static void Set(string key, int count) {
        if (!Ids(key, out int item, out ushort cube, out ushort value)) throw new ArgumentException("unknown key " + key);
        if (item >= 0) WorldScript.mLocalPlayer.items[item] = count; else WorldScript.mLocalPlayer.cubes[(cube, value)] = count;
    }

    // HudView.IconKeys: the item sprite or block icon, then the explicit native key.
    internal static IEnumerable<string> IconKeys(InferSSD.IconRef icon) {
        if (icon.ItemType >= 0) { if (ItemEntry.mEntriesById.TryGetValue(icon.ItemType, out var e)) yield return e.Sprite; }
        else if (icon.CubeType != 0) yield return TerrainData.GetIconNameForValue(icon.CubeType, icon.CubeValue);
        if (!string.IsNullOrWhiteSpace(icon.Key)) yield return icon.Key;
    }
    public static HashSet<string> Atlas;
    // First candidate present in the extracted ResearchIconAtlas key list, as HudView picks it.
    internal static string Icon(InferSSD.IconRef icon) {
        foreach (var key in IconKeys(icon))
            if (!string.IsNullOrWhiteSpace(key) && (Atlas == null || Atlas.Contains(key))) return key;
        return null;
    }
}

public class Fixture {
    readonly InferSSD.QuestEngine engine = new();
    public void Reset() => engine.Clear();
    public int Resolutions => engine.Resolutions;
    // Same Recipe object as the previous call: what HudView compares to skip rebinding rows.
    InferSSD.QuestEngine.Recipe last;
    public bool Same(string text) { var r = engine.Describe(text); bool same = r != null && r == last; last = r; return same; }
    public string Read(string text) {
        var result = engine.Describe(text);
        if (result == null) return "hidden";
        string view = result.Title;
        foreach (var r in result.Rows)
            view += "|" + r.Cost.Key + "=" + r.Count + "/" + r.Required + (r.Enough(r.Count) ? "+" : "-");
        return view;
    }
    // machine=<name>@<icon>|output=<name>@<icon> <count>/<target> <source>|dest=<name>@<icon>
    public string Chain(string text) {
        var result = engine.Describe(text);
        if (result == null) return "hidden";
        if (result.Machine == null) return "flat";
        var o = result.Output;
        string view = "materials " + result.Scope + "|machine=" + result.Machine.Name + "@" + Native.Icon(result.Machine.Icon) +
            "|output=" + o.Name + "@" + Native.Icon(o.Icon) +
            (o.Target < 0 ? " no-target" : " " + o.Count + "/" + o.Target + (o.FromCounter ? " counter" : " inventory") + (o.Enough(o.Count) ? "+" : "-"));
        if (result.Destination != null) view += "|dest=" + result.Destination.Name + "@" + Native.Icon(result.Destination.Icon);
        return view;
    }
    // Every row's resolved native icon key, "<missing>" where HudView would keep an empty slot.
    public string[] Icons(string text) {
        var result = engine.Describe(text);
        var keys = new List<string>();
        if (result == null) return keys.ToArray();
        void Add(string name, InferSSD.IconRef icon) => keys.Add(name + "@" + (Native.Icon(icon) ?? "<missing>"));
        foreach (var r in result.Rows) Add(r.Name, r.Icon);
        if (result.Machine != null) {
            Add(result.Machine.Name, result.Machine.Icon);
            Add(result.Output.Name, result.Output.Icon);
            if (result.Destination != null) Add(result.Destination.Name, result.Destination.Icon);
        }
        return keys.ToArray();
    }
}
