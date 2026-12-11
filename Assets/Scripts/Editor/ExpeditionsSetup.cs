using System.Linq;
using Expeditions;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Creates the expedition art config and the dialog prefabs (root objects only, the UI is built from code).
/// Run from the menu or in batch mode: -executeMethod ExpeditionsSetup.Run
/// </summary>
public static class ExpeditionsSetup {
    private const string ART_PATH = "Assets/Resources/Configs/ExpeditionsArt.asset";

    [MenuItem("Tools/Expeditions/Setup")]
    public static void Run() {
        CreateArt();
        CreateDialog<ExpeditionDialog>("Assets/Resources/Dialogs/ExpeditionDialog.prefab");
        CreateDialog<ExpeditionReturnDialog>("Assets/Resources/Dialogs/ExpeditionReturnDialog.prefab");
        CreateDialog<Neighbours.MessageDialog>("Assets/Resources/Dialogs/MessageDialog.prefab");
        CreateDialog<Neighbours.FlowerShopDialog>("Assets/Resources/Dialogs/FlowerShopDialog.prefab");
        CreateDialog<Story.StoryDialog>("Assets/Resources/Dialogs/StoryDialog.prefab");
        CreateDialog<Story.StoryJournalDialog>("Assets/Resources/Dialogs/StoryJournalDialog.prefab");
        CreateDialog<Story.WelcomeBackDialog>("Assets/Resources/Dialogs/WelcomeBackDialog.prefab");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("ExpeditionsSetup: done");
    }

    private static void CreateArt() {
        var art = AssetDatabase.LoadAssetAtPath<ExpeditionsArt>(ART_PATH);
        if (art == null) {
            art = ScriptableObject.CreateInstance<ExpeditionsArt>();
            AssetDatabase.CreateAsset(art, ART_PATH);
        }

        art.Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Graphics/Fonts/NewFinalIHopeFonts/ZhukovskyPixelFont_5x3.asset");
        art.FontBig = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Graphics/Fonts/NewFinalIHopeFonts/ZhukovskyPixelFont_7x4.asset");
        art.BiomeRocks = Sprite("Assets/Graphics/Sprites/PlanetDialog/new/Biom_4.1.png");
        art.BiomeForest = Sprite("Assets/Graphics/Sprites/PlanetDialog/new/Biom_2.1.png");
        art.BiomeOcean = Sprite("Assets/Graphics/Sprites/PlanetDialog/new/Biom_3.1.png");
        const string planet = "Assets/Graphics/Sprites/PlanetDialog/new/Biom_";
        art.Dunes1 = Sprite(planet + "1.1.png");
        art.Dunes2 = Sprite(planet + "1.2.png");
        art.Swamps1 = Sprite(planet + "2.1.png");
        art.Swamps2 = Sprite(planet + "2.2.png");
        art.Oceans1 = Sprite(planet + "3.1.png");
        art.Oceans2 = Sprite(planet + "3.2.png");
        art.Rocks1 = Sprite(planet + "4.1.png");
        art.Rocks2 = Sprite(planet + "4.2.png");
        art.Panel = Sprite("Assets/Graphics/Sprites/UI/back_2_grayscale.png");
        art.Cell = Sprite("Assets/Graphics/Sprites/UI/back_2_grayscale.png");
        art.Backpack = Sprite("Assets/Graphics/Sprites/UI/Backpack/Icon_Backpack.png");
        art.Rocket = Sprite("Assets/Graphics/Sprites/PlanetDialog/new/planet_rocket 1.png");
        art.Coin = Sprite("Assets/Graphics/Sprites/UI/ProfileView/coin_5 1.png");
        art.Close = Sprite("Assets/Graphics/Sprites/SeedsShop/close_button.png");
        art.Button = Sprite("Assets/Graphics/Sprites/UI/ScalesDialog/new2/butt_all.png");
        art.StarsBg = Sprite("Assets/Graphics/Sprites/SeedsShop/StarsBg.png");
        art.Gift = Sprite("Assets/Graphics/Sprites/RewardDialog/gift_box.png");
        EditorUtility.SetDirty(art);
    }

    private static Sprite Sprite(string path) {
        Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        if (sprite == null) {
            Debug.LogError("ExpeditionsSetup: no sprite at " + path);
        }

        return sprite;
    }

    private static void CreateDialog<T>(string path) where T : Component {
        var go = new GameObject(typeof(T).Name, typeof(RectTransform));
        go.layer = 5;
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        go.AddComponent<T>();
        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
    }
}
