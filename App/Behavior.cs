using System;
using System.Windows;

namespace GhostDesktop;

internal enum Act { Idle, Hello, Pet, Snack, Boo, Held, Sleep }
internal enum Mode { Walk, Follow, Stay }

internal readonly record struct Stage(Rect Area, double Scale, Rect? Ledge)
{
    internal double Ground => Area.Bottom - 3 * Scale;
    internal double Left => Area.Left + 70 * Scale;
    internal double Right => Math.Max(Left, Area.Right - 70 * Scale);
    internal Point Inside(Point p) => new(
        Math.Clamp(p.X, Left, Right),
        Math.Clamp(p.Y, Math.Min(Ground, Area.Top + 132 * Scale), Ground));

    // Only the visible part of a regular window, with room for both hands.
    internal static Rect? Perch(Rect area, Rect frame, double scale)
    {
        double left = Math.Max(area.Left, frame.Left) + 70 * scale;
        double right = Math.Min(area.Right, frame.Right) - 70 * scale;
        if (frame.Top < area.Top + 135 * scale || frame.Top > area.Bottom - 45 * scale ||
            right < left + 35 * scale || frame.Height < 70 * scale) return null;
        return new Rect(left, frame.Top, right - left, 0);
    }
}

internal readonly record struct Pose(double Time, Act Action, double Age, Vector Gaze,
    double Lean, bool Blink, bool Moving, bool Playing);

/// <summary>Position is the point on the surface directly below Boo, in desktop pixels.</summary>
internal sealed class Behavior
{
    private readonly Random random;
    private double time, until, started, blinkAt = 2.8, nextTrip, nextJoke, nextMove;
    private double? destination;
    private double lean, pauseUntil;
    private Vector gaze;
    private bool perch, resting, manualSleep, overrideIdle;
    private int followSide = -1;
    private Act action;
    internal Point Position { get; private set; }
    internal Mode Mode { get; private set; }
    internal bool Sleeping => action == Act.Sleep;
    internal bool Held => action == Act.Held;
    internal bool Windows { get; set; } = true;
    internal Pose Pose => new(time, action, time - started, gaze, lean,
        time >= blinkAt && time <= blinkAt + 0.13, Math.Abs(lean) > 0.13, Mode == Mode.Follow);

    internal Behavior(Stage stage, int? seed = null)
    {
        random = seed is { } s ? new Random(s) : new Random();
        Recall(stage);
    }

    private double Range(double min, double max) => min + random.NextDouble() * (max - min);

    internal void Recall(Stage stage)
    {
        Position = stage.Inside(new Point(stage.Area.Right - 190 * stage.Scale, stage.Ground));
        Mode = Mode.Walk;
        ResetRoute();
        nextJoke = time + Range(24, 45);
        Show(Act.Hello, 3.2);
    }

    private void ResetRoute()
    {
        destination = null;
        perch = resting = false;
        nextMove = time + Range(3, 5);
        nextTrip = time + Range(9, 16);
    }

    private void Show(Act act, double duration)
    {
        action = act;
        started = time;
        until = time + duration;
    }

    internal void SetMode(Mode mode)
    {
        Mode = mode;
        pauseUntil = time;
        ResetRoute();
        if (Sleeping || Held) Wake();
        if (mode == Mode.Follow) Show(Act.Hello, 1.6);
    }

    internal void Nap(bool manual = true)
    {
        if (Mode == Mode.Follow) Mode = Mode.Walk;
        manualSleep = manual;
        ResetRoute();
        Show(Act.Sleep, double.PositiveInfinity);
    }

    internal void Wake()
    {
        overrideIdle = true;
        Show(Act.Hello, 1.8);
    }

    internal void Pat()
    {
        if (Sleeping) { Wake(); return; }
        if (Mode == Mode.Follow) SetMode(Mode.Walk);
        Show(Act.Pet, 2.1);
    }

    internal void Snack() => Show(Act.Snack, 2.8);
    internal void Surprise() => Show(Act.Boo, 2.0);

    internal void Grab()
    {
        if (Mode == Mode.Follow) Mode = Mode.Walk;
        ResetRoute();
        Show(Act.Held, double.PositiveInfinity);
    }

    internal void Drag(Point point, Stage stage)
    {
        lean = Math.Clamp((point.X - Position.X) / (20 * stage.Scale), -1, 1);
        Position = stage.Inside(point);
    }

    internal void Drop(Stage stage)
    {
        if (!Held) return;
        ResetRoute();
        resting = true;
        if (Mode == Mode.Walk && Windows && stage.Ledge is Rect ledge &&
            Math.Abs(Position.Y - ledge.Top) < 38 * stage.Scale &&
            Position.X >= ledge.Left && Position.X <= ledge.Right)
        {
            perch = true;
            resting = false;
            Position = new Point(Position.X, ledge.Top);
        }
        nextTrip = time + (perch ? 16 : 8);
        Show(Act.Hello, 1.5);
    }

    internal void Tick(double dt, Stage stage, Point cursor, double idleSeconds)
    {
        time += dt;
        if (time > blinkAt + 0.13) blinkAt = time + Range(2, 5.3);
        if (time >= until) Show(Act.Idle, double.PositiveInfinity);
        if (idleSeconds < 2) overrideIdle = false;
        if (Sleeping && !manualSleep && idleSeconds < 2) Wake();
        if (!overrideIdle && idleSeconds >= 120 && action == Act.Idle) Nap(false);
        if (Held) return;

        double scale = stage.Scale;
        Position = stage.Inside(Position);
        Vector toMouse = cursor - (Position - new Vector(0, 60 * scale));
        Vector look = toMouse / Math.Max(toMouse.Length, 90 * scale);
        gaze += (look - gaze) * Math.Min(1, dt * 10);
        Point previous = Position;

        if (Mode == Mode.Follow && action != Act.Snack)
        {
            // Give the user a chance to click the moving target.
            if (toMouse.Length < 54 * scale) pauseUntil = time + .65;
            if (cursor.X < stage.Left + 72 * scale) followSide = 1;
            if (cursor.X > stage.Right - 72 * scale) followSide = -1;
            Point goal = stage.Inside(cursor + new Vector(followSide * 82, 70) * scale);
            Vector d = goal - Position;
            if (time >= pauseUntil)
                Position += d * Math.Min(1, Math.Min(5.5 * dt, 690 * scale * dt / Math.Max(1, d.Length)));
        }
        else if (Mode == Mode.Walk && (action == Act.Idle || (Sleeping && !manualSleep)))
        {
            // Pause when the user reaches for Boo.
            if (toMouse.Length > 90 * scale || Sleeping) Wander(dt, stage);
        }
        double speed = (Position.X - previous.X) / (Math.Max(0.001, dt) * scale);
        lean += (Math.Clamp(speed / 95, -1, 1) - lean) * Math.Min(1, dt * 8);
    }

    private void Wander(double dt, Stage stage)
    {
        if (resting && time < nextTrip) return;
        if (resting) { resting = false; nextTrip = time + 10; }
        if (perch && (!Windows || stage.Ledge == null)) ResetRoute();
        if (!Sleeping && time >= nextTrip)
        {
            perch = !perch && Windows && stage.Ledge != null;
            nextTrip = time + Range(12, 21);
            destination = null;
            nextMove = time;
        }
        Rect? ledge = perch ? stage.Ledge : null;
        double y = ledge?.Top ?? stage.Ground;
        double left = ledge?.Left ?? stage.Left, right = ledge?.Right ?? stage.Right;
        double scale = stage.Scale;
        bool inFlight = Math.Abs(y - Position.Y) > 2 * scale;
        if (!inFlight && !Sleeping && time > nextJoke)
        {
            nextJoke = time + Range(40, 85);
            Surprise();
            return;
        }
        if (!Sleeping && time >= nextMove && destination == null)
        {
            double length = Range(100, 265) * scale;
            double direction = Position.X < left + length ? 1 :
                Position.X > right - length ? -1 : (random.Next(2) == 1 ? 1 : -1);
            destination = Math.Clamp(Position.X + length * direction, left, right);
        }

        Point goal = new(Math.Clamp(destination ?? Position.X, left, right), y);
        Vector delta = goal - Position;
        double speed = inFlight || Position.X < left || Position.X > right ? 330 : 62;
        double step = speed * dt * scale;
        if (delta.Length <= step)
        {
            Position = goal;
            if (destination.HasValue) nextMove = time + Range(3.5, 9.5);
            destination = null;
        }
        else Position += delta * (step / delta.Length);
    }
}
