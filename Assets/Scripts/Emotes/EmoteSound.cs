using UnityEngine;

// Музика емоції. Чути її всім довкола, а сміється кожна тварина власним голосом
[RequireComponent(typeof(AudioSource))]
public class EmoteSound : MonoBehaviour
{
    private const float Volume = 0.55f;
    private const float VoiceInterval = 0.55f;

    private AudioSource source;
    private AnimalModel voice;
    private Emote shown;
    private float voiceTimer;

    public static EmoteSound On(Transform owner)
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
        return sound;
    }

    public void Show(Emote emote, GameCatalog catalog, AnimalModel animal)
    {
        if (shown == emote) return;
        shown = emote;
        voice = null;
        source.Stop();
        source.pitch = 1f;
        source.volume = Volume;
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

    private void Update()
    {
        if (voice == null) return;
        voiceTimer -= Time.deltaTime;
        if (voiceTimer > 0f) return;
        voiceTimer = VoiceInterval;
        source.pitch = Random.Range(1.3f, 1.5f);
        source.PlayOneShot(voice.RandomVoice);
    }
}
