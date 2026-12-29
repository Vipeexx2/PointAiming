using System;

namespace PointAiming;

/// <summary>
/// Where the eye goes while point aiming, in the weapon's own space: the barrel points along -Y, X is to the right and Z is up.
/// Plain numbers only, so it can be tested without the game.
/// </summary>
public static class Geometry
{
    /// <summary>
    /// The angle to give the game for a weapon whose top leans to the left by this many degrees.
    /// The game turns the weapon around its Y axis by this angle.
    /// </summary>
    public static float Turn(float tiltLeft) => -tiltLeft;

    /// <summary>Starts and ends gently. Takes and returns 0 to 1.</summary>
    public static float Ease(float progress) => progress * progress * (3f - 2f * progress);

    /// <summary>
    /// The switch time for a weapon. The game works out its aiming speed from ergonomics and weight: about 2.4 for a light pistol,
    /// 1 for an average rifle and 0.5 for a machine gun. The effect makes that difference stronger, or 0 to ignore it.
    /// </summary>
    public static float SwitchTime(float average, float aimingSpeed, float effect) =>
        aimingSpeed > 0f ? (float)Math.Min(1.5, average * Math.Pow(aimingSpeed, -2.5 * effect)) : average;

    /// <summary>How far a point is above the barrel on screen, once the weapon is tilted. x and z are measured from the barrel.</summary>
    public static float HeightOnScreen(float x, float z, float tiltLeft)
    {
        var angle = Turn(tiltLeft) * Math.PI / 180;
        return (float)(-x * Math.Sin(angle) + z * Math.Cos(angle));
    }

    /// <summary>
    /// Keeps the sight height within what real guns have, in meters. Custom guns can have a sight below the barrel or far off the gun,
    /// and the eye shouldn't follow it there.
    /// </summary>
    public static float SightHeight(float highest) => Math.Min(Math.Max(highest, 0.04f), 0.2f);

    /// <summary>
    /// The eye's position measured from the barrel. The eye ends up this far above the barrel and to the left of it on screen,
    /// so the weapon sits below and to the right.
    /// </summary>
    public static (float X, float Z) Eye(float above, float left, float tiltLeft)
    {
        var angle = Turn(tiltLeft) * Math.PI / 180;
        return ((float)(-left * Math.Cos(angle) - above * Math.Sin(angle)), (float)(-left * Math.Sin(angle) + above * Math.Cos(angle)));
    }

    /// <summary>
    /// Which way a shot has to go to meet the line of sight at this distance from the eye. The eye is measured from the muzzle, and the
    /// line of sight runs along the barrel.
    /// </summary>
    public static (float X, float Y, float Z) Shot(float eyeX, float eyeY, float eyeZ, float distance)
    {
        var forward = eyeY - distance;
        var length = (float)Math.Sqrt(eyeX * eyeX + forward * forward + eyeZ * eyeZ);
        return (eyeX / length, forward / length, eyeZ / length);
    }
}
