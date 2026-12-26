using BepInEx;
using BepInEx.Configuration;
#if SPT5
using BepInEx.Unity.IL2CPP;
#endif

namespace PointAiming;

[BepInPlugin(Guid, "Point aiming", "1.0.0")]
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
    public readonly ConfigEntry<float> SwitchTime;
    public readonly ConfigEntry<float> WeaponEffect;
    public readonly ConfigEntry<float> Tilt;
    public readonly ConfigEntry<float> Height;
    public readonly ConfigEntry<float> Side;
    public readonly ConfigEntry<float> Closer;

    public Settings(ConfigFile config)
    {
        Enabled = config.Bind("Point aiming", "Enabled", true, "While aiming, the key that switches sights also switches to point aiming. It comes after the weapon's last sight.");
        SwitchTime = Bind(config, "Point aiming", "Switch time", 0.05f, 0f, 1.5f, "How long an average rifle takes to ease between a sight and point aiming, in seconds. Higher is smoother, 0 is the game's own speed.");
        WeaponEffect = Bind(config, "Point aiming", "Weapon effect", 1f, 0f, 2f, "How much the weapon's ergonomics and weight change the switch time. Light, handy weapons switch faster and heavy, clumsy ones slower. 0 gives every weapon the same switch time.");
        Tilt = Bind(config, "Weapon position", "Tilt", 45f, -60f, 60f, "How far the weapon leans to the left, in degrees. Below zero it leans to the right.");
        Height = Bind(config, "Weapon position", "Height", 3.5f, 0f, 12f, "How far you look over the highest sight, in centimeters. Higher shows less of the weapon.");
        Side = Bind(config, "Weapon position", "Side", 1.5f, -10f, 10f, "How far the weapon is to the right, in centimeters. Below zero it is to the left.");
        Closer = Bind(config, "Weapon position", "Closer", 1.5f, -10f, 15f, "How much closer to you the weapon is than with a normal sight, in centimeters. Below zero it is further away.");
    }

    private static ConfigEntry<float> Bind(ConfigFile config, string section, string key, float standard, float lowest, float highest, string description) =>
        config.Bind(section, key, standard, new ConfigDescription(description, new AcceptableValueRange<float>(lowest, highest)));
}
