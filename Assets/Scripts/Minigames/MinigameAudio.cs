using UnityEngine;

namespace CrossTheLine.Minigames
{
    internal sealed class MinigameAudio
    {
        readonly GameObject owner;
        AudioSource music;
        AudioSource effects;
        AudioSource[] responsiveEffects;
        int nextResponsiveEffect;
        AudioSource cue;
        double cueEnd;
        AudioSource phaseAudio;
        AudioSource effectLoop;

        public void SetEffectLoop(AudioClip clip, float volume = .3f)
        {
            if (!clip)
            {
                if (effectLoop) effectLoop.Stop();
                return;
            }
            if (!effectLoop) effectLoop = CreateSource();
            effectLoop.loop = true;
            effectLoop.volume = volume;
            if (effectLoop.clip == clip && effectLoop.isPlaying) return;
            effectLoop.clip = clip;
            effectLoop.Play();
        }

        public MinigameAudio(GameObject owner)
        {
            this.owner = owner;
        }

        public void SetMusic(AudioClip clip)
        {
            if (!clip)
            {
                if (music) music.Stop();
                return;
            }

            if (!music)
            {
                music = CreateSource();
                music.loop = true;
                music.volume = .3f;
            }

            if (music.clip == clip && music.isPlaying) return;
            music.clip = clip;
            music.Play();
        }

        public void PlayEffect(AudioClip clip, float volume = .65f)
        {
            if (!clip) return;
            if (!effects) effects = CreateSource();
            effects.PlayOneShot(clip, volume);
        }

        public void PrepareResponsiveEffects(int voiceCount, params AudioClip[] clips)
        {
            responsiveEffects = new AudioSource[voiceCount];
            for (int i = 0; i < voiceCount; i++)
                responsiveEffects[i] = CreateSource();

            foreach (AudioClip clip in clips)
                if (clip && clip.loadState == AudioDataLoadState.Unloaded)
                    clip.LoadAudioData();
        }

        public void PlayResponsiveEffect(AudioClip clip, float volume, float pitch = 1,
            float startSeconds = 0, double scheduledTime = 0)
        {
            if (!clip) return;
            AudioSource source = responsiveEffects[nextResponsiveEffect];
            nextResponsiveEffect = (nextResponsiveEffect + 1) % responsiveEffects.Length;
            source.Stop();
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.timeSamples = Mathf.Clamp(Mathf.RoundToInt(startSeconds * clip.frequency), 0, clip.samples - 1);
            if (scheduledTime > 0)
                source.PlayScheduled(scheduledTime);
            else
                source.Play();
        }

        public void PlayCue(AudioClip clip, float maximumSeconds, float volume = .65f, bool replace = true)
        {
            if (!clip) return;
            if (!replace && AudioSettings.dspTime < cueEnd) return;
            if (!cue) cue = CreateSource();
            cue.Stop();
            cue.clip = clip;
            cue.volume = volume;
            double start = AudioSettings.dspTime + .05;
            cueEnd = start + Mathf.Min(clip.length, maximumSeconds);
            cue.PlayScheduled(start);
            if (clip.length > maximumSeconds) cue.SetScheduledEndTime(cueEnd);
        }

        public void SetPhaseAudio(AudioClip clip)
        {
            if (phaseAudio)
            {
                phaseAudio.Stop();
                phaseAudio.clip = null;
            }
            if (!clip)
            {
                if (music) music.UnPause();
                return;
            }

            if (music) music.Pause();
            if (!phaseAudio) phaseAudio = CreateSource();
            phaseAudio.clip = clip;
            phaseAudio.volume = .4f;
            phaseAudio.Play();
        }

        public void SetPaused(bool paused)
        {
            if (phaseAudio && phaseAudio.clip)
            {
                if (paused) phaseAudio.Pause();
                else if (phaseAudio.clip) phaseAudio.UnPause();
            }
            if (music)
            {
                if (paused) music.Pause();
                else if (!phaseAudio || !phaseAudio.clip) music.UnPause();
            }
            StopTransientEffects();
        }

        public void StopTransientEffects()
        {
            if (effects) effects.Stop();
            if (responsiveEffects != null)
                foreach (AudioSource source in responsiveEffects)
                    source.Stop();
            if (cue) cue.Stop();
            cueEnd = 0;
        }

        public void Stop()
        {
            if (effectLoop) effectLoop.Stop();
            if (phaseAudio) { phaseAudio.Stop(); phaseAudio.clip = null; }
            if (music) music.Stop();
            StopTransientEffects();
        }

        AudioSource CreateSource()
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            return source;
        }
    }
}
