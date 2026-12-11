using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using Lofelt.NiceVibrations;
using Managers;
using Tables;
using UnityEngine;
using UnityEngine.Tilemaps;
using TileData = Tables.TileData;
using ZhukovskyGames.DebugBridge;

public class SmartTilemap : MonoBehaviour {
    [Resettable]
    public static SmartTilemap Instance;

    public Tilemap MainTilemap;
    public Tilemap BuildingTilemap;
    public ToolsAnimTilemap toolsAnimTilemap;
    public ToolsAnimTilemap scytheAnimTilemap;
    public BrobotAnimTilemap BrobotAnimTilemap;

    public TilesTable tilesTablePrefab;
    public Transform TilesHolder;
    public Vector2Int Playercoord;

    public ParticleSystem HoeFx, WaterFx, ScytheFx;

    public float animtime = 0.5f;
    private const int TILES_RADIUS = 11;
    public const int STARTING_CIRCLE_RADIUS = 3;
    private Vector2Int _fieldSizeI = new(-11, 9);
    private Vector2Int _fieldSizeJ = new(-13, 13);
    private Vector2Int AlwaysEmptyTile = new(-1, 5);
    private Dictionary<Vector2Int, SmartTile> _tiles  = new Dictionary<Vector2Int, SmartTile>();
    public bool IsTilesInited => _tiles != null;
    private Camera _mainCamera;

    public void Awake() {
        if (Instance == null) {
            Instance = this;
            _mainCamera = Camera.main;
        } else if (Instance != this)
            Destroy(gameObject);
    }

    public void Update() {
        Vector3 mousePos = BridgeInput.mousePosition;
        if (mousePos.x > 1000000) {
            //wraps unimportant editor bug Screen position out of view frustum (screen pos inf, -inf, 0.000000) 
            mousePos = Vector3.zero;
        }

        if (_mainCamera == null) {
            _mainCamera = Camera.main;
        }

        Playercoord = (Vector2Int)MainTilemap.WorldToCell(_mainCamera.ScreenToWorldPoint(mousePos));
        // UnityEngine.Debug.Log("Playercoord: " + Playercoord);
    }

    public static TilesData GenerateFtueTiles() {
        var tilesData = GenerateCircleTiles(TILES_RADIUS, TileType.Rocks);
        List<Vector2Int> ftueTiles = new() {
            new Vector2Int(-2, 0),
            new Vector2Int(-1, 0),
            new Vector2Int(0, 0),
            new Vector2Int(1, 0),
            new Vector2Int(2, 0),
            new Vector2Int(-2, -1),
            new Vector2Int(-1, -1),
            new Vector2Int(0, -1),
            new Vector2Int(1, -1),
            new Vector2Int(-2, 1),
            new Vector2Int(-1, 1),
            new Vector2Int(0, 1),
            new Vector2Int(1, 1)
        };
        foreach (var VARIABLE in ftueTiles) {
            tilesData.Tiles[VARIABLE] = TileType.Sand;
            // tilesData.Tiles.Add(VARIABLE, TileType.Sand);
        }

        return tilesData;
    }

    public static List<Vector2Int> GenerateInitialCircleTiles() {
        return TileUtils.GenerateCircleTiles(STARTING_CIRCLE_RADIUS);
    }

    public static TilesData GenerateCircleTiles(int radius, TileType type) {
        var tilesData = new TilesData();

        int circle = 0;
        int step = 0;
        int i = 0;
        Vector2Int curCoord = new(0, 0);

        while (circle < radius) {
            // TileType type = circle < STARTING_CIRCLE_RADIUS ? TileType.Sand : TileType.Rocks;
            tilesData.Tiles.Add(curCoord, type);

            curCoord = TilemapTools.Next(curCoord, circle, step);

            step++;
            if (step == circle * 6 || circle == 0) {
                circle++;
                step = 0;
            }

            if (i > 10000) {
                UnityEngine.Debug.LogError("spent too much in while. Instant Break");
                break;
            }
        }

        return tilesData;
    }

    public void GenerateTilesWithData(TilesData data) {
        MainTilemap.ClearAllTiles();
      
        foreach (var pos in data.Tiles.Keys) {
            TileType tile = data.Tiles[pos];

            Vector2Int position = new(pos.x, pos.y);
            if (!_tiles.ContainsKey(position)) {
                SmartTile smartTile = new SmartTile();
                smartTile.Init(this, tile, position);
                _tiles.Add(position, smartTile);
            } else {
                _tiles[position].SwitchType(tile);
            }

            //MainTilemap.SetTile((Vector3Int)position, TilesTable.TileByType(tile).TileBase);
        }
    }

    public async UniTask NewDay(HappeningType type) {
        SetHappeningType(type);
        string sequenceId = SaveLoadManager.Instance.StartSequence();
        Dictionary<Vector2Int, SmartTile> tempTiles = new(_tiles);
        List<SmartTile> toNewDay = new();

        foreach (KeyValuePair<Vector2Int, SmartTile> smartTile in tempTiles)
            if (smartTile.Value.CanbeNewDayed())
                toNewDay.Add(smartTile.Value);
        for (int i = 0; i < toNewDay.Count; i++) {
            await toNewDay[i].OnNeyDayed(animtime / 5);
        }

        await HappeningSequence();
        SaveLoadManager.Instance.EndSequence(sequenceId);
    }

    private HappeningType _happeningType;

    public void SetHappeningType(HappeningType happeningType) {
        _happeningType = happeningType;
    }

    public async UniTask HappeningSequence() {
        string sequenceId = SaveLoadManager.Instance.StartSequence();
        switch (_happeningType) {
            case HappeningType.Erosion:
                await Erosion();
                break;

            case HappeningType.Rain:
                await Rain();
                break;

            case HappeningType.Wind:
                await InventoryManager.Instance.WindyDay(this);
                break;

            case HappeningType.Insects:
                await Insects();
                break;
        }

        SaveLoadManager.Instance.EndSequence(sequenceId);
    }

    public void PlaceTile(Vector2Int coord, TileType type) {
        MainTilemap.SetTile((Vector3Int)coord, TilesTable.TileByType(type).TileBase);
        AddTileToSave(coord, type);
    }

    /// <summary>
    /// True while another player's farm is shown. Its tiles must never reach the own save.
    /// </summary>
    public static bool IsShowingOtherFarm;

    public static void AddTileToSave(Vector2Int coord, TileType type) {
        if (IsShowingOtherFarm) {
            return;
        }

        var tiles = SaveLoadManager.CurrentSave.TilesData.Tiles;
        if (tiles.ContainsKey(coord)) {
            tiles[coord] = type;
        } else {
            tiles.Add(coord, type);
        }
    }

    public bool BuildingCanBePlaced(BuildingType type, Vector2Int coord) {
        _tiles.TryGetValue(coord, out SmartTile center);
        if (center == null) {
            return false;
        }

        switch (type) {
            case BuildingType.Freshener:
            case BuildingType.Biogen:
            case BuildingType.Sprinkler:
            case BuildingType.SeedDoubler:
            case BuildingType.Tractor:
                SmartTile[] neighbors = GetHexNeighbors(coord);
                List<SmartTile> needToBeSand = new List<SmartTile>() {
                    center, neighbors[5], neighbors[0], neighbors[1]
                };
                return needToBeSand.All(t => t != null) && needToBeSand.All(t => t.type == TileType.Sand);

            case BuildingType.SprinklerTarget:
                return center.type == TileType.Sand;

            default:
                UnityEngine.Debug.Log("Wrong");
                return false;
        }
    }

    public void PlaceBuilding(BuildingType type, Vector2Int coord) {
        SmartTile[] neighbors = GetHexNeighbors(coord);
        switch (type) {
            case BuildingType.Biogen:
                _tiles[coord].SwitchType(TileType.BiogenConstruction);
                neighbors[5].SwitchType(TileType.BiogenT1);
                neighbors[0].SwitchType(TileType.BiogenT2);
                neighbors[1].SwitchType(TileType.BiogenT3);
                InventoryManager.Instance.RemoveBuilding(BuildingType.Biogen);
                break;

            case BuildingType.Freshener:
                _tiles[coord].SwitchType(TileType.FreshenerConstruction);
                neighbors[5].SwitchType(TileType.FreshenerT1);
                neighbors[0].SwitchType(TileType.FreshenerT2);
                neighbors[1].SwitchType(TileType.FreshenerT3);
                InventoryManager.Instance.RemoveBuilding(BuildingType.Freshener);
                break;

            case BuildingType.Sprinkler:
                _tiles[coord].SwitchType(TileType.SprinklerConstruction);
                neighbors[5].SwitchType(TileType.SprinklerT1);
                neighbors[0].SwitchType(TileType.SprinklerT2);
                neighbors[1].SwitchType(TileType.SprinklerT3);
                InventoryManager.Instance.RemoveBuilding(BuildingType.Sprinkler);
                break;

            case BuildingType.SprinklerTarget:
                _tiles[coord].SwitchType(TileType.SprinklerTarget);
                break;

            case BuildingType.SeedDoubler:
                _tiles[coord].SwitchType(TileType.SeedDoublerConstruction);
                neighbors[5].SwitchType(TileType.SeedDoublerT1);
                neighbors[0].SwitchType(TileType.SeedDoublerT2);
                neighbors[1].SwitchType(TileType.SeedDoublerT3);
                SaveLoadManager.CurrentSave.SeedShopData.AmbarCrop = Crop.None;
                InventoryManager.Instance.RemoveBuilding(BuildingType.SeedDoubler);
                break;

            case BuildingType.Tractor:
                _tiles[coord].SwitchType(TileType.TractorConstruction);
                neighbors[5].SwitchType(TileType.TractorT1);
                neighbors[0].SwitchType(TileType.TractorT2);
                neighbors[1].SwitchType(TileType.TractorT3);
                InventoryManager.Instance.RemoveBuilding(BuildingType.Tractor);
                break;
            case BuildingType.QuestBoard:
                _tiles[coord].SwitchType(TileType.QuestBoard1_new);
                //TODO add other tiles
                break;
        }
    }

    public void DeactiveBuilding(BuildingType type, Vector2Int coord) {
        switch (type) {
            case BuildingType.Freshener:
            case BuildingType.Biogen:
            case BuildingType.Sprinkler:
            case BuildingType.SeedDoubler:
            case BuildingType.Tractor:
                _tiles[coord].BecomeInactive();
                SmartTile[] neighbors = GetHexNeighbors(coord);
                neighbors[5].BecomeInactive();
                neighbors[0].BecomeInactive();
                neighbors[1].BecomeInactive();
                break;

            case BuildingType.SprinklerTarget:
                _tiles[coord].BecomeInactive();
                break;
        }
    }

    public void ActiveBuilding(BuildingType type, Vector2Int coord) {
        switch (type) {
            case BuildingType.Freshener:
            case BuildingType.Biogen:
            case BuildingType.Sprinkler:
            case BuildingType.SeedDoubler:
            case BuildingType.Tractor:
                _tiles[coord].BecomeActive();

                SmartTile[] neighbors = GetHexNeighbors(coord);
                neighbors[5].BecomeActive();
                neighbors[0].BecomeActive();
                neighbors[1].BecomeActive();
                break;

            case BuildingType.SprinklerTarget:
                _tiles[coord].BecomeActive();
                break;
        }
    }

    public void RemoveBuilding(BuildingType type, Vector2Int coord) {
        switch (type) {
            case BuildingType.Freshener:
            case BuildingType.Biogen:
            case BuildingType.Sprinkler:
            case BuildingType.SeedDoubler:
            case BuildingType.Tractor:
                _tiles[coord].SwitchType(TileType.Sand);
                SmartTile[] neighbors = GetHexNeighbors(coord);
                neighbors[5].SwitchType(TileType.Sand);
                neighbors[0].SwitchType(TileType.Sand);
                neighbors[1].SwitchType(TileType.Sand);
                break;

            case BuildingType.SprinklerTarget:
                _tiles[coord].SwitchType(TileType.Sand);
                break;
        }
    }

    // 0 - hoe; 1 - seed; 2 - water; 3 - collect
    public bool AvailabilityCheck(string actionName) {
        if (!_tiles.ContainsKey(Playercoord)) {
            MobileDebugger.Instance.Log("No tile with this coordinates " + Playercoord);
            return false;
        }

        switch (actionName) {
            case "fertilizer":
                return _tiles[Playercoord].CanbeNewDayed();
            case "building":
                return _tiles[Playercoord].IsBuilding();

            case "click":
                return _tiles[Playercoord].CanBeClicked();

            case "hoe":
                return _tiles[Playercoord].CanBeHoed();

            case "seed":
                return _tiles[Playercoord].CanBeSeeded();

            case "water":
                return _tiles[Playercoord].CanBeWatered();

            case "collect":
                return _tiles[Playercoord].CanBeCollected();
        }

        UnityEngine.Debug.Log("Error here " + actionName);
        return false;
    }

    public async UniTask NewDayTile() {
        await _tiles[Playercoord].OnNeyDayed(animtime);
    }

    public async UniTask ClickTile() {
        await _tiles[Playercoord].OnClicked(animtime);
        await HappeningSequence();
    }

    public async UniTask SeedTile(Crop crop) {
        VibrationsUtils.Vibrate(HapticPatterns.PresetType.LightImpact);
        await _tiles[Playercoord].OnSeeded(crop, animtime);
        await HappeningSequence();
    }

    public async UniTask CollectTile() {
        VibrationsUtils.Vibrate(HapticPatterns.PresetType.LightImpact);
        bool hasGoldenScythe = RealShopUtils.IsGoldenScytheActive(SaveLoadManager.CurrentSave.RealShopData);
        await _tiles[Playercoord].OnCollected(InventoryManager.Instance.IsToolWorking(ToolBuff.Greenscythe), hasGoldenScythe, animtime / 3);
        await HappeningSequence();
    }

    public async UniTask HoeTile() {
        VibrationsUtils.Vibrate(HapticPatterns.PresetType.MediumImpact);
        await _tiles[Playercoord].OnHoed(animtime);
        await HappeningSequence();
    }

    public async UniTask WaterTile() {
        VibrationsUtils.Vibrate(HapticPatterns.PresetType.SoftImpact);
        await _tiles[Playercoord].OnWatered(animtime);
        await HappeningSequence();
    }

    public async UniTask HoeRandomNeighbor(Vector2Int center) {
        SmartTile[] neighbors = GetHexNeighbors(center);
        List<SmartTile> neighborsList = new();

        for (int i = 0; i < neighbors.Length; i++)
            if (neighbors[i].CanBeHoed())
                neighborsList.Add(neighbors[i]);

        if (neighborsList.Count > 0)
            await neighborsList[Random.Range(0, neighborsList.Count)].OnHoed(animtime);
        await HappeningSequence();
    }

    public async UniTask Erosion() {
        Dictionary<Vector2Int, SmartTile> tempTiles = new(_tiles);
        List<SmartTile> toErosion = new();
        foreach (KeyValuePair<Vector2Int, SmartTile> smartTile in tempTiles)
            if (smartTile.Value.CanBeErosioned())
                if (smartTile.Value.type != TileType.FreshenerFull) {
                    toErosion.Add(smartTile.Value);
                } else {
                    await smartTile.Value.OnErosioned(animtime / 5);
                    return;
                }

        for (int i = 0; i < toErosion.Count; i++) await toErosion[i].OnErosioned(animtime / 5);
    }

    public async UniTask Rain() {
        Dictionary<Vector2Int, SmartTile> tempTiles = new(_tiles);
        foreach (KeyValuePair<Vector2Int, SmartTile> smartTile in tempTiles)
            if (smartTile.Value.CanBeWatered())
                await smartTile.Value.OnWatered(animtime / 5f, true);
    }

    public async UniTask Insects() {
        List<Vector2Int> flycatcherPosition = new();
        foreach (KeyValuePair<Vector2Int, SmartTile> smartTile in _tiles)
            if (smartTile.Value.type == TileType.FlycatherSeed3)
                flycatcherPosition.Add(smartTile.Key);

        if (flycatcherPosition.Count > 0) {
            for (int i = 0; i < flycatcherPosition.Count; i++)
                await _tiles[flycatcherPosition[i]].OnInsected(animtime);

            SmartTile[] alltiles = GetAllTiles();
            List<SmartTile> toSeedList = new();
            for (int i = 0; i < alltiles.Length; i++)
                if (alltiles[i].CanBeCollected()) {
                    alltiles[i].BecomeInactive();
                    toSeedList.Add(alltiles[i]);
                }

            for (int i = 0; i < toSeedList.Count; i++) {
                await UniTask.WaitForSeconds(animtime / 5);
                toSeedList[i].HarvestCrop(Crop.Flycatcher, 1);
                toSeedList[i].BecomeActive();
            }

            for (int i = 0; i < flycatcherPosition.Count; i++) _tiles[flycatcherPosition[i]].BecomeActive();
        } else {
            Dictionary<Vector2Int, SmartTile> tempTiles = new(_tiles);
            foreach (KeyValuePair<Vector2Int, SmartTile> smartTile in tempTiles)
                if (smartTile.Value.CanBeCollected())
                    await smartTile.Value.OnInsected(animtime / 5);
        }
    }

    public SmartTile[] GetAllTiles() {
        SmartTile[] resTiles = new SmartTile[_tiles.Count];

        int i = 0;
        foreach (KeyValuePair<Vector2Int, SmartTile> tile in _tiles) {
            resTiles[i] = tile.Value;
            i++;
        }

        return resTiles;
    }

    public SmartTile[] GetAllTiles(TileType type) {
        List<SmartTile> tilesL = new();

        foreach (KeyValuePair<Vector2Int, SmartTile> tile in _tiles)
            if (tile.Value.type == type)
                tilesL.Add(tile.Value);

        return tilesL.ToArray();
    }

    public bool HasTile(TileType[] type) {
        SmartTile[] resTiles = GetAllTiles();

        foreach (SmartTile tile in resTiles)
            for (int i = 0; i < type.Length; i++)
                if (tile.type == type[i])
                    return true;
        return false;
    }

    public SmartTile GetTileFromAll(TileType type) {
        SmartTile[] resTiles = GetAllTiles();

        foreach (SmartTile tile in resTiles)
            if (tile.type == type)
                return tile;
        UnityEngine.Debug.Log("trouble");
        return null;
    }

    public SmartTile[] GetHexNeighbors(Vector2Int center) {
        SmartTile[] neighbors = new SmartTile[6];

        if (center.y % 2 == 0) {
            _tiles.TryGetValue(center + new Vector2Int(0, 1), out neighbors[0]);
            _tiles.TryGetValue(center + new Vector2Int(1, 0), out neighbors[1]);
            _tiles.TryGetValue(center + new Vector2Int(0, -1), out neighbors[2]);
            _tiles.TryGetValue(center + new Vector2Int(-1, -1), out neighbors[3]);
            _tiles.TryGetValue(center + new Vector2Int(-1, 0), out neighbors[4]);
            _tiles.TryGetValue(center + new Vector2Int(-1, 1), out neighbors[5]);
        } else {
            _tiles.TryGetValue(center + new Vector2Int(1, 1), out neighbors[0]);
            _tiles.TryGetValue(center + new Vector2Int(1, 0), out neighbors[1]);
            _tiles.TryGetValue(center + new Vector2Int(1, -1), out neighbors[2]);
            _tiles.TryGetValue(center + new Vector2Int(0, -1), out neighbors[3]);
            _tiles.TryGetValue(center + new Vector2Int(-1, 0), out neighbors[4]);
            _tiles.TryGetValue(center + new Vector2Int(0, 1), out neighbors[5]);
        }

        return neighbors;
    }

    public Vector2Int[] GetHexCoordinates(Vector2Int center) {
        Vector2Int[] neighbors = new Vector2Int[6];

        if (center.y % 2 == 0) {
            neighbors[0] = center + new Vector2Int(0, 1);
            neighbors[1] = center + new Vector2Int(1, 0);
            neighbors[2] = center + new Vector2Int(0, -1);
            neighbors[3] = center + new Vector2Int(-1, -1);
            neighbors[4] = center + new Vector2Int(-1, 0);
            neighbors[5] = center + new Vector2Int(-1, 1);
        } else {
            neighbors[0] = center + new Vector2Int(1, 1);
            neighbors[1] = center + new Vector2Int(1, 0);
            neighbors[2] = center + new Vector2Int(1, -1);
            neighbors[3] = center + new Vector2Int(0, -1);
            neighbors[4] = center + new Vector2Int(-1, 0);
            neighbors[5] = center + new Vector2Int(0, 1);
        }

        return neighbors;
    }

    public SmartTile GetRandomNeighbor(Vector2Int center) {
        int i = Random.Range(0, 6);
        return GetHexNeighbors(center)[i];
    }

    public List<SmartTile> GetNeighborsWithType(Vector2Int center, TileType type) {
        SmartTile[] neighbors = GetHexNeighbors(center);
        List<SmartTile> neighborsList = new();
        for (int i = 0; i < neighbors.Length; i++)
            if (neighbors[i].type == type)
                neighborsList.Add(neighbors[i]);

        return neighborsList;
    }

    public List<SmartTile> GetNeighborsWithType(Vector2Int center, TileType type1, TileType type2) {
        SmartTile[] neighbors = GetHexNeighbors(center);
        List<SmartTile> neighborsList = new();
        for (int i = 0; i < neighbors.Length; i++)
            if (neighbors[i].type == type1 || neighbors[i].type == type2)
                neighborsList.Add(neighbors[i]);

        return neighborsList;
    }

    public SmartTile GetTile(Vector2Int center) {
        if (!_tiles.TryGetValue(center, out SmartTile smartTile)) {
            Debug.LogWarning($"Tile {center.ToString()} doestnt exist in tiles dictionary");
            return _tiles[AlwaysEmptyTile];
        }

        return smartTile;
    }

    public SmartTile GetPlayerTile() {
        return GetTile(Playercoord);
    }

    public Vector2Int GetBuildingCoordinatesByPart(Vector2Int coord) {
        Vector2Int[] neighbors = GetHexCoordinates(coord);

        TileData data = TilesTable.TileByType(_tiles[coord].type);
        if (data.IsBuilding)
            switch (data.TIndex) {
                case 0:
                    return coord;

                case 1:
                    return neighbors[2];

                case 2:
                    return neighbors[3];

                case 3:
                    return neighbors[4];
            }

        UnityEngine.Debug.Log("Trouble");
        return Vector2Int.zero;
    }

    public SmartTile GetBuildingByPart(Vector2Int coord) {
        return _tiles[GetBuildingCoordinatesByPart(coord)];
    }

    public void ChangeBuildingColor(Color newColor) {
        BuildingTilemap.color = newColor;
    }
}