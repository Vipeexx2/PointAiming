using System.ComponentModel;

namespace PointAiming;

/// <summary>What has to be done with the key. The names in the descriptions are the ones the F12 menu shows.</summary>
public enum KeyMode
{
    Hold,
    Click,
    [Description("Double click")]
    DoubleClick
}

/// <summary>Which keys go to point aiming.</summary>
public enum PointWay
{
    Both,
    [Description("Only the key set below")]
    Key,
    [Description("Only the switch sight key")]
    SwitchSight
}

/// <summary>What happens to point aiming when you take out another weapon.</summary>
public enum WeaponChange
{
    [Description("Same for all weapons")]
    Shared,
    [Description("Each weapon remembers its own")]
    Each,
    [Description("Start on a sight")]
    Sight
}

public enum AimState
{
    None,
    Sight,
    Point
}

public enum KeyAction
{
    None,
    /// <summary>Go to point aiming, from a sight or from not aiming.</summary>
    Start,
    /// <summary>Go back to whatever it was before.</summary>
    End,
    /// <summary>Aim the way the game's own aim button does.</summary>
    Aim,
    StopAiming
}

public static class Choice
{
    /// <summary>Whether point aiming should be selected again after the game has looked for a weapon's sights.</summary>
    /// <param name="chosen">Whether you left your aim on point aiming, and not just with the key.</param>
    /// <param name="chosenHere">Whether you left it there the last time you had this weapon out.</param>
    /// <param name="sameWeapon">Whether it is the weapon you last had out, such as after healing or changing its parts.</param>
    /// <param name="borrowed">Whether the key is point aiming with this weapon right now.</param>
    public static bool Keeps(bool chosen, bool chosenHere, bool sameWeapon, bool borrowed, WeaponChange change, PointWay way) =>
        borrowed || (way != PointWay.Key && (change == WeaponChange.Each ? chosenHere : chosen && (sameWeapon || change == WeaponChange.Shared)));
}

/// <summary>
/// Turns presses of the key into what should happen. When the game's own aim button is part of the key, a short press has to keep
/// doing what it does in the game, so that press is then handled here too.
/// </summary>
public sealed class KeyPress
{
    /// <summary>The longest time between the two presses of a double click, in seconds.</summary>
    public const float DoubleTime = 0.35f;

    private bool _held;
    private bool _started;
    private bool _waiting;
    private bool _wasPoint;
    private bool _hadFirst;
    private float _pressTime;

    /// <summary>Whether the current press belongs to the mod, so the game shouldn't react to it.</summary>
    public bool Owned { get; private set; }

    /// <param name="shared">Whether the game's own aim button is the same key.</param>
    /// <param name="holdTime">How long a shared key has to be down to count as held, in seconds.</param>
    public KeyAction Update(bool held, float time, AimState state, bool shared, KeyMode mode, float holdTime)
    {
        var action = KeyAction.None;
        if (held && !_held)
        {
            action = Press(time, state, shared, mode);
        }
        else if (!held && _held)
        {
            action = Release(state);
        }
        else if (held && _waiting && state != AimState.Point && time - _pressTime >= holdTime)
        {
            _waiting = false;
            _started = true;
            action = KeyAction.Start;
        }

        _held = held;
        return action;
    }

    /// <summary>Forgets the current press. A key that is still down does nothing until it is pressed again.</summary>
    public void Cancel(bool held)
    {
        _held = held;
        _started = false;
        _waiting = false;
        _hadFirst = false;
        Owned = false;
    }

    private KeyAction Press(float time, AimState state, bool shared, KeyMode mode)
    {
        var second = _hadFirst && time - _pressTime <= DoubleTime;
        _pressTime = time;
        _started = false;
        _waiting = false;
        switch (mode)
        {
            case KeyMode.Hold:
                Owned = true;
                if (shared)
                {
                    // Nothing moves until it's clear whether this is a short press. Otherwise the weapon would start to lean and then
                    // swing back to the sight.
                    _waiting = true;
                    return KeyAction.None;
                }

                if (state == AimState.Point)
                {
                    return KeyAction.None;
                }

                _started = true;
                return KeyAction.Start;

            case KeyMode.Click:
                Owned = true;
                return state == AimState.Point ? KeyAction.End : KeyAction.Start;

            default:
                if (!second)
                {
                    // Goes to the game as usual.
                    _hadFirst = true;
                    _wasPoint = state == AimState.Point;
                    Owned = false;
                    return KeyAction.None;
                }

                _hadFirst = false;
                Owned = true;
                if (!_wasPoint)
                {
                    return state == AimState.Point ? KeyAction.None : KeyAction.Start;
                }

                // The first press may already have stopped it, when it is also the game's aim button.
                return state == AimState.Point ? KeyAction.End : KeyAction.None;
        }
    }

    private KeyAction Release(AimState state)
    {
        var started = _started;
        var waiting = _waiting;
        _started = false;
        _waiting = false;
        Owned = false;
        if (waiting)
        {
            return state == AimState.None ? KeyAction.Aim : KeyAction.StopAiming;
        }

        return started && state == AimState.Point ? KeyAction.End : KeyAction.None;
    }
}
