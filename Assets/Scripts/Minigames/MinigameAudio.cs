using System.Collections.Generic;
using UnityEngine;

namespace CrossTheLine.Minigames
{
    internal sealed class MinigameAudio
    {
        readonly GameObject owner;
        readonly AudioSource template;
        readonly List<MinigameFadeVoice> transients = new();
        MinigameFadeVoice music, cue, phaseAudio, effectLoop;
        double cueEnd;

        public MinigameAudio(GameObject owner, AudioSource template = null)
        {
            this.owner = owner;
            this.template = template;
        }

        public void SetEffectLoop(AudioClip clip, float volume = .3f,
            float fadeIn = MinigameFadeVoice.AtmosphereFadeIn, float fadeOut = MinigameFadeVoice.AtmosphereFadeOut) =>
            SetLoop(ref effectLoop, clip, volume, fadeIn, fadeOut);

        public void SetMusic(AudioClip clip, float volume = .3f) =>
            SetLoop(ref music, clip, volume);

        public void SetMusicGain(float gain)
        {
            if (music && music.Active) music.Gain = Mathf.Clamp01(gain);
        }

        public bool HasActiveTransient
        {
            get
            {
                foreach (var voice in transients)
                    if (voice && voice.Active && voice != music && voice != effectLoop && voice != phaseAudio)
                        return true;
                return false;
            }
        }

        void SetLoop(ref MinigameFadeVoice voice, AudioClip clip, float volume,
            float fadeIn = MinigameFadeVoice.AtmosphereFadeIn, float fadeOut = MinigameFadeVoice.AtmosphereFadeOut)
        {
            if (voice && voice.Active && voice.Source.clip == clip)
            {
                voice.Gain = volume;
                return;
            }

            if (voice) voice.FadeOut(fadeOut);
            voice = null;
            if (!clip) return;
            voice = BorrowVoice();
            voice.Play(clip, volume, loop: true, fadeIn: fadeIn);
        }

        public void PlayEffect(AudioClip clip, float volume = .65f)
        {
            if (clip) BorrowVoice().Play(clip, volume);
        }

        public void PrepareResponsiveEffects(int voiceCount, params AudioClip[] clips)
        {
            for (int i = transients.Count; i < voiceCount; i++) CreateVoice();
            foreach (AudioClip clip in clips)
                if (clip && clip.loadState == AudioDataLoadState.Unloaded)
                    clip.LoadAudioData();
        }

        public void PlayResponsiveEffect(AudioClip clip, float volume, float pitch = 1,
            float startSeconds = 0, double scheduledTime = 0, float maximumSeconds = float.PositiveInfinity)
        {
            if (clip) BorrowVoice().Play(clip, volume, pitch: pitch, offset: startSeconds,
                scheduledTime: scheduledTime, limit: maximumSeconds, fadeIn: .03f, fadeOut: .12f);
        }

        public void PlayCue(AudioClip clip, float maximumSeconds, float volume = .65f, bool replace = true)
        {
            if (!clip || maximumSeconds <= 0 || (!replace && AudioSettings.dspTime < cueEnd)) return;
            if (cue) cue.FadeOut(.16f);
            cue = BorrowVoice();
            double start = AudioSettings.dspTime + .05;
            cueEnd = start + Mathf.Min(clip.length, maximumSeconds);
            cue.Play(clip, volume, scheduledTime: start, limit: maximumSeconds);
        }

        public void SetPhaseAudio(AudioClip clip, float volume = .4f, float fadeIn = .22f, float fadeOut = .4f,
            bool loop = false, float startSeconds = 0f)
        {
            if (phaseAudio) phaseAudio.FadeOut(fadeOut);
            phaseAudio = null;
            if (!clip) return;
            phaseAudio = BorrowVoice();
            phaseAudio.Play(clip, volume, loop: loop, offset: startSeconds, fadeIn: fadeIn, fadeOut: fadeOut);
        }

        public void SetPaused(bool paused)
        {
            if (phaseAudio) phaseAudio.SetPaused(paused);
            if (music) music.SetPaused(paused);
            if (effectLoop) effectLoop.SetPaused(paused);
            StopTransientEffects();
        }

        public void StopTransientEffects()
        {
            foreach (var voice in transients)
                if (voice && voice != music && voice != phaseAudio && voice != effectLoop)
                    voice.FadeOut(.18f);
            cue = null;
            cueEnd = 0;
        }

        public void Stop()
        {
            if (phaseAudio) phaseAudio.FadeOut(.4f);
            SetMusic(null);
            SetEffectLoop(null);
            StopTransientEffects();
            phaseAudio = null;
        }

        MinigameFadeVoice BorrowVoice()
        {
            foreach (var voice in transients)
                if (voice && !voice.Active && voice != music && voice != phaseAudio && voice != effectLoop && voice != cue)
                    return voice;
            return CreateVoice();
        }

        MinigameFadeVoice CreateVoice()
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            if (template) source.outputAudioMixerGroup = template.outputAudioMixerGroup;
            var voice = owner.AddComponent<MinigameFadeVoice>();
            voice.Bind(source);
            transients.Add(voice);
            return voice;
        }
    }
}
