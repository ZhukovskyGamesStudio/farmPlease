using System;
using System.Collections;
using Cysharp.Threading.Tasks;
using Managers;
using Tables;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using ZhukovskyGamesPlugin;
using ZhukovskyGames.DebugBridge;

public class PlayerController : Singleton<PlayerController> {
    [Resettable]
    public static bool CanInteract = true;

    public KeyCode useToolKey;

    [HideInInspector]
    public Crop seedBagCrop;

    [HideInInspector]
    public SpriteRenderer currentBuildingSprite;

    [HideInInspector]
    public bool isBuilding;

    public Tile[] BuildingTiles;

    [Header("Building")]
    private Tilemap _buildingTilemap;

    private BuildingType _currentBuilding;
    private Tile _currentTile;

    private Tool _curTool;
    private bool _fromBackpack;

    private GraphicRaycaster _graphicRaycaster;
    private Vector2Int _newBuildingcoord, _oldBuilddingscoord, _helpBuildingsCoord;

    private SmartTilemap _smartTilemap;

    private UIHud _uiHud;
    private string _buildingSequenceId;
    private Vector3Int _tmpBuildingCoord;

    [SerializeField]
    private bool _isMouseWheelWorks = false;

    protected override bool IsDontDestroyOnLoad => false;

    private void Update() {
        if (CanInteract || (isBuilding && _currentTile != null)) {
            _graphicRaycaster.enabled = true;

            if (CanInteract && !SmartTilemap.IsShowingOtherFarm) {
                KeyboardControls();
            }
        } else {
            _graphicRaycaster.enabled = false;
        }

        if (isBuilding && _currentTile != null) {
            if (BridgeInput.GetMouseButton(0) && !EventSystem.current.IsPointerOverGameObject()) {
                FollowBuildingAfterCursor();
            }
        }
    }

    private void FollowBuildingAfterCursor() {
        _tmpBuildingCoord = _buildingTilemap.WorldToCell(Camera.main.ScreenToWorldPoint(BridgeInput.mousePosition));
        if ((Vector2Int)_tmpBuildingCoord != _newBuildingcoord) {
            _buildingTilemap.ClearAllTiles();
            _buildingTilemap.SetTile(_tmpBuildingCoord, _currentTile);

            _newBuildingcoord = (Vector2Int)_tmpBuildingCoord;
            
            
            bool canPlace = _smartTilemap.BuildingCanBePlaced(_currentBuilding, _newBuildingcoord);
            _uiHud.BuildingPanel.SetState(canPlace);
            _smartTilemap.ChangeBuildingColor(canPlace? Color.white : Color.red);
        }
    }

    private void KeyboardControls() {
        TryChangeToolByMouseWheel();

        if (BridgeInput.GetKeyDown(KeyCode.Space) && GameModeManager.Instance.GameMode != GameMode.RealTime && CanInteract) {
            Clock.Instance.TryAddDay();
        }

        if (BridgeInput.GetKeyDown(KeyCode.Escape))
            _uiHud.ClosePanel();

        if (BridgeInput.GetKeyDown(KeyCode.Alpha1))
            ChangeTool(0);

        // Keys follow the buttons on screen: hoe, seeds, watering can, sickle.
        if (BridgeInput.GetKeyDown(KeyCode.Alpha2))
            ChangeTool(2);

        if (BridgeInput.GetKeyDown(KeyCode.Alpha3))
            ChangeTool(1);

        if (BridgeInput.GetKeyDown(KeyCode.Alpha4))
            ChangeTool(3);
    }

    private void TryChangeToolByMouseWheel() {
        if (_isMouseWheelWorks) {
            return;
        }

        if (BridgeInput.GetAxis("Mouse ScrollWheel") < 0) {
            int curIndex = (int)_curTool;
            curIndex++;
            curIndex %= 4;
            ChangeTool(curIndex);
        }

        if (BridgeInput.GetAxis("Mouse ScrollWheel") > 0) {
            int curIndex = (int)_curTool;
            curIndex--;
            if (curIndex < 0)
                curIndex = 3;
            ChangeTool(curIndex);
        }
    }

    public void Init() {
        CanInteract = true;
        _uiHud = UIHud.Instance;
        _graphicRaycaster = _uiHud.GraphicRaycaster;
        _smartTilemap = SmartTilemap.Instance;
        _buildingTilemap = _smartTilemap.BuildingTilemap;

        ChangeTool(0);
        isBuilding = false;
        _oldBuilddingscoord = new Vector2Int(1000, 1000);
    }

    public void Click() {
        if (SmartTilemap.IsShowingOtherFarm) {
            Neighbours.NeighbourHelpPanel.Instance?.OnFarmClick();
            return;
        }

        if (_curTool == Tool.BuildingsHammer) {
            if (_smartTilemap.AvailabilityCheck("building")) {
                switch (_smartTilemap.GetPlayerTile().type) {
                    case TileType.BiogenEmpty:
                    case TileType.BiogenFull:
                    case TileType.BiogenT1:
                    case TileType.BiogenT2:
                    case TileType.BiogenT3:
                    case TileType.BiogenConstruction:
                        _oldBuilddingscoord = _smartTilemap.GetBuildingCoordinatesByPart(_smartTilemap.Playercoord);

                        //_smartTilemap.DeactiveBuilding(BuildingType.Biogen, _oldBuilddingscoord);
                        //InitializeBuilding(BuildingType.Biogen);
                        _smartTilemap.RemoveBuilding(BuildingType.Biogen, _oldBuilddingscoord);
                        InventoryManager.Instance.AddBuilding(BuildingType.Biogen);
                        break;

                    case TileType.FreshenerConstruction:
                    case TileType.FreshenerEmpty:
                    case TileType.FreshenerFull:
                    case TileType.FreshenerT1:
                    case TileType.FreshenerT2:
                    case TileType.FreshenerT3:
                    case TileType.Freshener1:
                    case TileType.Freshener2:
                    case TileType.Freshener3:
                    case TileType.Freshener4:
                    case TileType.Freshener5:
                    case TileType.Freshener6:
                        _oldBuilddingscoord = _smartTilemap.GetBuildingCoordinatesByPart(_smartTilemap.Playercoord);

                        //_smartTilemap.DeactiveBuilding(BuildingType.Freshener, _oldBuilddingscoord);
                        //InitializeBuilding(BuildingType.Freshener);
                        _smartTilemap.RemoveBuilding(BuildingType.Freshener, _oldBuilddingscoord);
                        InventoryManager.Instance.AddBuilding(BuildingType.Freshener);
                        break;

                    case TileType.SprinklerConstruction:
                    case TileType.SprinklerEmpty:
                    case TileType.Sprinkler1:
                    case TileType.Sprinkler2:
                    case TileType.Sprinkler3:
                    case TileType.Sprinkler4:
                    case TileType.Sprinkler5:
                    case TileType.SprinklerFull:
                    case TileType.SprinklerT1:
                    case TileType.SprinklerT2:
                    case TileType.SprinklerT3:
                        _oldBuilddingscoord = _smartTilemap.GetBuildingCoordinatesByPart(_smartTilemap.Playercoord);

                        //_smartTilemap.DeactiveBuilding(BuildingType.Sprinkler, _oldBuilddingscoord);
                        //InitializeBuilding(BuildingType.Sprinkler);
                        _smartTilemap.RemoveBuilding(BuildingType.Sprinkler, _oldBuilddingscoord);
                        InventoryManager.Instance.AddBuilding(BuildingType.Sprinkler);
                        break;

                    case TileType.SprinklerTarget:
                        _oldBuilddingscoord = _smartTilemap.Playercoord;

                        //_smartTilemap.DeactiveBuilding(BuildingType.SprinklerTarget, _oldBuilddingscoord);
                        //InitializeBuilding(BuildingType.SprinklerTarget);
                        _smartTilemap.RemoveBuilding(BuildingType.SprinklerTarget, _oldBuilddingscoord);
                        break;

                    case TileType.SeedDoublerConstruction:
                    case TileType.SeedDoublerEmpty:
                    case TileType.SeedDoublerFull:
                    case TileType.SeedDoublerT1:
                    case TileType.SeedDoublerT2:
                    case TileType.SeedDoublerT3:
                        _oldBuilddingscoord = _smartTilemap.GetBuildingCoordinatesByPart(_smartTilemap.Playercoord);

                        //_smartTilemap.DeactiveBuilding(BuildingType.SeedDoubler, _oldBuilddingscoord);
                        //InitializeBuilding(BuildingType.SeedDoubler);
                        _smartTilemap.RemoveBuilding(BuildingType.SeedDoubler, _oldBuilddingscoord);
                        InventoryManager.Instance.AddBuilding(BuildingType.SeedDoubler);
                        break;

                    case TileType.TractorConstruction:
                    case TileType.Tractor1:
                    case TileType.Tractor2:
                    case TileType.TractorT1:
                    case TileType.TractorT2:
                    case TileType.TractorT3:
                        _oldBuilddingscoord = _smartTilemap.GetBuildingCoordinatesByPart(_smartTilemap.Playercoord);

                        //_smartTilemap.DeactiveBuilding(BuildingType.Tractor, _oldBuilddingscoord);
                        //InitializeBuilding(BuildingType.Tractor);

                        _smartTilemap.RemoveBuilding(BuildingType.Tractor, _oldBuilddingscoord);
                        InventoryManager.Instance.AddBuilding(BuildingType.Tractor);
                        break;
                }
            }
        }

        if (isBuilding) {
            //PlaceBuilding();
        } else {
            if (CanInteract)
                ClickCoroutine().Forget();
        }
    }

    private void PlaceBuilding() {
        if (_currentTile) {
            var cur = (Vector2Int)_tmpBuildingCoord;
            if (_smartTilemap.BuildingCanBePlaced(_currentBuilding, cur) && cur != _oldBuilddingscoord) {
                _currentTile = null;
                _buildingTilemap.ClearAllTiles();
                if (!_fromBackpack) {
                    _smartTilemap.ActiveBuilding(_currentBuilding, _oldBuilddingscoord);
                    _smartTilemap.RemoveBuilding(_currentBuilding, _oldBuilddingscoord);
                } else if (_currentBuilding == BuildingType.SprinklerTarget) {
                    //_buildingShopView.BuyBuildingButton(BuildingType.Sprinkler);
                } else if (_currentBuilding != BuildingType.Sprinkler) {
                    // _buildingShopView.BuyBuildingButton(_currentBuilding);
                }

                _smartTilemap.PlaceBuilding(_currentBuilding, cur);
                QuestsManager.TriggerQuest(QuestTypes.Collect.ToString() + SpecialTargetTypes.BuildBuilding, 1);
                SaveLoadManager.Instance.EndSequence(_buildingSequenceId);

                if (_fromBackpack)
                    if (_currentBuilding == BuildingType.Sprinkler) {
                        _helpBuildingsCoord = Vector2Int.zero;
                        InitializeBuilding(BuildingType.SprinklerTarget, _fromBackpack);
                    } else {
                        StartStopBuilding();
                    }
            }
        } else if (_smartTilemap.AvailabilityCheck("building")) {
            switch (_smartTilemap.GetPlayerTile().type) {
                case TileType.BiogenEmpty:
                case TileType.BiogenFull:
                case TileType.BiogenT1:
                case TileType.BiogenT2:
                case TileType.BiogenT3:
                case TileType.BiogenConstruction:
                    _oldBuilddingscoord = _smartTilemap.GetBuildingCoordinatesByPart(_smartTilemap.Playercoord);

                    _smartTilemap.DeactiveBuilding(BuildingType.Biogen, _oldBuilddingscoord);
                    InitializeBuilding(BuildingType.Biogen);
                    break;

                case TileType.FreshenerConstruction:
                case TileType.FreshenerEmpty:
                case TileType.FreshenerFull:
                case TileType.FreshenerT1:
                case TileType.FreshenerT2:
                case TileType.FreshenerT3:
                case TileType.Freshener1:
                case TileType.Freshener2:
                case TileType.Freshener3:
                case TileType.Freshener4:
                case TileType.Freshener5:
                case TileType.Freshener6:
                    _oldBuilddingscoord = _smartTilemap.GetBuildingCoordinatesByPart(_smartTilemap.Playercoord);

                    _smartTilemap.DeactiveBuilding(BuildingType.Freshener, _oldBuilddingscoord);
                    InitializeBuilding(BuildingType.Freshener);
                    break;

                case TileType.SprinklerConstruction:
                case TileType.SprinklerEmpty:
                case TileType.Sprinkler1:
                case TileType.Sprinkler2:
                case TileType.Sprinkler3:
                case TileType.Sprinkler4:
                case TileType.Sprinkler5:
                case TileType.SprinklerFull:
                case TileType.SprinklerT1:
                case TileType.SprinklerT2:
                case TileType.SprinklerT3:
                    _oldBuilddingscoord = _smartTilemap.GetBuildingCoordinatesByPart(_smartTilemap.Playercoord);

                    _smartTilemap.DeactiveBuilding(BuildingType.Sprinkler, _oldBuilddingscoord);
                    InitializeBuilding(BuildingType.Sprinkler);
                    break;

                case TileType.SprinklerTarget:
                    _oldBuilddingscoord = _smartTilemap.Playercoord;

                    _smartTilemap.DeactiveBuilding(BuildingType.SprinklerTarget, _oldBuilddingscoord);
                    InitializeBuilding(BuildingType.SprinklerTarget);
                    break;

                case TileType.SeedDoublerConstruction:
                case TileType.SeedDoublerEmpty:
                case TileType.SeedDoublerFull:
                case TileType.SeedDoublerT1:
                case TileType.SeedDoublerT2:
                case TileType.SeedDoublerT3:
                    _oldBuilddingscoord = _smartTilemap.GetBuildingCoordinatesByPart(_smartTilemap.Playercoord);

                    _smartTilemap.DeactiveBuilding(BuildingType.SeedDoubler, _oldBuilddingscoord);
                    InitializeBuilding(BuildingType.SeedDoubler);
                    break;

                case TileType.TractorConstruction:
                case TileType.Tractor1:
                case TileType.Tractor2:
                case TileType.TractorT1:
                case TileType.TractorT2:
                case TileType.TractorT3:
                    _oldBuilddingscoord = _smartTilemap.GetBuildingCoordinatesByPart(_smartTilemap.Playercoord);

                    _smartTilemap.DeactiveBuilding(BuildingType.Tractor, _oldBuilddingscoord);
                    InitializeBuilding(BuildingType.Tractor);
                    break;
            }
        }
    }

    public async UniTask ClickCoroutine() {
        bool didSomething = false;
        string sequenceId = null;
        var tile = _smartTilemap.GetTile(_smartTilemap.Playercoord);

        if (GameModeManager.Instance.ShowTileType) {
            Debug.Log(_smartTilemap.Playercoord + "   " + tile.type);
        }

        if (tile.type == TileType.Rocks) {
            return;
        }

        if (_smartTilemap.AvailabilityCheck("click")) {
            sequenceId = SaveLoadManager.Instance.StartSequence();
            await _smartTilemap.ClickTile();
            SaveLoadManager.Instance.EndSequence(sequenceId);
            return;
        }
       

        switch (_curTool) {
            case Tool.Hoe: {
                if (!Energy.Instance.HasEnergy()) {
                    break;
                }

                if (!_smartTilemap.AvailabilityCheck("hoe")) {
                    break;
                }

                sequenceId = SaveLoadManager.Instance.StartSequence();
                didSomething = true;

                Energy.Instance.LoseOneEnergy();
                Vector2Int coord = _smartTilemap.Playercoord;
                InventoryManager.Instance.AddXp(ConfigsManager.Instance.CostsConfig.XpForBaseAction);
                await _smartTilemap.HoeTile();

                if (InventoryManager.Instance.IsToolWorking(ToolBuff.Doublehoe)) {
                    await _smartTilemap.HoeRandomNeighbor(coord);
                }

                break;
            }
            case Tool.Watercan when InventoryManager.Instance.IsToolWorking(ToolBuff.Fertilizer): {
                if (!_smartTilemap.AvailabilityCheck("fertilizer")) {
                    break;
                }
                sequenceId = SaveLoadManager.Instance.StartSequence();
                didSomething = true;
                InventoryManager.Instance.AddXp(ConfigsManager.Instance.CostsConfig.XpForBaseAction);
                InventoryManager.Instance.UseOneFertilizer();
                _uiHud.FastPanelScript.UpdateToolsImages();
                await _smartTilemap.NewDayTile();
                break;
            }
            case Tool.Watercan when !InventoryManager.Instance.IsToolWorking(ToolBuff.Fertilizer): {
              
                bool hasUnlimited = InventoryManager.Instance.IsToolWorking(ToolBuff.Unlimitedwatercan);
                if (!hasUnlimited  && !Energy.Instance.HasEnergy()) {
                    break;
                }

                if (!_smartTilemap.AvailabilityCheck("water")) {
                    break;
                }

                sequenceId = SaveLoadManager.Instance.StartSequence();
                didSomething = true;

                if (!hasUnlimited) {
                    Energy.Instance.LoseOneEnergy();
                }

                InventoryManager.Instance.AddXp(ConfigsManager.Instance.CostsConfig.XpForBaseAction);
                await _smartTilemap.WaterTile();
                break;
            }

            case Tool.SeedBag: {
                bool hasCarpetSeeder = InventoryManager.Instance.IsToolWorking(ToolBuff.Carpetseeder);
                if (!hasCarpetSeeder && !Energy.Instance.HasEnergy()) {
                    break;
                }

                if (InventoryManager.SeedsInventory[seedBagCrop] <= 0) {
                    break;
                }

                if (!_smartTilemap.AvailabilityCheck("seed")) {
                    break;
                }

                sequenceId = SaveLoadManager.Instance.StartSequence();
                didSomething = true;

                InventoryManager.Instance.LoseSeed(seedBagCrop);
                if (!hasCarpetSeeder) {
                    Energy.Instance.LoseOneEnergy();
                }

                InventoryManager.Instance.AddXp(ConfigsManager.Instance.CostsConfig.XpForBaseAction);
                await _smartTilemap.SeedTile(seedBagCrop);
                break;
            }

            case Tool.Collect: {
                bool hasGoldenScythe = RealShopUtils.IsGoldenScytheActive(SaveLoadManager.CurrentSave.RealShopData);
                bool hasWetScythe = InventoryManager.Instance.IsToolWorking(ToolBuff.Wetscythe) &&!hasGoldenScythe;
                bool hasGreenScythe = InventoryManager.Instance.IsToolWorking(ToolBuff.Greenscythe)&&!hasGoldenScythe;
                var playerTile = _smartTilemap.GetPlayerTile();

                if (hasWetScythe && _smartTilemap.AvailabilityCheck("water")) {
                    sequenceId = SaveLoadManager.Instance.StartSequence();
                    didSomething = true;

                    InventoryManager.Instance.AddXp(ConfigsManager.Instance.CostsConfig.XpForBaseAction);
                    await _smartTilemap.WaterTile();
                    break;
                }

                if (hasGreenScythe && playerTile.type == TileType.WateredSoil && Energy.Instance.HasEnergy()) {
                    sequenceId = SaveLoadManager.Instance.StartSequence();
                    didSomething = true;

                    Vector2Int coord = _smartTilemap.Playercoord;
                    while (_smartTilemap.GetTile(coord).type == TileType.WateredSoil) {
                        await _smartTilemap.GetTile(coord).OnNeyDayed(_smartTilemap.animtime);
                    }

                    break;
                }

                if (_smartTilemap.AvailabilityCheck("collect")) {
                    sequenceId = SaveLoadManager.Instance.StartSequence();
                    didSomething = true;

                    //InventoryManager.Instance.AddXp(hasGoldenScythe ? 3 :1  );
                    await _smartTilemap.CollectTile();
                }

                break;
            }
        }

        if (didSomething) {
            SaveLoadManager.Instance.EndSequence(sequenceId);
        }
    }

    public void RightClick() {
        if (SmartTilemap.IsShowingOtherFarm) {
            return;
        }

        if (isBuilding) {
            if (_currentTile) {
                _currentTile = null;
                _buildingTilemap.ClearAllTiles();

                if (!_fromBackpack)
                    _smartTilemap.ActiveBuilding(_currentBuilding, _oldBuilddingscoord);
                else if (_currentBuilding == BuildingType.SprinklerTarget)
                    _smartTilemap.RemoveBuilding(BuildingType.Sprinkler, _helpBuildingsCoord);

                SaveLoadManager.Instance.EndSequence(_buildingSequenceId);

                if (_fromBackpack)
                    StartStopBuilding();
            } else {
                StartStopBuilding();
            }
        } else if (CanInteract) {
            RightClickCoroutine().Forget();
        }
    }

    public async UniTask RightClickCoroutine() {
        Tool before = _curTool;
        _curTool = Tool.Collect;
        await ClickCoroutine();
        _curTool = before;
    }

    public Tool CurTool => _curTool;

    public void ChangeTool(int index) {
        _curTool = (Tool)index;
        _uiHud.ChangeInventoryHover(index);
    }

    public void CancelBuilding() {
        _uiHud.SetBuildingPanelState(false);
        SaveLoadManager.Instance.EndSequence(_buildingSequenceId);
        isBuilding = false;
        _buildingTilemap.ClearAllTiles();
    }

    public void ChangeTool(Tool tool) {
        ChangeTool((int)tool);
    }

    public void StartStopBuilding() {
        if (isBuilding) {
            CancelBuilding();
        } else {
            _uiHud.SetBuildingPanelState(true);
            _uiHud.BuildingPanel.Activate(FollowBuildingAfterCursor,PlaceBuilding);
            
            _buildingTilemap.ClearAllTiles();
            _buildingSequenceId = SaveLoadManager.Instance.StartSequence();
            isBuilding = true;
        }
    }

    public void InitializeBuilding(BuildingType type, bool isFromBackpack = false) {
        _currentBuilding = type;
        _fromBackpack = isFromBackpack;
        _oldBuilddingscoord = Vector2Int.zero;
        _tmpBuildingCoord = Vector3Int.zero;
        _currentTile = BuildingsTable.BuildingByType(type).BuildingPanelTile;
        _buildingTilemap.SetTile(Vector3Int.zero, _currentTile);
    }
}

[Serializable]
public enum Tool {
    Hoe = 0,
    Watercan,
    SeedBag,
    Collect,
    BuildingsHammer
}