# Debug Bridge

Drive a running Unity game from outside: screenshots, clicks, drags, keys, UI and scene inspection, plus your own commands.
Everything goes over HTTP on `127.0.0.1` and through virtual input inside Unity. The OS mouse, keyboard and window focus
are never touched, so the game can run in a hidden window while you keep working.

The bridge is compiled only into the editor, development builds and builds with the `DEBUG_BRIDGE` define.
A release build keeps only `BridgeInput` (forwards to `Input`) and `DebugBridge.IsActive` (always `false`).

## Install into another project

1. Copy this folder into the project's `Packages/` folder (or add it as a git or local package).
2. Replace the game's own legacy input calls: `Input.mousePosition` → `BridgeInput.mousePosition`, `Input.GetKeyDown` →
   `BridgeInput.GetKeyDown`, and so on (`using ZhukovskyGames.DebugBridge;`). uGUI needs no changes.
3. Optional: register game commands (see below) and keep the bridge's save apart from the real one with `DebugBridge.IsActive`.

Requires uGUI with the legacy input module (`StandaloneInputModule`). The new Input System is not supported yet.

## Run

Build a player that looks like release but contains the bridge:

```
Unity.exe -batchmode -quit -projectPath <project> -executeMethod ZhukovskyGames.DebugBridge.Editor.DebugBridgeBuild.BuildWindows -debugBridgeBuildPath <out>\Game.exe
```

or `Tools > Debug Bridge > Build Windows Player With Bridge...` in the editor.

Start it hidden (Windows): the window starts minimized without focus and is moved off screen.

```
powershell -File Packages/com.zhukovskygames.debugbridge/Tools~/Start-BridgeGame.ps1 -Exe <out>\Game.exe
```

Player arguments: `-debugbridge` (required), `-debugbridge-port 17777`, `-debugbridge-out <screenshot folder>`,
`-debugbridge-sound` (sound is muted otherwise), `-debugbridge-fps 30` (frame cap so a hidden game stays light; 0 keeps the game's own). In the editor, launch Unity with `-debugbridge` and enter play mode.

## Commands

`GET http://127.0.0.1:17777/<command>?arg=value` (POST with a form body works too). `/help` lists everything.
Coordinates are window pixels with the origin at the **top left**, as in screenshots.

| command | what it does |
|---|---|
| `ping` | version, scenes, screen size, fps |
| `screenshot?scale=0.5&region=x,y,w,h` | saves a PNG, returns its path |
| `click?x=&y=` or `?path=` / `?name=` / `?text=` | click through the EventSystem; `button=right`, `hold=`, `wait=` |
| `move`, `drag?x1&y1&x2&y2&duration=`, `scroll?dy=` | hover, drag, wheel |
| `key?code=Space` | key press seen by `BridgeInput.GetKeyDown`; `hold=` |
| `type?text=&path=&submit=1` | sets the text of an `InputField` / `TMP_InputField` |
| `ui` | interactive elements with text, rect and `reachable` (a click at the center lands on it) |
| `texts` | visible texts, top to bottom |
| `hit?x=&y=` | what a click there would hit |
| `hierarchy?path=&depth=&inactive=1&components=1`, `find?name=` | scene inspection |
| `log?since=&errors=1` | recent log messages |
| `wait?seconds=` / `frames=`, `timescale?value=`, `quit` | control |

## Game commands

```csharp
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEBUG_BRIDGE
static class MyBridgeCommands {
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        DebugBridge.RegisterCommand("state", args => new JsonWriter().BeginObject().Prop("coins", Game.Coins).EndObject().ToString(), "game state");
    }
}
#endif
```

A handler returns JSON or plain text. For commands that take several frames register a
`(BridgeArgs args, BridgeResult result) => IEnumerator` handler and `yield` as in a coroutine.
Register at `BeforeSceneLoad` or later.
