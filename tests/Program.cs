// Replays what the game does with a sight (turn the weapon around Y, put the camera on the sight) and checks where things end up on screen.
using System.Numerics;
using PointAiming;

var failed = 0;
void Check(string name, float actual, float expected)
{
    if (MathF.Abs(actual - expected) < 0.0005f) return;
    failed++;
    Console.WriteLine($"FAILED {name}: {actual} instead of {expected}");
}

foreach (var tilt in new[] { -60f, -20f, 0f, 30f, 60f })
{
    var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Geometry.Turn(tilt) * MathF.PI / 180);
    var forward = -Vector3.UnitY;
    var screenUp = Vector3.UnitZ;
    var screenRight = Vector3.Cross(screenUp, forward);

    var top = Vector3.Transform(Vector3.UnitZ, turn);
    Check($"top leans left (tilt {tilt})", Vector3.Dot(top, screenRight), -MathF.Sin(tilt * MathF.PI / 180));
    Check($"barrel still points forward (tilt {tilt})", Vector3.Dot(Vector3.Transform(forward, turn), forward), 1f);

    var (x, z) = Geometry.Eye(0.10f, 0.015f, tilt);
    var barrelFromEye = -Vector3.Transform(new Vector3(x, 0, z), turn);
    Check($"weapon to the right (tilt {tilt})", Vector3.Dot(barrelFromEye, screenRight), 0.015f);
    Check($"weapon below (tilt {tilt})", Vector3.Dot(barrelFromEye, screenUp), -0.10f);

    var sight = new Vector3(0.012f, 0, 0.07f);
    Check($"sight height (tilt {tilt})", Geometry.HeightOnScreen(sight.X, sight.Z, tilt), Vector3.Dot(Vector3.Transform(sight, turn), screenUp));
}

Check("sight below the barrel", Geometry.SightHeight(-0.03f), 0.04f);
Check("ordinary sight", Geometry.SightHeight(0.07f), 0.07f);
Check("sight far off the gun", Geometry.SightHeight(1.5f), 0.2f);
Check("switch starts where it was", Geometry.Ease(0f), 0f);
Check("switch is halfway", Geometry.Ease(0.5f), 0.5f);
Check("switch ends in place", Geometry.Ease(1f), 1f);
Check("switch starts without a jolt", Geometry.Ease(0.01f), 0f);
Check("switch ends without a jolt", Geometry.Ease(0.99f), 1f);

Check("average rifle", Geometry.SwitchTime(0.05f, 1f, 1f), 0.05f);
Check("no effect", Geometry.SwitchTime(0.05f, 0.5f, 0f), 0.05f);
Check("switched off", Geometry.SwitchTime(0f, 0.5f, 1f), 0f);
Check("unknown speed", Geometry.SwitchTime(0.05f, 0f, 1f), 0.05f);
Check("never endless", Geometry.SwitchTime(1.5f, 0.4f, 2f), 1.5f);
foreach (var (name, aimTime) in new[] { ("pistol", 0.41f), ("SMG", 0.63f), ("rifle", 0.97f), ("heavy rifle", 1.22f), ("DMR", 1.48f), ("sniper", 1.78f), ("machine gun", 1.94f) })
    Console.WriteLine($"{name}: {Geometry.SwitchTime(0.05f, 1f / aimTime, 1f):0.000} s");

// A wide field of view squashes everything along the view, here the Y axis. Aiming starts with the weapon still at the hip, pointing
// somewhere else, so where the shots go mustn't depend on either.
{
    var eye = new Vector3(0.06f, 0.5f, 0.08f);
    var (sx, sy, sz) = Geometry.Shot(eye.X, eye.Y, eye.Z, 25f);
    var shot = new Vector3(sx, sy, sz);
    var hit = shot * ((eye.Y - 25f) / shot.Y);
    Check("shot meets the center sideways", hit.X, eye.X);
    Check("shot meets the center in height", hit.Z, eye.Z);
    Check("shot has length 1", shot.Length(), 1f);

    // What 1.3.0 did: through the world and back, with the weapon at the hip.
    foreach (var (squash, hip) in new[] { (1f, 10f), (0.65f, 0f), (0.65f, 3f), (0.65f, 10f) })
    {
        var pose = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, hip * MathF.PI / 180);
        var world = Vector3.Transform(eye - 25f * Vector3.UnitY, pose) * new Vector3(1f, squash, 1f);
        var old = Vector3.Normalize(Vector3.Transform(world, Quaternion.Inverse(pose)));
        var off = MathF.Acos(MathF.Min(1f, Vector3.Dot(old, shot))) * 180 / MathF.PI;
        Console.WriteLine($"1.3.0, squash {squash}, weapon {hip} degrees off: {off:0.00} degrees wrong, {25f * MathF.Tan(off * MathF.PI / 180) * 100:0} cm at 25 m");
    }
}

failed += KeyTests.Run();

Console.WriteLine(failed == 0 ? "All checks passed" : $"{failed} checks failed");
return failed;
