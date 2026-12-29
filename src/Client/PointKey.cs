using System;
using Comfort.Common;
using EFT;
using EFT.Animations;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.Settings;
using HarmonyLib;
using UnityEngine;
#if SPT5
using BepInEx.Unity.IL2CPP.Configuration;
#else
using BepInEx.Configuration;
#endif

namespace PointAiming;

/// <summary>The key that goes straight to point aiming.</summary>
internal static class PointKey
{
    // The game can pass a press on a moment later, so it is still kept from the game this long after letting go, in seconds.
    private const float LateCommand = 0.1f;

    // How long the game gets to start aiming, in seconds. It waits for a sprint to end, for example.
    private const float AimTimeout = 2f;

    private static readonly KeyPress Press = new KeyPress();
    private static Settings _settings;
    private static KeyCode[] _keys = Array.Empty<KeyCode>();
    private static bool _wasHeld;
    private static bool _shared;
    private static bool _ownsButton;
    private static int _frame = -1;
    private static float _ownedUntil;

    // The weapon the key started point aiming with, and the sight it goes back to. That is point aiming itself when the switch sight
    // key had left it there, so the aim button carries on from where you stopped.
    private static Weapon _weapon;
    private static int _sight;
    private static int _point;
    private static bool _fromSight;
    private static bool _aimed;
    private static float _startTime;

    /// <summary>Whether the key started the point aiming that is going on.</summary>
    public static bool InUse => _weapon != null;

    public static void Start(Harmony harmony, Settings settings)
    {
        _settings = settings;
        harmony.Patch(AccessTools.DeclaredMethod(typeof(InputManager), "Update", Type.EmptyTypes) ?? throw new MissingMethodException(nameof(InputManager), "Update"),
            postfix: new HarmonyMethod(typeof(PointKey), nameof(AfterInput)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(FirearmHandsInputTranslator), "TranslateCommand", new[] { typeof(ECommand) })
                ?? throw new MissingMethodException(nameof(FirearmHandsInputTranslator), "TranslateCommand"),
            new HarmonyMethod(typeof(PointKey), nameof(BeforeCommand)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Player.FirearmController), "ChangeAimingMode", Type.EmptyTypes)
                ?? throw new MissingMethodException(nameof(Player.FirearmController), "ChangeAimingMode"),
            new HarmonyMethod(typeof(PointKey), nameof(BeforeSwitchSight)));
        settings.Way.SettingChanged += (_, _) =>
        {
            // Only the key should reach point aiming from now on, so the aim button can't carry on there.
            if (Choice.OnlyKey(settings.Way.Value) && _sight == _point)
            {
                _sight = 0;
            }

            ReadKey();
        };
        settings.Key.SettingChanged += (_, _) => ReadKey();
        settings.KeyMode.SettingChanged += (_, _) => Forget();
        ReadKey();
    }

    private static void ReadKey()
    {
        KeyboardShortcut key = _settings.Key.Value;
        var keys = new System.Collections.Generic.List<KeyCode>();
        if (key.MainKey != KeyCode.None && _settings.Way.Value != PointWay.SwitchSight)
        {
            keys.Add(key.MainKey);
            keys.AddRange(key.Modifiers);
        }

        _keys = keys.ToArray();
        Forget();
    }

    // Counts the key as down, so it has to be let go once before it does anything.
    private static void Forget()
    {
        _wasHeld = true;
        Press.Cancel(true);
    }

    private static void AfterInput() => PointAim.Try(Update);

    // Keeps presses that belong to point aiming from the game, when its aim button is part of the key.
    private static bool BeforeCommand(ECommand command, ref InputNode.ETranslateResult __result)
    {
        if (!IsAimCommand(command))
        {
            return true;
        }

        if (_keys.Length == 0)
        {
            PrepareAim(command);
            return true;
        }

        // Commands come before the update of the same frame.
        PointAim.Try(Update);
        if (!_shared || (!_ownsButton && Time.unscaledTime >= _ownedUntil))
        {
            PrepareAim(command);
            return true;
        }

        // What the game itself always answers here.
        __result = InputNode.ETranslateResult.Ignore;
        return false;
    }

    private static void PrepareAim(ECommand command)
    {
        if (command != ECommand.EndAlternativeShooting)
        {
            PointAim.Try(LeavePoint);
        }
    }

    // Goes to the first sight just before the aim button starts aiming, if it shouldn't carry on with point aiming. Doing it any earlier
    // would also change what the game goes back to by itself, such as after stepping away from a wall.
    private static void LeavePoint()
    {
        var player = GamePlayerOwner.MyPlayer;
        if (_settings.Remember.Value || _weapon != null || player == null)
        {
            return;
        }

        var hands = GetHands(player);
        var animation = player.ProceduralWeaponAnimation;
        var point = PointAim.IndexIn(animation);
        if (hands != null && point > 0 && !animation.IsAiming && !hands.AimingInterruptedByOverlap && hands.Item.AimIndex.Value == point)
        {
            hands.ChangeAimingMode(0);
        }
    }

    // The game's key for the next sight.
    private static bool BeforeSwitchSight(Player.FirearmController __instance)
    {
        var goOn = true;
        PointAim.Try(() => goOn = !SkipPoint(__instance));
        return goOn;
    }

    // Goes from the last sight to the first one, when only the other key should reach point aiming.
    private static bool SkipPoint(Player.FirearmController hands)
    {
        var player = GamePlayerOwner.MyPlayer;
        if (!Choice.OnlyKey(_settings.Way.Value) || player == null || !Same(GetHands(player)?.Item, hands.Item))
        {
            return false;
        }

        // On a mount the game already skips everything that leans.
        var point = PointAim.IndexIn(player.ProceduralWeaponAnimation);
        if (point < 1 || hands.Item.AimIndex.Value != point - 1 || player.MovementContext.IsInMountedState)
        {
            return false;
        }

        // The same as the game does before it switches.
        if (point > 1 && !hands.Blindfire && !player.LeftHandController.InAction)
        {
            player.RemoveLeftHandItem(3f);
            hands.ChangeAimingMode(0);
        }

        return true;
    }

    private static bool IsAimCommand(ECommand command) =>
        command == ECommand.ToggleAlternativeShooting || command == ECommand.EndAlternativeShooting
#if SPT5
        || command == ECommand.PressAlternativeShooting
#endif
        ;

    private static void Update()
    {
        if (_frame == Time.frameCount || (_keys.Length == 0 && _weapon == null && !_ownsButton))
        {
            return;
        }

        _frame = Time.frameCount;
        // In a combination another key can be let go first. The button still belongs to the mod until it comes up too.
        if (_ownsButton && !Press.Owned && (_keys.Length == 0 || !Input.GetKey(_keys[0])))
        {
            _ownsButton = false;
            _ownedUntil = Time.unscaledTime + LateCommand;
        }

        var held = IsHeld();
        if (!held && !_wasHeld && _weapon == null)
        {
            return;
        }

        var pressed = held && !_wasHeld;
        _wasHeld = held;
        var player = GamePlayerOwner.MyPlayer;
        var hands = player == null ? null : GetHands(player);
        var animation = player == null ? null : player.ProceduralWeaponAnimation;
        Watch(hands, animation);

        // The cursor is only locked while you control your character, not in a menu.
        var point = PointAim.IndexIn(animation);
        if (hands == null || point < 0 || Cursor.lockState != CursorLockMode.Locked || player.MovementContext.IsInMountedState)
        {
            if (_weapon != null && hands != null && Press.Owned)
            {
                End(hands, animation);
            }

            Press.Cancel(held);
            return;
        }

        if (pressed)
        {
            _shared = IsAimButton();
        }

        var action = Press.Update(held, Time.unscaledTime, GetState(hands, animation), _shared, _settings.KeyMode.Value, _settings.HoldTime.Value,
            _settings.Way.Value == PointWay.KeyWhileAiming);
        _ownsButton |= Press.Owned;
        if (!Press.Owned && _ownsButton && !Input.GetKey(_keys[0]))
        {
            _ownsButton = false;
            _ownedUntil = Time.unscaledTime + LateCommand;
        }

        switch (action)
        {
            case KeyAction.Start:
                Begin(hands, animation, point);
                break;
            case KeyAction.End:
                End(hands, animation);
                break;
            case KeyAction.Aim:
                LeavePoint();
                Aim(hands);
                break;
            case KeyAction.StopAiming:
                StopAiming(hands);
                Restore(hands);
                break;
        }
    }

    /// <summary>Selects a sight, also on a weapon that is still being taken out.</summary>
    public static void Select(Weapon weapon, int sight)
    {
        var player = GamePlayerOwner.MyPlayer;
        var hands = player == null ? null : GetHands(player);
        if (hands != null && Same(hands.Item, weapon))
        {
            hands.ChangeAimingMode(sight);
        }

        if (weapon.AimIndex.Value != sight)
        {
            weapon.AimIndex.Value = sight;
        }
    }

    private static void Begin(Player.FirearmController hands, ProceduralWeaponAnimation animation, int point)
    {
        var current = hands.Item.AimIndex.Value;
        if (current != point)
        {
            hands.ChangeAimingMode(point);
            if (hands.Item.AimIndex.Value != point)
            {
                // The hands are busy with something the game doesn't let you aim during.
                return;
            }
        }

        PointAim.SetChosen(current == point);
        _weapon = hands.Item;
        _sight = current >= 0 && current <= point ? current : 0;
        _point = point;
        _fromSight = animation.IsAiming;
        _aimed = _fromSight;
        _startTime = Time.unscaledTime;
        if (!_fromSight)
        {
            Aim(hands);
        }
    }

    private static void Aim(Player.FirearmController hands)
    {
#if SPT5
        // Waits until the hands are ready, like the game's own aim button.
        hands.ClickAim();
#else
        hands.ToggleAim();
#endif
    }

    private static void End(Player.FirearmController hands, ProceduralWeaponAnimation animation)
    {
        // Without a weapon here, the key that switches sights went to point aiming, so there was a sight before it.
        var toSight = (_weapon == null || _fromSight) && animation != null && animation.ScopeAimTransforms.Count > 1;
        if (toSight)
        {
            UseSight(hands, animation);
            return;
        }

        StopAiming(hands);
        Restore(hands);
    }

    private static void UseSight(Player.FirearmController hands, ProceduralWeaponAnimation animation)
    {
        if (_weapon != null)
        {
            Restore(hands);
        }
        else if (animation.ScopeAimTransforms.Count > 1)
        {
            hands.ChangeAimingMode(0);
        }
    }

    private static void StopAiming(Player.FirearmController hands)
    {
#if SPT5
        hands.UnpressingAim();
#else
        hands.SetAim(false);
#endif
    }

    // Puts the sight back when point aiming ended some other way, such as by sprinting or changing weapons. Otherwise the game's aim
    // button would go to point aiming the next time.
    private static void Watch(Player.FirearmController hands, ProceduralWeaponAnimation animation)
    {
        if (_weapon == null)
        {
            return;
        }

        if (hands == null || !Same(hands.Item, _weapon) || animation == null)
        {
            Restore(hands);
            return;
        }

        if (!PointAim.IsSelected(animation))
        {
            // You switched to a sight yourself.
            _weapon = null;
        }
        else if (animation.IsAiming)
        {
            _aimed = true;
        }
        else if (hands.AimingInterruptedByOverlap)
        {
            // Too close to a wall. The game goes back to aiming by itself.
        }
        else if (_aimed)
        {
            Restore(hands);
        }
        else if (Time.unscaledTime - _startTime > AimTimeout)
        {
            StopAiming(hands);
            Restore(hands);
        }
    }

    private static void Restore(Player.FirearmController hands)
    {
        var weapon = _weapon;
        _weapon = null;
        if (weapon == null)
        {
            return;
        }

        if (hands != null && Same(hands.Item, weapon) && weapon.AimIndex.Value != _sight)
        {
            hands.ChangeAimingMode(_sight);
        }

        if (weapon.AimIndex.Value != _sight)
        {
            weapon.AimIndex.Value = _sight;
        }
    }

    private static AimState GetState(Player.FirearmController hands, ProceduralWeaponAnimation animation)
    {
        if (animation.IsAiming)
        {
            return PointAim.IsSelected(animation) ? AimState.Point : AimState.Sight;
        }

        return _weapon != null && (!_aimed || hands.AimingInterruptedByOverlap) ? AimState.Point : AimState.None;
    }

    private static bool IsHeld()
    {
        var keys = _keys;
        for (var i = 0; i < keys.Length; i++)
        {
            if (!Input.GetKey(keys[i]))
            {
                return false;
            }
        }

        return keys.Length > 0;
    }

    // Whether the last key of the combination is also what the game aims with.
    private static bool IsAimButton()
    {
        var bindings = Singleton<SettingsManager>.Instance?.Control?.Settings?.GetAllKeyBindings();
        if (bindings == null)
        {
            return _keys[0] == KeyCode.Mouse1;
        }

        for (var i = 0; i < bindings.Length; i++)
        {
            var binding = bindings[i];
            if (binding == null || binding.keyName != EGameKey.Aim || binding.variants == null)
            {
                continue;
            }

            for (var j = 0; j < binding.variants.Count; j++)
            {
                var codes = binding.variants[j]?.keyCode;
                if (codes != null && codes.Contains(_keys[0]))
                {
                    return true;
                }
            }
        }

        return false;
    }

#if SPT5
    private static Player.FirearmController GetHands(Player player) => player.HandsController?.TryCast<Player.FirearmController>();

    // The same item can come with a new wrapper each time.
    private static bool Same(Weapon a, Weapon b) => a != null && b != null && a.Pointer == b.Pointer;
#else
    private static Player.FirearmController GetHands(Player player) => player.HandsController as Player.FirearmController;

    private static bool Same(Weapon a, Weapon b) => ReferenceEquals(a, b);
#endif
}
