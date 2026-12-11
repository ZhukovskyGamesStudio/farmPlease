using TMPro;
using UnityEngine;

namespace Expeditions {
    /// <summary>
    /// Sprites and fonts for the code-built expedition screens. Filled by Tools/Expeditions/Setup.
    /// </summary>
    public class ExpeditionsArt : ScriptableObject {
        public TMP_FontAsset Font;
        public TMP_FontAsset FontBig;
        public Sprite Planet;
        public Sprite BiomeRocks, BiomeForest, BiomeOcean;
        public Sprite Panel;
        public Sprite Cell;
        public Sprite Backpack;
        public Sprite Rocket;
        public Sprite Coin;
        public Sprite Close;
        public Sprite Button;
        public Sprite StarsBg;
        public Sprite Gift;

        private static ExpeditionsArt _instance;
        public static ExpeditionsArt Instance => _instance ??= Resources.Load<ExpeditionsArt>("Configs/ExpeditionsArt");

        public Sprite Biome(string biome) =>
            biome switch {
                "Rocks" => BiomeRocks,
                "Forest" => BiomeForest,
                "Ocean" => BiomeOcean,
                "Space" => Gen.Sprite("biome_space"),
                _ => BiomeRocks
            };
    }
}
