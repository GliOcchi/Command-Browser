namespace CommandBrowser;

public static class InputPolicy
{
    // A visible menu alone must never freeze gameplay. A stale/hidden browser
    // cannot own input, even when an old InputField still reports focus.
    public static bool Captures(bool nativeVisible, bool tickIsRecent, bool editing, bool clickingToolbar)
        => nativeVisible && tickIsRecent && (editing || clickingToolbar);
}

// Independent from gameplay capture: modifiers must not trigger LookingGlass's
// any-key menu closer, including the first frames after an Alt+Tab focus change.
public sealed class MenuCloseGuard
{
    private int ignoreThrough = -1;
    public void FocusChanged(int frame) => ignoreThrough = frame + 2;

    public bool Suppress(bool focused, bool altHeld, bool altReleased, int frame)
    {
        if (!focused || altHeld || altReleased)
        {
            ignoreThrough = frame + 2;
            return true;
        }
        return frame <= ignoreThrough;
    }
}
