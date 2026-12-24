using System;
using UnityEngine;

public static class PauseManager
{
    private static int pauseCount = 0;

    public static event Action<bool> OnPauseStateChanged;
    public static bool IsPaused => pauseCount > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        pauseCount = 0;
        OnPauseStateChanged = null;
        Time.timeScale = 1;
    }

    public static void RequestPause()
    {
        bool wasPaused = IsPaused;
        pauseCount++;
        Time.timeScale = 0;
        if (!wasPaused)
            OnPauseStateChanged?.Invoke(true);
    }

    public static void ReleasePause()
    {
        bool wasPaused = IsPaused;
        pauseCount = Mathf.Max(0, pauseCount - 1);
        if (pauseCount == 0)
        {
            Time.timeScale = 1;
            if (wasPaused)
                OnPauseStateChanged?.Invoke(false);
        }
    }
}
