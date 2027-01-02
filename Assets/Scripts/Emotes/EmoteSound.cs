using UnityEngine;

// Музика емоції. Чути її всім довкола, а сміється кожна тварина власним голосом.
// Поки триває власна емоція гравця, чужі мовчать, щоб мелодії не перебивали одна одну.
[RequireComponent(typeof(AudioSource))]
public class EmoteSound : MonoBehaviour
{
    private const float Volume = 0.55f;
    private const float VoiceInterval = 0.55f;
    private const float FadeTime = 0.3f;

    // Звук емоцій самого гравця
    private static EmoteSound own;

    private AudioSource source;
    private AnimalModel voice;
    private Emote shown;
    private float voiceTimer;

    public static EmoteSound On(Transform owner, bool isOwn)
    {
        var holder = new GameObject("EmoteSound");
        holder.transform.SetParent(owner, false);
        var sound = holder.AddComponent<EmoteSound>();
        sound.source = holder.GetComponent<AudioSource>();
        sound.source.playOnAwake = false;
        sound.source.spatialBlend = 1f;
        sound.source.rolloffMode = AudioRolloffMode.Linear;
        sound.source.minDistance = 3f;
        sound.source.maxDistance = 26f;
        sound.source.dopplerLevel = 0f;
        if (isOwn) own = sound;
        return sound;
    }

    public void Show(Emote emote, GameCatalog catalog, AnimalModel animal)
    {
        if (shown == emote) return;
        shown = emote;
        voice = null;
        source.Stop();
        source.pitch = 1f;
        source.volume = Muted ? 0f : Volume;
        if (emote == Emote.None) return;

        AudioClip music = catalog.Find(emote).music;
        if (music == null)
        {
            voice = animal;
            voiceTimer = 0f;
            return;
        }
        source.clip = music;
        source.loop = true;
        source.Play();
    }

    private bool Muted => own != null && own != this && own.shown != Emote.None;

    private void Update()
    {
        // Чужа мелодія грає далі без звуку, тож повертається в такт із танцем
        source.volume = Mathf.MoveTowards(source.volume, Muted ? 0f : Volume, Volume * Time.deltaTime / FadeTime);
        if (voice == null) return;
        voiceTimer -= Time.deltaTime;
        if (voiceTimer > 0f) return;
        voiceTimer = VoiceInterval;
        source.pitch = Random.Range(1.3f, 1.5f);
        source.PlayOneShot(voice.RandomVoice);
    }
}
