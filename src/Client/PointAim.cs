using System;
using BepInEx.Logging;
using EFT;
using EFT.Animations;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;
using SightNBone = EFT.Animations.ProceduralWeaponAnimation.SightNBone;

namespace PointAiming;

/// <summary>
/// Adds point aiming to the end of the weapon's list of sights. The game then treats it as one more sight: the key that switches
/// sights reaches it, and the game itself moves the camera there and tilts the weapon.
/// </summary>
internal static class PointAim
{
    private static ManualLogSource _log;
    private static Settings _settings;
    private static bool _reported;

    private static ProceduralWeaponAnimation _animation;
    private static Transform _eye;
    private static SightNBone _sight;
    private static bool _alignmentChanged;
    private static bool _wasSelected;

    // Whether you left your aim on point aiming, also while you aren't aiming. The game itself loses this whenever it looks for the sights,
    // such as when you take out a weapon: it checks the selected sight before point aiming is back in the list.
    private static bool _chosen;
    private static ProceduralWeaponAnimation _owner;
    private static string _gun;

    // The weapons you left on point aiming, for when each one remembers its own.
    private static readonly System.Collections.Generic.HashSet<string> ChosenOn = new System.Collections.Generic.HashSet<string>();

    // The switch between a sight and point aiming.
    private static bool _switching;
    private static bool _measured;
    private static float _switchStart;
    private static float _switchTime;
    private static Vector3 _cameraFrom;
    private static Vector3 _cameraOffset;
    private static Quaternion _turnFrom;
    private static Quaternion _turnTo;
#if !SPT5
    private static readonly AccessTools.FieldRef<ProceduralWeaponAnimation, IFirearmAnimationDataRepresenter> GunField =
        AccessTools.FieldRefAccess<ProceduralWeaponAnimation, IFirearmAnimationDataRepresenter>("_firearmAnimationData");

    private static readonly AccessTools.FieldRef<ProceduralWeaponAnimation, Quaternion> TurnField =
        AccessTools.FieldRefAccess<ProceduralWeaponAnimation, Quaternion>("_targetScopeRotation");
#endif

    public static void Start(ManualLogSource log, Settings settings)
    {
        _log = log;
        _settings = settings;

        var harmony = new Harmony(Plugin.Guid);
        var type = typeof(ProceduralWeaponAnimation);
        harmony.Patch(Find(AccessTools.DeclaredMethod(type, "FindAimTransforms", Type.EmptyTypes), "FindAimTransforms"),
            postfix: new HarmonyMethod(typeof(PointAim), nameof(AfterFindSights)));
        harmony.Patch(Find(AccessTools.DeclaredMethod(type, "CycleScopes", new[] { typeof(int) }), "CycleScopes"),
            new HarmonyMethod(typeof(PointAim), nameof(BeforeSwitch)), new HarmonyMethod(typeof(PointAim), nameof(AfterSwitch)));
        harmony.Patch(Find(AccessTools.PropertySetter(type, "IsAiming"), "set_IsAiming"),
            postfix: new HarmonyMethod(typeof(PointAim), nameof(AfterAim)));
        harmony.Patch(Find(AccessTools.DeclaredMethod(type, "FindCameraDepth", Type.EmptyTypes), "FindCameraDepth"),
            postfix: new HarmonyMethod(typeof(PointAim), nameof(AfterFindDepth)));
        harmony.Patch(Find(AccessTools.DeclaredMethod(type, "CalculateCameraPosition", Type.EmptyTypes), "CalculateCameraPosition"),
            postfix: new HarmonyMethod(typeof(PointAim), nameof(AfterPlaceCamera)));

        settings.Enabled.SettingChanged += (_, _) => Try(FindSightsAgain);
        settings.Way.SettingChanged += (_, _) => Try(FindSightsAgain);
        settings.Tilt.SettingChanged += (_, _) => Try(Adjust);
        settings.Height.SettingChanged += (_, _) => Try(Adjust);
        settings.Side.SettingChanged += (_, _) => Try(Adjust);
        settings.Closer.SettingChanged += (_, _) => Try(Adjust);
        settings.CenterDistance.SettingChanged += (_, _) => Try(Adjust);

        // Switching sights still reaches point aiming if this doesn't work.
        Try(() => PointKey.Start(harmony, settings));
        Try(() => Sensitivity.Start(harmony, settings));
    }

    private static System.Reflection.MethodInfo Find(System.Reflection.MethodInfo method, string name) =>
        method ?? throw new MissingMethodException(nameof(ProceduralWeaponAnimation), name);

    private static void AfterFindSights(ProceduralWeaponAnimation __instance) => Try(AddSight, __instance);

    // The game measures each sight from scratch, but keeps corrections it made for iron sights. Those would throw off point aiming,
    // and the ones for point aiming would throw off every other sight.
    private static void BeforeSwitch(ProceduralWeaponAnimation __instance) => Try(PrepareSwitch, __instance);

    private static void PrepareSwitch(ProceduralWeaponAnimation animation)
    {
        if (animation != _animation)
        {
            return;
        }

        _cameraFrom = animation._vCameraTarget;
        _turnFrom = GetTurn(animation);
        if (!_alignmentChanged && !IsSelected(animation))
        {
            return;
        }

        _alignmentChanged = false;
#if SPT5
        animation.RestoreIronSightAlignment();
#else
        animation.method_12();
#endif
    }

    private static void AfterSwitch(ProceduralWeaponAnimation __instance) => Try(StartSwitch, __instance);

    private static void StartSwitch(ProceduralWeaponAnimation animation)
    {
        if (animation != _animation)
        {
            return;
        }

        Align(animation);
        var selected = IsSelected(animation);
        // Not while the game looks for the sights, when point aiming isn't in the list yet.
        if (IndexIn(animation) >= 0)
        {
            SetChosen(selected);
        }

        // Pressing the key again halfway starts over from wherever the weapon is by then.
        if (selected != _wasSelected || _switching)
        {
            _wasSelected = selected;
            _switchTime = Geometry.SwitchTime(_settings.SwitchTime.Value, animation.AimingSpeed, _settings.WeaponEffect.Value);
            _switching = animation.IsAiming && _switchTime > 0f;
            _measured = false;
            _switchStart = Time.time;
            _turnTo = GetTurn(animation);
        }
    }

    // Moves the eye forward along the weapon, which brings the weapon closer. The game works this distance out again each time.
    private static void AfterFindDepth(ProceduralWeaponAnimation __instance) => Try(BringCloser, __instance);

    private static void BringCloser(ProceduralWeaponAnimation animation)
    {
        if (animation == _animation && IsSelected(animation))
        {
            animation._fovCompensatoryDistance += _settings.Closer.Value / 100f;
        }
    }

    // Runs every frame. The game heads for a new sight at full speed at once, so this moves its goal there gradually instead.
    private static void AfterPlaceCamera(ProceduralWeaponAnimation __instance)
    {
        if (__instance != _animation)
        {
            return;
        }

        // The game straightens the shots again when a scope changes its zoom or it looks for the sights, also while you are aiming.
        if (__instance.ShotNeedsFovAdjustments)
        {
            Try(Align, __instance);
        }

        if (!_switching)
        {
            return;
        }

        try
        {
            var progress = (Time.time - _switchStart) / _switchTime;
            if (progress >= 1f || !__instance.IsAiming)
            {
                _switching = false;
                SetTurn(__instance, _turnTo);
                return;
            }

            if (!_measured)
            {
                _measured = true;
                _cameraOffset = _cameraFrom - __instance._vCameraTarget;
            }

            var eased = Geometry.Ease(progress);
            __instance._vCameraTarget += _cameraOffset * (1f - eased);
            SetTurn(__instance, Quaternion.Slerp(_turnFrom, _turnTo, eased));
        }
        catch (Exception e)
        {
            _switching = false;
            Report(e);
        }
    }

#if SPT5
    private static IFirearmAnimationDataRepresenter GetGun(ProceduralWeaponAnimation animation) => animation._firearmAnimationData;

    private static Quaternion GetTurn(ProceduralWeaponAnimation animation) => animation._targetScopeRotation;

    private static void SetTurn(ProceduralWeaponAnimation animation, Quaternion turn) => animation._targetScopeRotation = turn;
#else
    private static IFirearmAnimationDataRepresenter GetGun(ProceduralWeaponAnimation animation) => GunField(animation);

    private static Quaternion GetTurn(ProceduralWeaponAnimation animation) => TurnField(animation);

    private static void SetTurn(ProceduralWeaponAnimation animation, Quaternion turn) => TurnField(animation) = turn;
#endif

    private static void AfterAim(ProceduralWeaponAnimation __instance) => Try(Align, __instance);

    private static void AddSight(ProceduralWeaponAnimation animation)
    {
        // Only for your own gun, and a grenade launcher has its own way of aiming. A stationary weapon is told by the weapon itself: when you
        // let go of one, you hold your own gun again a moment before the game says you left it.
        var weapon = GetGun(animation)?.Weapon;
        if (!_settings.Enabled.Value)
        {
            _chosen = false;
            ChosenOn.Clear();
        }

        if (!_settings.Enabled.Value || !animation.FirstPersonPointOfView || animation.IsGrenadeLauncher || weapon == null || weapon.IsStationaryWeapon)
        {
            Forget(animation);
            return;
        }

        var hands = animation.HandsContainer;
        if (hands.Weapon == null || Muzzle(animation) == null)
        {
            Forget(animation);
            return;
        }

        _switching = false;
        if (_eye == null)
        {
            _eye = new GameObject("PointAimingEye").transform;
        }

        _eye.SetParent(hands.Weapon, false);
        _animation = animation;
        _sight = new SightNBone { Bone = _eye };
        Place();
        animation.ScopeAimTransforms.Add(_sight);
        if (animation.ScopeAimTransforms.Count == 1)
        {
            // A gun without any sight, which some custom ones are. The game had nothing to set the camera up with until now.
            animation.UpdateFarPlane();
            animation.FindCameraDepth();
            animation.UpdateCurrentScopeRotation();
        }
        else if (Choice.OnlyKey(_settings.Way.Value) && weapon.AimIndex.Value == IndexIn(animation) && !PointKey.InUse)
        {
            // Left on point aiming by the switch sight key. The aim button would keep going there.
            weapon.AimIndex.Value = 0;
        }

        ChooseAgain(animation, weapon);
    }

    // Goes back to point aiming after the game went to the first sight by itself.
    private static void ChooseAgain(ProceduralWeaponAnimation animation, Weapon weapon)
    {
        // A new raid starts without it.
        if (animation != _owner)
        {
            _owner = animation;
            _gun = null;
            _chosen = false;
            ChosenOn.Clear();
        }

        var sameGun = weapon.Id == _gun;
        _gun = weapon.Id;
        var borrowed = sameGun && PointKey.InUse;
        var chosen = _chosen;
        var point = IndexIn(animation);
        if (Choice.Keeps(chosen, ChosenOn.Contains(_gun), sameGun, borrowed, _settings.OnChange.Value, _settings.Way.Value) && weapon.AimIndex.Value != point)
        {
            PointKey.Select(weapon, point);
            // A weapon that is only just being taken out doesn't tell the animation about the new sight yet.
            animation.UpdateFarPlane();
            animation.FindCameraDepth();
            animation.UpdateCurrentScopeRotation();
        }

        SetChosen(borrowed ? chosen : weapon.AimIndex.Value == point);
    }

    /// <summary>Remembers whether you left your aim on point aiming. The key only borrows it, so that doesn't count.</summary>
    public static void SetChosen(bool chosen)
    {
        _chosen = chosen;
        if (_gun == null)
        {
            return;
        }

        if (chosen)
        {
            ChosenOn.Add(_gun);
        }
        else
        {
            ChosenOn.Remove(_gun);
        }
    }

    private static void Forget(ProceduralWeaponAnimation animation)
    {
        if (animation == _animation)
        {
            _animation = null;
            _sight = null;
            _switching = false;
            _wasSelected = false;
        }
    }

    // Puts the eye above the highest sight, so nothing on the weapon blocks the view.
    private static void Place()
    {
        var hands = _animation.HandsContainer;
        var barrel = hands.Weapon.InverseTransformPoint(Muzzle(_animation).position);
        var sights = _animation.ScopeAimTransforms;
        var tilt = _settings.Tilt.Value;
        var highest = 0f;
        var depth = 0f;
        for (var i = 0; i < sights.Count; i++)
        {
            var bone = sights[i].Bone;
            if (bone == null || bone == _eye)
            {
                continue;
            }

            var position = hands.Weapon.InverseTransformPoint(bone.position);
            depth = position.y;
            highest = Mathf.Max(highest, Geometry.HeightOnScreen(position.x - barrel.x, position.z - barrel.z, tilt));
        }

        var (x, z) = Geometry.Eye(Geometry.SightHeight(highest) + _settings.Height.Value / 100f, _settings.Side.Value / 100f, tilt);
        _eye.localPosition = new Vector3(barrel.x + x, depth, barrel.z + z);
        // The game expects a sight's back to face the target.
        _eye.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
        _sight.Rotation = Geometry.Turn(tilt);
        _sight.LeftStanceRotation = Geometry.Turn(tilt) + 10f;
    }

    // The eye isn't in line with the barrel, so shots are angled to meet the center of the screen, like a zeroed sight.
    private static void Align(ProceduralWeaponAnimation animation)
    {
        if (animation != _animation)
        {
            return;
        }

        if (IsPointAiming(animation))
        {
            var hands = animation.HandsContainer;
            var muzzle = Muzzle(animation);
            // Only in the weapon's own space. With a wide field of view the game squashes the arms and weapon along your view, and the weapon
            // still points off to the side when aiming starts, so an angle measured in the world would be bent and stay that way.
            var eye = _eye.localPosition - hands.Weapon.InverseTransformPoint(muzzle.position);
            var (x, y, z) = Geometry.Shot(eye.x, eye.y, eye.z, _settings.CenterDistance.Value);
            animation._shotDirection = Quaternion.Inverse(muzzle.rotation) * (hands.Weapon.rotation * new Vector3(x, y, z));
            animation.ShotNeedsFovAdjustments = false;
            _alignmentChanged = true;
        }
    }

    private static void Adjust()
    {
        if (_animation == null || _eye == null || _sight == null)
        {
            return;
        }

        Place();
        _switching = false;
        _animation.UpdateCurrentScopeRotation();
        _animation.FindCameraDepth();
        Align(_animation);
    }

    private static void FindSightsAgain()
    {
        var animation = GamePlayerOwner.MyPlayer?.ProceduralWeaponAnimation;
        // Without sights nothing with an aim is in hand. The next weapon picks the setting up by itself.
        if (animation != null && animation.ScopeAimTransforms.Count > 0)
        {
            animation.FindAimTransforms();
        }
    }

    // The muzzle the game shoots from. On guns with several barrels, that isn't always the one the camera uses.
    private static Transform Muzzle(ProceduralWeaponAnimation animation)
    {
        var muzzle = GetGun(animation)?.CurrentFireport?.Original;
        return muzzle != null ? muzzle : animation.HandsContainer.Fireport;
    }

    private static bool IsPointAiming(ProceduralWeaponAnimation animation) => animation != null && animation.IsAiming && IsSelected(animation);

    /// <summary>Where point aiming is in the weapon's list of sights, or -1 when it isn't there.</summary>
    public static int IndexIn(ProceduralWeaponAnimation animation)
    {
        if (animation == null || animation != _animation || _eye == null)
        {
            return -1;
        }

        // It is always added last.
        var last = animation.ScopeAimTransforms.Count - 1;
        return last >= 0 && animation.ScopeAimTransforms[last].Bone == _eye ? last : -1;
    }

    public static bool IsSelected(ProceduralWeaponAnimation animation) =>
        _eye != null && animation.ScopeAimTransforms.Count > 0 && animation.CurrentScope.Bone == _eye;

    public static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            Report(e);
        }
    }

    // Takes the weapon separately, so nothing has to be allocated for each call. The game also makes these for every bot.
    private static void Try(Action<ProceduralWeaponAnimation> action, ProceduralWeaponAnimation animation)
    {
        try
        {
            action(animation);
        }
        catch (Exception e)
        {
            Report(e);
        }
    }

    private static void Report(Exception e)
    {
        // Once is enough: the same problem would come back with every weapon.
        if (!_reported)
        {
            _reported = true;
            _log?.LogError("Point aiming ran into a problem: " + e);
        }
    }
}
