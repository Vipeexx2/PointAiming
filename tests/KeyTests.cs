using PointAiming;

/// <summary>Plays key presses against a small copy of how the game aims, frame by frame.</summary>
internal static class KeyTests
{
    private const float Frame = 1f / 60f;
    private static int _failed;

    private sealed class Game
    {
        private readonly KeyPress _press = new();
        private readonly KeyMode _mode;
        private readonly bool _shared;
        // Whether the game aims for as long as the button is held, instead of switching with each press.
        private readonly bool _holdToAim;
        private readonly bool _onlyAiming;
        private float _time = 10f;
        private bool _down;
        private bool _fromSight;

        public AimState State;
        public List<AimState> Seen = new();

        public Game(KeyMode mode, bool shared, bool holdToAim = false, AimState start = AimState.None, bool onlyAiming = false)
        {
            (_mode, _shared, _holdToAim, State, _onlyAiming) = (mode, shared, holdToAim, start, onlyAiming);
            _fromSight = start == AimState.Point;
        }

        public Game Hold(float seconds) => Run(true, seconds);

        public Game Wait(float seconds) => Run(false, seconds);

        private Game Run(bool held, float seconds)
        {
            for (var t = 0f; t < seconds; t += Frame)
            {
                _time += Frame;
                var owned = _press.Owned;
                Apply(_press.Update(held, _time, State, _shared, _mode, 0.15f, _onlyAiming));
                if (_shared && held != _down && !owned && !_press.Owned)
                {
                    if (held) State = State == AimState.None ? AimState.Sight : AimState.None;
                    else if (_holdToAim) State = AimState.None;
                }

                _down = held;
                if (Seen.Count == 0 || Seen[^1] != State) Seen.Add(State);
            }

            return this;
        }

        private void Apply(KeyAction action)
        {
            switch (action)
            {
                case KeyAction.Start: _fromSight = State == AimState.Sight; State = AimState.Point; break;
                case KeyAction.End: State = _fromSight ? AimState.Sight : AimState.None; break;
                case KeyAction.Aim: State = AimState.Sight; break;
                case KeyAction.StopAiming: State = AimState.None; break;
            }
        }
    }

    private static void Check(string name, Game game, AimState expected, bool neverPoint = false)
    {
        if (game.State == expected && !(neverPoint && game.Seen.Contains(AimState.Point))) return;
        _failed++;
        Console.WriteLine($"FAILED {name}: {game.State} instead of {expected} (went through {string.Join(", ", game.Seen)})");
    }

    public static int Run()
    {
        const AimState none = AimState.None, sight = AimState.Sight, point = AimState.Point;
        const float tap = 0.1f, pause = 0.6f, quick = 0.1f;

        // A key of its own.
        Check("hold: starts at once", new Game(KeyMode.Hold, false).Hold(Frame), point);
        Check("hold: stops", new Game(KeyMode.Hold, false).Hold(1f).Wait(tap), none);
        Check("hold: a short press stops too", new Game(KeyMode.Hold, false).Hold(tap).Wait(tap), none);
        Check("hold: from a sight", new Game(KeyMode.Hold, false, start: sight).Hold(Frame), point);
        Check("hold: back to the sight", new Game(KeyMode.Hold, false, start: sight).Hold(1f).Wait(tap), sight);
        Check("click: starts and stays", new Game(KeyMode.Click, false).Hold(tap).Wait(pause), point);
        Check("click: long press stays", new Game(KeyMode.Click, false).Hold(1f).Wait(pause), point);
        Check("click: second one stops", new Game(KeyMode.Click, false).Hold(tap).Wait(pause).Hold(tap).Wait(pause), none);
        Check("click: back to the sight", new Game(KeyMode.Click, false, start: sight).Hold(tap).Wait(pause).Hold(tap).Wait(pause), sight);
        Check("double: one click does nothing", new Game(KeyMode.DoubleClick, false).Hold(tap).Wait(pause), none, true);
        Check("double: slow clicks do nothing", new Game(KeyMode.DoubleClick, false).Hold(tap).Wait(pause).Hold(tap).Wait(pause), none, true);
        Check("double: starts and stays", new Game(KeyMode.DoubleClick, false).Hold(tap).Wait(quick).Hold(tap).Wait(pause), point);
        Check("double: again stops", new Game(KeyMode.DoubleClick, false).Hold(tap).Wait(quick).Hold(tap).Wait(pause).Hold(tap).Wait(quick).Hold(tap).Wait(pause), none);
        Check("double: three clicks are one double", new Game(KeyMode.DoubleClick, false).Hold(tap).Wait(quick).Hold(tap).Wait(quick).Hold(tap).Wait(pause), point);

        // The button the game aims with, for both ways the game can use it.
        foreach (var holdToAim in new[] { false, true })
        {
            var how = holdToAim ? "aim button (hold to aim)" : "aim button (press to aim)";
            Game New(KeyMode mode, AimState start = none) => new(mode, true, holdToAim, start);
            Check($"{how}, hold: point aims", New(KeyMode.Hold).Hold(1f), point);
            Check($"{how}, hold: stops", New(KeyMode.Hold).Hold(1f).Wait(tap), none);
            Check($"{how}, hold: short press aims normally without leaning", New(KeyMode.Hold).Hold(tap).Wait(pause), sight, true);
            Check($"{how}, hold: very short press aims normally", New(KeyMode.Hold).Hold(Frame).Wait(pause), sight, true);
            Check($"{how}, hold: nothing moves before it counts as held", New(KeyMode.Hold).Hold(tap), none, true);
            var straight = New(KeyMode.Hold).Hold(1f);
            if (straight.Seen.Contains(sight))
            {
                _failed++;
                Console.WriteLine($"FAILED {how}, hold: goes past the sight on the way");
            }

            Check($"{how}, hold: next short press stops", New(KeyMode.Hold).Hold(tap).Wait(pause).Hold(tap).Wait(pause), none);
            Check($"{how}, hold: holding while aiming point aims", New(KeyMode.Hold, sight).Hold(1f), point);
            Check($"{how}, hold: then back to the sight", New(KeyMode.Hold, sight).Hold(1f).Wait(tap), sight);
            Check($"{how}, hold: short press while aiming doesn't point aim", New(KeyMode.Hold, sight).Hold(tap).Wait(pause), none, true);
            Check($"{how}, hold: short press ends point aiming from the sight key", New(KeyMode.Hold, point).Hold(tap).Wait(pause), none);
            Check($"{how}, click: starts and stays", New(KeyMode.Click).Hold(tap).Wait(pause), point);
            Check($"{how}, click: second one stops", New(KeyMode.Click).Hold(tap).Wait(pause).Hold(tap).Wait(pause), none);
            Check($"{how}, double: one press aims normally", New(KeyMode.DoubleClick).Hold(pause), sight, true);
            Check($"{how}, double: starts and stays", New(KeyMode.DoubleClick).Hold(tap).Wait(quick).Hold(tap).Wait(pause), point);
            Check($"{how}, double: one press stops it", New(KeyMode.DoubleClick).Hold(tap).Wait(quick).Hold(tap).Wait(pause).Hold(tap).Wait(pause), none);
            Check($"{how}, double: again stops it", New(KeyMode.DoubleClick).Hold(tap).Wait(quick).Hold(tap).Wait(pause).Hold(tap).Wait(quick).Hold(tap).Wait(pause), none);
        }

        // Only while already aiming.
        Game Only(KeyMode mode, bool shared, AimState start) => new(mode, shared, start: start, onlyAiming: true);
        foreach (var mode in new[] { KeyMode.Hold, KeyMode.Click, KeyMode.DoubleClick })
        {
            Check($"only aiming, {mode}: nothing without aiming", Only(mode, false, none).Hold(tap).Wait(quick).Hold(tap).Wait(quick).Hold(1f), none, true);
            Check($"only aiming, {mode}: aim button aims normally", Only(mode, true, none).Hold(1f), sight, true);
            Check($"only aiming, {mode}: hold-to-aim button aims and stops normally", new Game(mode, true, true, onlyAiming: true).Hold(1f).Wait(tap), none, true);
        }

        Check("only aiming, hold: point aims", Only(KeyMode.Hold, false, sight).Hold(1f), point);
        Check("only aiming, hold: back to the sight", Only(KeyMode.Hold, false, sight).Hold(1f).Wait(tap), sight);
        Check("only aiming, click: point aims", Only(KeyMode.Click, false, sight).Hold(tap).Wait(pause), point);
        Check("only aiming, click: back to the sight", Only(KeyMode.Click, false, sight).Hold(tap).Wait(pause).Hold(tap).Wait(pause), sight);
        Check("only aiming, double: point aims", Only(KeyMode.DoubleClick, false, sight).Hold(tap).Wait(quick).Hold(tap).Wait(pause), point);
        Check("only aiming, aim button, hold: point aims", Only(KeyMode.Hold, true, sight).Hold(1f), point);
        Check("only aiming, aim button, hold: short press stops", Only(KeyMode.Hold, true, sight).Hold(tap).Wait(pause), none, true);
        Check("only aiming, aim button, click: point aims", Only(KeyMode.Click, true, sight).Hold(tap).Wait(pause), point);
        Check("only aiming, aim button, click: next one stops", Only(KeyMode.Click, true, sight).Hold(tap).Wait(pause).Hold(tap).Wait(pause), none);
        Check("only aiming, aim button, double: point aims", Only(KeyMode.DoubleClick, true, sight).Hold(tap).Wait(quick).Hold(tap).Wait(pause), point);

        // After a menu, a key that is still down waits for a new press.
        var press = new KeyPress();
        press.Update(true, 1f, none, false, KeyMode.Hold, 0.15f);
        press.Cancel(true);
        if (press.Update(true, 2f, none, false, KeyMode.Hold, 0.15f) != KeyAction.None || press.Update(false, 3f, point, false, KeyMode.Hold, 0.15f) != KeyAction.None
            || press.Update(true, 4f, none, false, KeyMode.Hold, 0.15f) != KeyAction.Start)
        {
            _failed++;
            Console.WriteLine("FAILED key held through a menu");
        }

        void Keeps(string name, bool actual, bool expected)
        {
            if (actual != expected)
            {
                _failed++;
                Console.WriteLine($"FAILED keeps point aiming, {name}: {actual}");
            }
        }

        const WeaponChange shared = WeaponChange.Shared, each = WeaponChange.Each, toSight = WeaponChange.Sight;
        Keeps("shared, other weapon", Choice.Keeps(true, false, false, false, shared, PointWay.Both), true);
        Keeps("shared, left on a sight elsewhere", Choice.Keeps(false, true, false, false, shared, PointWay.Both), false);
        Keeps("each, back to a weapon left point aiming", Choice.Keeps(false, true, false, false, each, PointWay.Both), true);
        Keeps("each, back to a weapon left on a sight", Choice.Keeps(true, false, false, false, each, PointWay.Both), false);
        Keeps("each, same weapon after healing", Choice.Keeps(true, true, true, false, each, PointWay.Both), true);
        Keeps("to a sight, other weapon", Choice.Keeps(true, true, false, false, toSight, PointWay.Both), false);
        Keeps("to a sight, same weapon after healing", Choice.Keeps(true, true, true, false, toSight, PointWay.Both), true);
        Keeps("only the key", Choice.Keeps(true, true, false, false, shared, PointWay.Key), false);
        Keeps("only the key, while aiming", Choice.Keeps(true, true, false, false, shared, PointWay.KeyWhileAiming), false);
        Keeps("key held while parts change", Choice.Keeps(false, false, true, true, each, PointWay.Key), true);

        return _failed;
    }
}
