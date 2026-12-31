using UnityEngine;

// Звуки зброї в руках гравця. Коли саме грати, вирішує Pl_weaponView:
// звуки перезарядки йдуть у такт з анімацією.
public class WeaponSound : MonoBehaviour
{
    // Черга окремих джерел: постріли накладаються один на одного,
    // а зміна висоти одного звуку не чіпає інші
    private const int VoiceCount = 14;

    [Range(0f, 1f)] [SerializeField] private float shotVolume = 0.7f;
    [Range(0f, 1f)] [SerializeField] private float mechanicsVolume = 0.6f;
    [Tooltip("Випадкова зміна висоти, щоб однакові звуки не набридали")]
    [Range(0f, 0.2f)] [SerializeField] private float pitchVariation = 0.04f;

    [Header("Магазин і затвор")]
    public AudioClip magOut;
    public AudioClip magIn;
    public AudioClip boltBack;
    public AudioClip boltForward;

    [Header("Помповий дробовик")]
    public AudioClip pumpBack;
    public AudioClip pumpForward;
    public AudioClip shellIn;

    [Header("Револьвер")]
    public AudioClip cylinderOpen;
    public AudioClip roundsOut;
    public AudioClip roundsIn;
    public AudioClip cylinderClose;

    [Header("Ніж")]
    public AudioClip swing;

    private readonly AudioSource[] voices = new AudioSource[VoiceCount];
    private int next;

    private void Awake()
    {
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = gameObject.AddComponent<AudioSource>();
            voices[i].playOnAwake = false;
            // Власна зброя звучить "у голові", без напрямку
            voices[i].spatialBlend = 0f;
        }
    }

    public void Shot(WeaponData weapon)
    {
        Play(weapon.suppressed ? weapon.suppressedSound : weapon.shotSound, shotVolume, 1f);
    }

    public void Mechanics(AudioClip clip, WeaponData weapon)
    {
        Play(clip, mechanicsVolume, weapon.mechanicsPitch);
    }

    private void Play(AudioClip clip, float volume, float pitch)
    {
        if (clip == null) return;
        AudioSource voice = voices[next];
        next = (next + 1) % voices.Length;
        voice.clip = clip;
        voice.volume = volume;
        voice.pitch = pitch * Random.Range(1f - pitchVariation, 1f + pitchVariation);
        voice.Play();
    }
}
