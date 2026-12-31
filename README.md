# IndependentAirbrake (Nuclear Option)

BepInEx 5 mod that gives the airbrake its own control, so it works at any throttle
(vanilla only deploys it when the throttle is pulled to 0).

## Features
- Airbrake on a keyboard key and/or any joystick button, in **Hold** or **Toggle** mode.
- Works on aircraft with a separate airbrake and on aircraft that brake by splitting their
  control surfaces. Aircraft with neither (Chicane, Cricket, Medusa, Tarantula, Hammerhead, Ibis) have no brake to open.
- Press **F8** in game, then the joystick button you want, to bind it (Esc cancels).
- HUD throttle gauge shows `AIRBRAKE` while the brake is deployed, like vanilla.
- `AirbrakeAtIdleThrottle` (default off) keeps the vanilla throttle-0 behaviour as well.
- Adds `+IndependentAirbrake` to the game version so modded clients only match each other online.

## Install

**With [NOMM](https://github.com/Combat787/NuclearOptionModManager) (Nuclear Option Mod Manager):** search for
*Independent Airbrake* and click install.

**Manually:** install [BepInEx 5](https://github.com/BepInEx/BepInEx), download `IndependentAirbrake.dll` from the
[latest release](https://github.com/owenlarson117/NuclearOption-IndependentAirbrake/releases/latest), and put it
in `Nuclear Option/BepInEx/plugins/IndependentAirbrake/`.

Settings: `BepInEx/config/com.local.independentairbrake.cfg`.

## Build
`dotnet build -c Release`. The .csproj references the game's DLLs from the default Steam install path.

## Changelog
- **1.0.1**: airbrake also works on aircraft that brake by splitting their control surfaces. Built for
  Nuclear Option 0.35.4. Flight-tested on every aircraft with a brake: Revoker, Mercator, Vortex,
  Compass and Vagrant (separate airbrake), Darkreach, Brawler, Ifrit and AB-4 (split surfaces).
- **1.0.0**: first version.

## AI use

AI was used to generate the code, as C# is not my area of expertise. I reviewed every line, and edited and audited
the code myself. The mod is declared as AI-assisted in its NOMNOM listing, and all source is in this repository.

## License

[MIT](LICENSE)
