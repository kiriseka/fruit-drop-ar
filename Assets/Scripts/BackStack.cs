using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the back key closes: every screen that opens over another one adds how to close it and takes it off again when
/// it has closed, so back always closes the one on top first.
/// </summary>
public static class BackStack
{
    static readonly List<Action> s_Closers = new List<Action>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        // The list would otherwise outlive a Play mode that starts without reloading the scripts.
        s_Closers.Clear();
    }

    /// <summary>
    /// Number of screens that back would close, one after another.
    /// </summary>
    public static int count => s_Closers.Count;

    public static void Opened(Action close)
    {
        s_Closers.Remove(close);
        s_Closers.Add(close);
    }

    public static void Closed(Action close)
    {
        s_Closers.Remove(close);
    }

    /// <summary>
    /// Closes the screen on top. False when there is none.
    /// </summary>
    public static bool CloseTop()
    {
        if (s_Closers.Count == 0)
            return false;

        s_Closers[s_Closers.Count - 1]();
        return true;
    }
}
