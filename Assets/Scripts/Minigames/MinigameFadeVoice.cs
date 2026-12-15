using UnityEngine;

namespace CrossTheLine.Minigames
{
    internal sealed class MinigameFadeVoice : MonoBehaviour
    {
        internal const float AtmosphereFadeIn = .65f;
        internal const float AtmosphereFadeOut = .95f;
        internal const float EffectFadeIn = .18f;
        internal const float EffectFadeOut = .38f;

        internal AudioSource Source { get; private set; }
        internal float Gain { get; set; }
        internal bool Active { get; private set; }
        internal bool DestroyAfterPlayback { get; set; }

        double start, end, pausedAt;
        float attack, release, stopDuration, stopVolume;
        double stopAt;
        bool paused;

        internal void Bind(AudioSource source) => Source = source;

        internal void Play(AudioClip clip, float gain, bool loop = false, float pitch = 1,
            float offset = 0, double scheduledTime = 0, float limit = float.PositiveInfinity,
            float fadeIn = EffectFadeIn, float fadeOut = EffectFadeOut)
        {
            StopNow();
            Source.clip = clip;
            Source.loop = loop;
            Source.pitch = pitch;
            Source.timeSamples = Mathf.Clamp(Mathf.RoundToInt(offset * clip.frequency), 0, clip.samples - 1);
            float remaining = (clip.samples - Source.timeSamples) / (clip.frequency * Mathf.Max(.01f, Mathf.Abs(pitch)));
            float length = loop ? float.PositiveInfinity : Mathf.Min(remaining, limit);
            attack = Mathf.Min(fadeIn, length * .25f);
            release = Mathf.Min(fadeOut, length * .4f);
            Gain = gain;
            start = scheduledTime > 0 ? scheduledTime : AudioSettings.dspTime;
            end = start + length;
            Source.volume = 0;
            Active = true;
            if (scheduledTime > 0) Source.PlayScheduled(scheduledTime);
            else Source.Play();
            if (!loop && limit < remaining) Source.SetScheduledEndTime(end);
        }

        internal void FadeOut(float seconds)
        {
            if (!Active || stopDuration > 0) return;
            double now = AudioSettings.dspTime;
            if (paused || now < start || now >= end || Source.volume <= 0 || seconds <= 0)
            {
                FinishPlayback();
                return;
            }

            stopVolume = Source.volume;
            stopAt = now;
            stopDuration = (float)System.Math.Min(seconds, end - now);
        }

        internal void SetPaused(bool value)
        {
            if (!Active || paused == value) return;
            double now = AudioSettings.dspTime;
            paused = value;
            if (value)
            {
                pausedAt = now;
                Source.Pause();
                return;
            }

            double delta = now - pausedAt;
            start += delta;
            end += delta;
            stopAt += delta;
            Source.UnPause();
        }

        void Update()
        {
            if (!Active || paused) return;
            double now = AudioSettings.dspTime;
            if (now < start) return;
            if (now >= end || (stopDuration > 0 && now >= stopAt + stopDuration))
            {
                FinishPlayback();
                return;
            }

            float fadeIn = Mathf.Clamp01((float)(now - start) / Mathf.Max(.001f, attack));
            float fadeOut = Mathf.Clamp01((float)(end - now) / Mathf.Max(.001f, release));
            Source.volume = stopDuration > 0
                ? stopVolume * (1 - Mathf.SmoothStep(0, 1, (float)(now - stopAt) / stopDuration))
                : Gain * Mathf.SmoothStep(0, 1, fadeIn) * Mathf.SmoothStep(0, 1, fadeOut);
        }

        void FinishPlayback()
        {
            StopNow();
            if (DestroyAfterPlayback) Destroy(gameObject);
        }

        void OnDisable() => StopNow();

        void StopNow()
        {
            if (Source) Source.Stop();
            Active = paused = false;
            stopDuration = 0;
        }
    }
}
