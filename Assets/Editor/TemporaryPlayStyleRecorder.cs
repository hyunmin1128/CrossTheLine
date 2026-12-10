using System.Globalization;
using System.IO;
using CrossTheLine.Minigames;
using CrossTheLine.Minigames.Fishing;
using CrossTheLine.Minigames.Temple;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

[InitializeOnLoad]
static class TemporaryPlayStyleRecorder
{
    const string Log = "Library/UserPlayStyleSession.tsv";
    static int frame = -1;
    static double nextSample;
    static FastingTopDownGame fasting;
    static TempleClearingGame temple;
    static NetFishingGame fishing;
    static int presses, taps;
    static float moveSeconds, withinZoneSeconds, fightingSeconds;
    static string lastPhase;

    static TemporaryPlayStyleRecorder()
    {
        EditorApplication.update += Record;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                nextSample = 0;
                frame = -1;
                presses = taps = 0;
                moveSeconds = withinZoneSeconds = fightingSeconds = 0;
                lastPhase = null;
                Write($"SESSION\t{System.DateTime.Now:O}");
            }
            if (state == PlayModeStateChange.ExitingPlayMode) Write("STOP");
        };
    }

    static void Write(string row) => File.AppendAllText(Log, row + "\n");

    static void Record()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isPaused || frame == Time.frameCount) return;
        frame = Time.frameCount;
        double now = EditorApplication.timeSinceStartup;
        bool sample = now >= nextSample;
        if (sample)
        {
            nextSample = now + .2;
            if (!fasting) fasting = Object.FindAnyObjectByType<FastingTopDownGame>();
            if (!temple) temple = Object.FindAnyObjectByType<TempleClearingGame>();
            if (!fishing) fishing = Object.FindAnyObjectByType<NetFishingGame>();
        }

        var k = Keyboard.current;
        bool moving = k != null && (k.wKey.isPressed || k.aKey.isPressed || k.sKey.isPressed || k.dKey.isPressed ||
            k.upArrowKey.isPressed || k.downArrowKey.isPressed || k.leftArrowKey.isPressed || k.rightArrowKey.isPressed);
        bool space = k != null && k.spaceKey.wasPressedThisFrame;
        float dt = Mathf.Min(Time.deltaTime, .1f);
        string phase = null;
        string row = null;
        if (fasting && fasting.isActiveAndEnabled)
        {
            if (moving && fasting.Running) moveSeconds += dt;
            phase = $"W:{fasting.StageIndex}:{fasting.Running}:{fasting.Complete}";
            row = Formattable($"W\t{fasting.Elapsed:F2}\t{fasting.StageIndex+1}\t{fasting.CurrentDay}\t{fasting.Health}\t{fasting.Prayer:F2}\t{fasting.DirectPrayerSeconds:F2}\t{fasting.DamageHitCount}\t{fasting.AvoidedHazards}\t{moveSeconds:F2}\t{fasting.FeverActive}\t{fasting.Running}\t{fasting.Complete}");
        }
        else if (temple && temple.isActiveAndEnabled)
        {
            if (temple.State == TempleClearingGame.Phase.Active)
            {
                if (space) presses++;
                if (moving) moveSeconds += dt;
            }
            phase = $"T:{temple.WaveIndex}:{temple.State}";
            row = Formattable($"T\t{temple.WaveIndex+1}\t{temple.State}\t{temple.WaveElapsed:F2}\t{temple.Remaining}\t{temple.InCourtyard}\t{temple.Incoming}\t{presses}\t{moveSeconds:F2}\t{temple.player.position.x:F2}\t{temple.player.position.y:F2}");
        }
        else if (fishing && fishing.isActiveAndEnabled && fishing.Session != null)
        {
            var session = fishing.Session;
            if (!fishing.Paused && session.State == NetFishingSession.Phase.Fighting)
            {
                if (space || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)) taps++;
                fightingSeconds += dt;
                if (session.Inside) withinZoneSeconds += dt;
            }
            phase = $"F:{session.Casts}:{session.State}";
            row = Formattable($"F\t{session.Elapsed:F2}\t{session.State}\t{session.FishCaught}\t{session.Casts}\t{session.Escapes}\t{session.BrokenNets}\t{session.LastCatch}\t{fishing.CurrentFish?.name}\t{session.PhaseTime:F2}\t{session.Integrity:F3}\t{session.Progress:F3}\t{taps}\t{fightingSeconds:F2}\t{withinZoneSeconds:F2}");
        }
        if (row != null && (sample || phase != lastPhase)) Write(row);
        lastPhase = phase;
    }

    static string Formattable(System.FormattableString row) => row.ToString(CultureInfo.InvariantCulture);
}
