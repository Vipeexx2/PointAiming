using System;
using EFT;
using HarmonyLib;

namespace PointAiming;

/// <summary>Keeps the mouse as fast while aiming as it is without aiming.</summary>
internal static class Sensitivity
{
    private static Settings _settings;
#if !SPT5
    private static readonly AccessTools.FieldRef<Player, Func<float>> NormalField = AccessTools.FieldRefAccess<Player, Func<float>>("GetSensitivity");

    private static readonly AccessTools.FieldRef<Player, float> ModifierField = AccessTools.FieldRefAccess<Player, float>("_mouseSensitivityModifier");
#endif

    public static void Start(Harmony harmony, Settings settings)
    {
        _settings = settings;
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Player), "GetRotationMultiplier", Type.EmptyTypes)
                ?? throw new MissingMethodException(nameof(Player), "GetRotationMultiplier"),
            postfix: new HarmonyMethod(typeof(Sensitivity), nameof(AfterGetSpeed)));
    }

    // The game multiplies the aiming sensitivity from its settings by what the sight or weapon says. Without aiming, it is the normal
    // sensitivity with only the armor's effect on it, so this gives the same.
    private static void AfterGetSpeed(Player __instance, ref float __result)
    {
        if ((!_settings.PointSensitivity.Value && !_settings.SightSensitivity.Value) || __instance != GamePlayerOwner.MyPlayer)
        {
            return;
        }

        var hands = __instance.HandsController;
        var animation = __instance.ProceduralWeaponAnimation;
        if (hands == null || !hands.IsAiming || animation == null)
        {
            return;
        }

        var option = PointAim.IsSelected(animation) ? _settings.PointSensitivity : _settings.SightSensitivity;
        if (!option.Value)
        {
            return;
        }

#if SPT5
        var normal = __instance.GetSensitivity;
        var modifier = __instance._mouseSensitivityModifier;
#else
        var normal = NormalField(__instance);
        var modifier = ModifierField(__instance);
#endif
        if (normal != null)
        {
            __result = normal.Invoke() * (1f + modifier);
        }
    }
}
