# Point aiming

A client mod for SPT 4.1.7 and SPT 5.0 that adds point aiming like in S.T.A.L.K.E.R. 2: the weapon leans to the side below your view, and you aim over it instead of through a sight.

There are two ways to point aim: the key that switches sights, or a key of your own. You can use both, or turn one of them off with **Point aim with**.

While aiming, press the key you already use to switch between sights. Point aiming comes after the weapon's last sight, and the next press goes back to the first one. It also works on weapons with a single sight, and on custom weapons from other mods.

## Point aiming key

You can also set a key that goes straight to point aiming, even when you aren't aiming yet. Press F12, open Point aiming and set **Key** to any key or mouse button except the left one, or to a combination such as Alt + V. Then pick **How to use it**:

- **Hold:** point aiming lasts as long as you hold the key.
- **Click:** press once to start and again to stop.
- **Double click:** press twice quickly to start and twice again to stop.

When you stop, you go back to the sight you were using, or stop aiming if you weren't using one. The aim button then carries on from where you last stopped aiming without the key, whether that was a sight or point aiming. Turn off **Aim button returns to point aiming** if it should always go to the first sight instead.

If the key should only work while you are already aiming, set **Point aim with** to **Only the key, while aiming**.

The key can be the button you aim with. With **Hold** on the right mouse button, holding it point aims and a short press aims normally. Another short press stops aiming. **Hold time** sets how long counts as holding. With **Double click**, a single press still aims normally.

## Good to know

There is no crosshair. Shots are angled to meet the center of the screen at 25 meters. You can change that distance with **Center distance**.

Light, handy weapons switch faster and heavy, clumsy ones slower. This follows the game's own aiming speed, so weapon parts, skills and injured arms count too.

You can't point aim with a mounted weapon, a stationary weapon or an underbarrel grenade launcher.

## Options

Press F12 and open Point aiming. Everything works right away, so you can adjust it while aiming.

| Option | What it does | Default |
| --- | --- | --- |
| Enabled | Turns point aiming on or off | on |
| Aim button returns to point aiming | After you stop aiming on point aiming that you reached with the switch sight key, the aim button point aims again. Off: it always goes to the first sight or scope | on |
| When you change weapons | For point aiming that you reached with the switch sight key. Same for all weapons: point aiming on one means point aiming on all, and going to a sight on one does that for all too. Each weapon remembers its own: every weapon stays the way you left it. Start on a sight: every weapon you change to starts on a sight or scope. Does nothing when the option above is off | Same for all weapons |
| Center distance | The distance at which shots hit the center of the screen, in meters | 25 |
| Point aim with | Both, only the key set below, only that key and only while you are already aiming, or only the switch sight key | Both |
| Key | Goes straight to point aiming | not set |
| How to use it | Hold, Click or Double click | Hold |
| Hold time | How long to hold the button you also aim with before it point aims, in seconds. Anything shorter aims normally | 0.15 |
| Switch time | How long an average rifle takes to ease between a sight and point aiming, in seconds. 0 is the game's own speed | 0.05 |
| Weapon effect | How much the weapon's ergonomics and weight change the switch time. 0 gives every weapon the same one | 1 |
| No sensitivity slowdown when point aiming | Your mouse is as fast while point aiming as it is without aiming | off |
| No sensitivity slowdown through sights and scopes | Your mouse is as fast while aiming through any sight or scope as it is without aiming. Zoomed scopes will feel very fast | off |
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
