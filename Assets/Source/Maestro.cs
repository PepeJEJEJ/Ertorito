using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class Maestro : MonoBehaviour
{
    [SerializeField] private AudioClip musicClip;
    [SerializeField, Range(0f, 1f)] private float volume = 1f;
    [SerializeField] private bool loop = true;
    [SerializeField] private bool playOnAwake = true;

    private AudioSource musicSource;

    public bool IsPlaying => musicSource != null && musicSource.isPlaying;
    public bool IsMuted => musicSource != null && musicSource.mute;

    private void Awake()
    {
        musicSource = GetComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.clip = musicClip;
        musicSource.volume = volume;
        musicSource.loop = loop;
    }

    private void Start()
    {
        if (playOnAwake)
            PlayMusic();
    }

    public void PlayMusic()
    {
        if (musicSource.clip == null)
        {
            Debug.LogWarning("Asigna una pista al campo Music Clip de Maestro antes de reproducir.", this);
            return;
        }

        if (!musicSource.isPlaying)
            musicSource.Play();
    }

    public void PlayMusic(AudioClip clip)
    {
        if (clip == null)
        {
            Debug.LogError("No se puede reproducir un clip de música nulo.", this);
            return;
        }

        musicClip = clip;
        musicSource.clip = clip;
        PlayMusic();
    }

    public void PauseMusic()
    {
        musicSource.Pause();
    }

    public void ResumeMusic()
    {
        musicSource.UnPause();
    }

    public void StopMusic()
    {
        musicSource.Stop();
    }

    public void SetVolume(float newVolume)
    {
        volume = Mathf.Clamp01(newVolume);
        musicSource.volume = volume;
    }

    public void SetMuted(bool muted)
    {
        musicSource.mute = muted;
    }

    public void ToggleMute()
    {
        SetMuted(!musicSource.mute);
    }

    public void SetLoop(bool shouldLoop)
    {
        loop = shouldLoop;
        musicSource.loop = loop;
    }

    private void OnValidate()
    {
        volume = Mathf.Clamp01(volume);
    }
}
