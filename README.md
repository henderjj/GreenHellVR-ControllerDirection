# Green Hell VR – Controller Direction

A [MelonLoader](https://github.com/LavaGang/MelonLoader) mod for the PC version of Green Hell VR. Smooth thumbstick movement follows the direction your **left controller** is pointing instead of the direction your head is facing, so you can look around freely while walking.

This is an unofficial fan-made mod. It is not affiliated with or endorsed by the game's developers or publishers.

## Compatibility

Made for the new PC version with co-op (December 2026). It does not work with the original PC version, which has completely different code.

Tested with game version 2.6.0 (Steam build 27281824) and MelonLoader 0.7.3 (x64).

## Installation

1. Install MelonLoader 0.7.3 (x64) into the game folder.
2. Download `ControllerDirection.dll` from the [latest release](https://github.com/henderjj/GreenHellVR-ControllerDirection/releases/latest) and put it in the game's `Mods` folder. You can also [build it yourself](#building).
3. In the game, set movement to walking rather than teleport.

To uninstall, delete `Mods\ControllerDirection.dll`. The mod changes nothing on disk except its own settings.

## Settings

Start the game once with the mod installed, close it, then edit `UserData\MelonPreferences.cfg` in the game folder:

| Setting | Default | Description |
|---|---|---|
| `Enabled` | `true` | Turns the mod on or off |
| `YawOffsetDegrees` | `0` | Added to the controller's heading. Positive turns the walking direction right, negative left |
| `DebugLogging` | `false` | Logs headings while moving, and every switch between controller and head direction |

## How it behaves

- Only the controller's horizontal heading is used, so tilting your hand doesn't change your speed. Near vertical, the controller's up axis takes over to avoid sudden direction flips.
- It reads the tracked controller pose, not the animated hand model.
- If the left controller isn't tracked or something fails, the game's normal head direction is used.
- Speed, stamina, collision, turning, teleport, swimming and climbing code is not modified.
- Only the local player is affected in co-op.
- In the game's left-handed mode, walking moves to the right thumbstick, but the direction still comes from the left controller.

## Testing status

Confirmed in a headset: walking in the controller's direction, looking elsewhere while walking, tilting the controller up and down, sprinting and menus.

Not yet confirmed: strafing and walking backwards, turning while walking, swimming, climbing, loss of controller tracking, and co-op.

## Building

You need a .NET SDK, the .NET Framework 4.8 targeting pack, and the game with MelonLoader installed. The game's and MelonLoader's DLLs are referenced from your own installation and are not included here.

```powershell
dotnet build -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Green Hell VR"
```

The DLL is written to `bin\Release`.

## How it works

The game contains an unused controller-direction movement mode. A Harmony patch on `BNG.SmoothLocomotion.UpdateMovement` selects that mode for the local player and supplies a stable, yaw-only heading, then restores the original values after each call.

## Credits

[GreenHellVR_bhaptics](https://github.com/floh-bhaptics/GreenHellVR_bhaptics) by Florian Fahrenberger was a helpful reference for setting up a mod project for this version of the game.

## License

[MIT](LICENSE)
