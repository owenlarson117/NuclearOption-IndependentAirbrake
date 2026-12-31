# IndependentAirbrake (Nuclear Option)

BepInEx 5 mod that gives the airbrake its own control, so it works at any throttle
(vanilla only deploys it when the throttle is pulled to 0).

## Features
- Airbrake on a keyboard key and/or any joystick button, in **Hold** or **Toggle** mode.
- Works on aircraft with a separate airbrake and on aircraft that brake by splitting their
  control surfaces.
- Press **F8** in game, then the joystick button you want, to bind it (Esc cancels).
- HUD throttle gauge shows `AIRBRAKE` while the brake is deployed, like vanilla.
- `AirbrakeAtIdleThrottle` (default off) keeps the vanilla throttle-0 behaviour as well.
- Adds `+IndependentAirbrake` to the game version so modded clients only match each other online.

## Install

**With [NOMM](https://github.com/Combat787/NuclearOptionModManager) (Nuclear Option Mod Manager):** search for
*Independent Airbrake* and click install.

**Manually:** install [BepInEx 5](https://github.com/BepInEx/BepInEx), download `IndependentAirbrake.zip` from the
[latest release](https://github.com/owenlarson117/NuclearOption-IndependentAirbrake/releases/latest), and extract it
into `Nuclear Option/BepInEx/plugins/IndependentAirbrake/`.

Settings: `BepInEx/config/com.local.independentairbrake.cfg`.

## Build
`dotnet build -c Release`. The .csproj references the game's DLLs from the default Steam install path.

## Changelog
- **1.0.1**: airbrake also works on aircraft that brake by splitting their control surfaces. Built against
  Nuclear Option 0.35.4; not flight-tested yet.
- **1.0.0**: first version.

## AI assistance

This mod was developed with substantial AI assistance (agentic coding tools). It is declared as AI-assisted in its
NOMNOM listing, as the registry's submission policy requires. All source is in this repository.

## License

[MIT](LICENSE)
