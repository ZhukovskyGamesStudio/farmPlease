#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE
using System.Collections.Generic;
using System.Reflection;
using Dialogs;
using Managers;
using UnityEngine;
using UnityEngine.SceneManagement;
using ZhukovskyGames.DebugBridge;
using ZhukovskyGamesPlugin;

/// <summary>
/// FarmPlease commands for the debug bridge: game state, field tiles with screen points, raw save.
/// Compiled only into the editor, development builds and bridge builds.
/// </summary>
public static class FarmPleaseBridgeCommands {
    private static readonly FieldInfo TilesField = typeof(SmartTilemap).GetField("_tiles", BindingFlags.Instance | BindingFlags.NonPublic);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register() {
        DebugBridge.RegisterCommand("state", State, "FarmPlease: coins, energy, day, tool, seeds, open dialog");
        DebugBridge.RegisterCommand("tiles", Tiles, "FarmPlease: field cells with type and screen point to click. type= to filter");
        DebugBridge.RegisterCommand("save", _ => SaveLoadManager.CurrentSave != null ? JsonUtility.ToJson(SaveLoadManager.CurrentSave) : "{}",
            "FarmPlease: the whole save as JSON");
    }

    private static string State(BridgeArgs args) {
        GameSaveProfile save = SaveLoadManager.CurrentSave;
        var w = new JsonWriter().BeginObject().Prop("scene", SceneManager.GetActiveScene().name);
        if (save == null) {
            return w.Prop("save", "not loaded").EndObject().ToString();
        }

        w.Prop("level", save.CurrentLevel)
            .Prop("xp", save.Xp)
            .Prop("coins", save.Coins)
            .Prop("energy", save.Energy)
            .Prop("clockEnergy", save.ClockEnergy)
            .Prop("date", save.Date)
            .Prop("dayInMonth", save.CurrentDayInMonth)
            .Prop("totalDays", save.TotalDays)
            .Prop("trainingDone", KnowledgeUtils.HasKnowledge(Knowledge.Training))
            .Prop("canInteract", PlayerController.CanInteract);

        if (save.Days != null && save.CurrentDayInMonth >= 0 && save.CurrentDayInMonth < save.Days.Count) {
            w.Prop("today", save.Days[save.CurrentDayInMonth].ToString());
        }

        if (PlayerController.Instance != null) {
            w.Prop("tool", PlayerController.Instance.CurTool.ToString())
                .Prop("seedBag", PlayerController.Instance.seedBagCrop.ToString());
        }

        if (DialogsManager.Instance != null) {
            w.Prop("dialogShown", DialogsManager.Instance.IsDialogShown);
        }

        WriteDictionary(w, "seeds", save.Seeds);
        WriteDictionary(w, "toolsStored", save.ToolBuffsStored);
        WriteDictionary(w, "toolsActive", save.ToolBuffs);

        w.Key("collectedCrops").Value(save.CropsCollected?.Count ?? 0);
        w.Key("unlocked").BeginArray();
        foreach (string u in save.Unlocked) {
            w.Value(u);
        }

        w.EndArray();
        return w.EndObject().ToString();
    }

    private static void WriteDictionary<TKey>(JsonWriter w, string name, SerializableDictionary<TKey, int> dict) {
        w.Key(name).BeginObject();
        if (dict != null) {
            for (int i = 0; i < dict.Keys.Count && i < dict.Values.Count; i++) {
                if (dict.Values[i] != 0) {
                    w.Prop(dict.Keys[i].ToString(), dict.Values[i]);
                }
            }
        }

        w.EndObject();
    }

    private static string Tiles(BridgeArgs args) {
        SmartTilemap tilemap = SmartTilemap.Instance;
        if (tilemap == null || !tilemap.IsTilesInited || TilesField == null) {
            throw new BridgeArgException("the field is not loaded");
        }

        string filter = args.Get("type");
        var tiles = (Dictionary<Vector2Int, SmartTile>)TilesField.GetValue(tilemap);
        var w = new JsonWriter().BeginArray();
        foreach (KeyValuePair<Vector2Int, SmartTile> pair in tiles) {
            string type = pair.Value.type.ToString();
            if (type == "Rocks" && filter == null) {
                continue;
            }

            if (filter != null && !type.Equals(filter, System.StringComparison.OrdinalIgnoreCase)) {
                continue;
            }

            Vector3 world = tilemap.MainTilemap.GetCellCenterWorld((Vector3Int)pair.Key);
            Vector2 screen = BridgeUi.WorldToScreenTopLeft(world);
            w.BeginObject()
                .Prop("x", pair.Key.x)
                .Prop("y", pair.Key.y)
                .Prop("type", type)
                .Key("point").BeginArray().Value(Mathf.Round(screen.x)).Value(Mathf.Round(screen.y)).EndArray()
                .EndObject();
        }

        return w.EndArray().ToString();
    }
}
#endif
