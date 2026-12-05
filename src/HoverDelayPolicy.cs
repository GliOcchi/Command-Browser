using System;

namespace CommandBrowser;

public sealed class HoverDelayPolicy
{
    private object target;
    private double started;
    public bool Allow(object next, double now, double delay)
    {
        if (next == null || !(delay > 0) || double.IsInfinity(delay)) { Reset(); return true; }
        if (!ReferenceEquals(target, next) || now < started) { target = next; started = now; }
        return now - started >= delay;
    }
    public void Reset() { target = null; started = 0; }
}
