using BepInEx;
using BepInEx.Configuration;
#if SPT5
using BepInEx.Unity.IL2CPP;
using BepInEx.Unity.IL2CPP.Configuration;
#endif

namespace PointAiming;

[BepInPlugin(Guid, "Point aiming", "1.3.1")]
#if SPT5
public class Plugin : BasePlugin
{
    internal const string Guid = "com.vipe-exx2.pointaiming";

    public override void Load() => PointAim.Start(Log, new Settings(Config));
}
#else
public class Plugin : BaseUnityPlugin
{
    internal const string Guid = "com.vipe-exx2.pointaiming";

    private void Awake() => PointAim.Start(Logger, new Settings(Config));
}
#endif

/// <summary>The options in the F12 menu. All of them work right away.</summary>
internal sealed class Settings
{
    public readonly ConfigEntry<bool> Enabled;
    public readonly ConfigEntry<PointWay> Way;
    public readonly ConfigEntry<bool> Remember;
    public readonly ConfigEntry<WeaponChange> OnChange;
    public readonly ConfigEntry<KeyboardShortcut> Key;
    public readonly ConfigEntry<KeyMode> KeyMode;
    public readonly ConfigEntry<float> HoldTime;
    public readonly ConfigEntry<float> SwitchTime;
    public readonly ConfigEntry<float> WeaponEffect;
    public readonly ConfigEntry<float> CenterDistance;
    public readonly ConfigEntry<bool> PointSensitivity;
    public readonly ConfigEntry<bool> SightSensitivity;
    public readonly ConfigEntry<float> Tilt;
    public readonly ConfigEntry<float> Height;
    public readonly ConfigEntry<float> Side;
    public readonly ConfigEntry<float> Closer;

    public Settings(ConfigFile config)
    {
        Enabled = config.Bind("Point aiming", "Enabled", true, "Turns point aiming on or off.");
        Way = config.Bind("Point aiming key", "Point aim with", PointWay.Both, "Both: use the key you set below, or press the game's switch sight key while aiming, where point aiming comes after the last sight. Only the key set below, or only the switch sight key: the other one doesn't point aim. Only the key, while aiming: the key below does nothing until you are already aiming, and the switch sight key doesn't point aim. The key below has to be set for it to do anything.");
        Key = config.Bind("Point aiming key", "Key", KeyboardShortcut.Empty, "Goes straight to point aiming, also when you aren't aiming yet, unless you chose 'Only the key, while aiming' above. It can be any key or mouse button except the left one, or a combination. It can also be the button you aim with: with Hold, a short press then still aims normally.");
        KeyMode = config.Bind("Point aiming key", "How to use it", PointAiming.KeyMode.Hold, "Hold: point aiming lasts as long as you hold the key. Click: press once to start and again to stop. Double click: press twice quickly to start and twice again to stop.");
        HoldTime = Bind(config, "Point aiming key", "Hold time", 0.15f, 0.05f, 0.5f, "Only for Hold on the button you also aim with: how long to hold it for point aiming, in seconds. Anything shorter aims normally. Raise it if short presses point aim by mistake.");
        Remember = config.Bind("Point aiming", "Aim button returns to point aiming", true, "When you stop aiming while on point aiming that you reached with the switch sight key. On: the aim button point aims again the next time. Off: it always goes to the weapon's first sight or scope.");
        OnChange = config.Bind("Point aiming", "When you change weapons", WeaponChange.Shared, "For point aiming that you reached with the switch sight key. Same for all weapons: point aiming on one means point aiming on all, and going to a sight on one does that for all too. Each weapon remembers its own: every weapon stays the way you left it. Start on a sight: every weapon you change to starts on a sight or scope. Does nothing when 'Aim button returns to point aiming' is off.");
        SwitchTime = Bind(config, "Point aiming", "Switch time", 0.05f, 0f, 1.5f, "How long an average rifle takes to ease between a sight and point aiming, in seconds. Higher is smoother, 0 is the game's own speed.");
        WeaponEffect = Bind(config, "Point aiming", "Weapon effect", 1f, 0f, 2f, "How much the weapon's ergonomics and weight change the switch time. Light, handy weapons switch faster and heavy, clumsy ones slower. 0 gives every weapon the same switch time.");
        CenterDistance = Bind(config, "Point aiming", "Center distance", 25f, 5f, 200f, "The distance at which shots hit the center of the screen while point aiming, in meters. Closer than this they land below the center, further away above it.");
        PointSensitivity = config.Bind("Mouse", "No sensitivity slowdown when point aiming", false, "Your mouse is as fast while point aiming as it is without aiming.");
        SightSensitivity = config.Bind("Mouse", "No sensitivity slowdown through sights and scopes", false, "Your mouse is as fast while aiming through any sight or scope as it is without aiming. Zoomed scopes will feel very fast.");
        Tilt = Bind(config, "Weapon position", "Tilt", 45f, -60f, 60f, "How far the weapon leans to the left, in degrees. Below zero it leans to the right.");
        Height = Bind(config, "Weapon position", "Height", 3.5f, 0f, 12f, "How far you look over the highest sight, in centimeters. Higher shows less of the weapon.");
        Side = Bind(config, "Weapon position", "Side", 1.5f, -10f, 10f, "How far the weapon is to the right, in centimeters. Below zero it is to the left.");
        Closer = Bind(config, "Weapon position", "Closer", 1.5f, -10f, 15f, "How much closer to you the weapon is than with a normal sight, in centimeters. Below zero it is further away.");
    }

    private static ConfigEntry<float> Bind(ConfigFile config, string section, string key, float standard, float lowest, float highest, string description) =>
        config.Bind(section, key, standard, new ConfigDescription(description, new AcceptableValueRange<float>(lowest, highest)));
}
