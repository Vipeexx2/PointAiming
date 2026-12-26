# Point aiming

A client mod for SPT 4.1.7 and SPT 5.0 that adds point aiming like in S.T.A.L.K.E.R. 2: the weapon leans to the side below your view, and you aim over it instead of through a sight.

While aiming, press the key you already use to switch between sights. Point aiming comes after the weapon's last sight, and the next press goes back to the first one. It also works on weapons with a single sight, and on custom weapons from other mods.

There is no crosshair. Shots are angled to meet the center of the screen at 50 meters.

Light, handy weapons switch faster and heavy, clumsy ones slower. This follows the game's own aiming speed, so weapon parts, skills and injured arms count too.

You can't point aim with a mounted weapon, a stationary weapon or an underbarrel grenade launcher.

## Options

Press F12 and open Point aiming. Everything works right away, so you can adjust it while aiming.

| Option | What it does | Default |
| --- | --- | --- |
| Enabled | Adds point aiming to the sights you can switch between | on |
| Switch time | How long an average rifle takes to ease between a sight and point aiming, in seconds. 0 is the game's own speed | 0.05 |
| Weapon effect | How much the weapon's ergonomics and weight change the switch time. 0 gives every weapon the same one | 1 |
| Tilt | How far the weapon leans to the left, in degrees. Below zero it leans to the right | 45 |
| Height | How far you look over the highest sight, in centimeters | 3.5 |
| Side | How far the weapon is to the right, in centimeters | 1.5 |
| Closer | How much closer to you the weapon is than with a normal sight, in centimeters | 1.5 |

## Install

1. Get the zip for your SPT version. The two are not interchangeable.
2. Close the game.
3. Extract the zip into your SPT folder, the one with `EscapeFromTarkov.exe` in it.

## Build

You need the .NET 10 SDK and an SPT install that has been started at least once. The project looks for SPT 5.0 in `C:\SPT` and SPT 4.1.7 in `C:\SPT 4.1.7`. Change `Game` in `PointAiming.csproj` if yours are somewhere else.

```
dotnet build src/Client/PointAiming.csproj -c Release -p:Spt=5 -o build/client5
dotnet build src/Client/PointAiming.csproj -c Release -p:Spt=4 -o build/client4
dotnet run --project tests/GeometryTests.csproj
```

## License

[MIT](LICENSE)
