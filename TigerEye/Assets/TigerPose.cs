namespace TigerEye;

/// <summary>Three sections meet at a neutral pose with zero velocity. Fit whole cycles to the available time.</summary>
internal readonly record struct TigerPose(double X, double Y, double Lid, double Glow)
{
    internal const double Edge = .7;

    /// <summary>One breath per gaze cycle. Offsets and their velocities vanish at the loop boundary.</summary>
    internal static (double Breath, double Nod, double Tail, double Ear) Body(double seconds, double duration)
    {
        if (duration < 3 || seconds <= Edge || seconds >= duration - Edge) return default;
        double phase = (seconds - Edge) * Cycles(duration) / (duration - 2 * Edge);
        phase -= Math.Floor(phase);
        static double Pulse(double u) => u <= 0 || u >= 1 ? 0 : .5 - .5 * Math.Cos(2 * Math.PI * u);
        // A shorter inhalation, then a slower release. The neck follows the shoulders slightly later.
        return (Pulse(phase + .055 * Math.Sin(Math.PI * phase)), Pulse((phase - .045) / .955),
            Pulse(phase) * Math.Sin(2 * Math.PI * phase), Pulse((phase - .62) / .115));
    }

    internal static int Cycles(double duration) => Math.Max(1, (int)Math.Round((duration - Edge * 2) / 5.6));

    internal static TigerPose At(Exercise exercise, double seconds, double duration)
    {
        if (seconds <= 0 || seconds >= duration || duration < 3 || exercise.IsStill())
            return default;

        static double Ease(double t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }

        // Soft glint on arrival, a slow blink on departure.
        if (seconds < Edge)
        {
            double u = seconds / Edge;
            return new(0, 0, 0, Ease(u * 2) * Ease((1 - u) * 2));
        }
        if (seconds >= duration - Edge)
        {
            double u = (duration - seconds) / Edge;
            return new(0, 0, Ease(u * 2.4) * Ease((1 - u) * 2.4), 0);
        }

        double period = (duration - Edge * 2) / Cycles(duration);
        double t = (seconds - Edge) / period;
        t -= Math.Floor(t);
        if (t <= .02 || t >= .98) return default;
        double sweep = -Ease((t - .04) / .16) + 2 * Ease((t - .35) / .26) - Ease((t - .76) / .18);
        double angle = 2 * Math.PI * Ease((t - .15) / .7);
        double radius = Ease((t - .02) / .13) * Ease((.98 - t) / .13);
        double Blink(double start) => Ease((t - start) * period / .14) * Ease((start - t) * period / .19 + 2);
        return exercise switch
        {
            Exercise.Vertical => new(0, sweep * 9, 0, 0),
            Exercise.Circle => new(-15 * radius * Math.Cos(angle), -9 * radius * Math.Sin(angle), 0, 0),
            Exercise.Blink => new(0, 0, Blink(.23) + Blink(.68), 0),
            Exercise.CloseEyes => new(0, 0, Ease((t - .15) / .11) * Ease((.85 - t) / .11), 0),
            _ => new(sweep * 16, 0, 0, 0)
        };
    }
}
