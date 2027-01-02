using UnityEngine;

// Звичайна тварина: ходить, їсть, лежить, подає голос.
// Та сама модель у замаскованого гравця і в тварин на карті, тому за рухами їх не розрізнити.
// Хто саме нею керує, вирішує Pl_disguise або AnimalNpc.
[RequireComponent(typeof(AudioSource))]
public class AnimalModel : MonoBehaviour
{
    [Header("Частини")]
    [Tooltip("Батько всіх частин: його нахиляємо, коли тварина лягає чи стає на задні лапи")]
    [SerializeField] private Transform pose;
    [SerializeField] private MeshFilter body;
    [SerializeField] private Transform head;
    [SerializeField] private Transform tail;
    [Tooltip("Передня права, передня ліва, задня права, задня ліва. У птахів - права і ліва")]
    [SerializeField] private Transform[] legs;
    [Tooltip("Праве і ліве крило, лише в птахів")]
    [SerializeField] private Transform[] wings;

    [Header("Рух")]
    public float walkSpeed = 1.3f;
    public float runSpeed = 5f;
    public float turnSpeed = 260f;
    [Tooltip("Скільки метрів тварина проходить за повний цикл лап")]
    [SerializeField] private float stepLength = 0.8f;
    [SerializeField] private float legSwing = 28f;

    [Header("Пози")]
    [SerializeField] private float eatPitch = 50f;
    [SerializeField] private float eatDrop = 0.1f;
    [SerializeField] private float lieDrop = 0.25f;

    [Tooltip("На якій висоті літає. 0 - ходить по землі")]
    [SerializeField] private float hover;

    [Header("Голос")]
    [Tooltip("Щоразу звучить випадковий, щоб стадо не кричало однаково")]
    [SerializeField] private AudioClip[] voices = new AudioClip[0];

    [Header("Камера гравця")]
    public float cameraHeight = 0.9f;
    public float cameraDistance = 3f;

    private AudioSource voice;
    private Quaternion[] legRest;
    private Vector3 headRest;
    private float halfWidth;
    private float seed;
    private float phase;
    private float moveWeight;
    private float eatWeight;
    private float lieWeight;
    private float airWeight;
    private float deadWeight;
    private float sayTimer;
    private Emote shownEmote;
    private EmotePose emotePose;
    private float emoteTime;
    private float emoteWeight;

    // Що тварина робить зараз
    public float Speed { get; set; }
    public bool Eating { get; set; }
    public bool Lying { get; set; }
    public bool Airborne { get; set; }
    public bool Dead { get; set; }
    // Від 0 до 1: стає на задні лапи перед перетворенням
    public float Rear { get; set; }

    public Emote Emote { get; set; }
    public AudioClip RandomVoice => voices.Length > 0 ? voices[Random.Range(0, voices.Length)] : voice.clip;

    // Скільки разів подала голос. За цим числом його повторюють у мережевій грі
    public int Said { get; private set; }

    private bool IsBird => wings.Length > 0;

    private void Awake()
    {
        voice = GetComponent<AudioSource>();
        headRest = head.localPosition;
        halfWidth = body.sharedMesh.bounds.extents.x;
        legRest = new Quaternion[legs.Length];
        for (int i = 0; i < legs.Length; i++) legRest[i] = legs[i].localRotation;
        // Щоб тварини не рухалися синхронно
        seed = Random.value * 100f;
    }

    public void Say()
    {
        if (voices.Length > 0) voice.clip = RandomVoice;
        voice.pitch = Random.Range(0.93f, 1.07f);
        voice.Play();
        sayTimer = 0.6f;
        Said++;
    }

    // Колайдери, в які влучають кулі. Гравцеві вони не потрібні, у нього своя капсула
    public void SetSolid(bool solid)
    {
        foreach (Collider item in GetComponentsInChildren<Collider>()) item.enabled = solid;
    }

    // Копія в тій самій позі, якою далі керує фізика
    public Ragdoll MakeRagdoll()
    {
        AnimalModel copy = Instantiate(this, transform.position, transform.rotation);
        copy.enabled = false;
        return copy.LoosenBody();
    }

    private Ragdoll LoosenBody()
    {
        Ragdoll doll = Ragdoll.On(gameObject);
        Rigidbody chest = doll.Add(body.transform, 20f);
        doll.Join(head, chest, 4f, 40f, 40f, 35f);
        doll.Join(tail, chest, 1f, 50f, 50f, 40f);
        foreach (Transform leg in legs) doll.Join(leg, chest, 2f, 60f, 60f, 20f);
        foreach (Transform wing in wings) doll.Join(wing, chest, 1f, 20f, 20f, 60f);
        return doll;
    }

    // Повертає тварину мордою в напрямку руху
    public Quaternion Turn(Quaternion rotation, Vector3 direction, float dt)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return rotation;
        return Quaternion.RotateTowards(rotation, Quaternion.LookRotation(direction), turnSpeed * dt);
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        float time = Time.time + seed;
        moveWeight = Mathf.MoveTowards(moveWeight, Mathf.Clamp01(Speed / (walkSpeed * 0.7f)), dt * 6f);
        eatWeight = Mathf.MoveTowards(eatWeight, Eating ? 1f : 0f, dt * 2.5f);
        lieWeight = Mathf.MoveTowards(lieWeight, Lying ? 1f : 0f, dt * 1.8f);
        airWeight = Mathf.MoveTowards(airWeight, Airborne ? 1f : 0f, dt * 8f);
        deadWeight = Mathf.MoveTowards(deadWeight, Dead ? 1f : 0f, dt * 3f);
        sayTimer -= dt;

        float running = Mathf.InverseLerp(walkSpeed * 1.3f, runSpeed, Speed);
        // На бігу кроки довші, інакше лапи миготять
        phase += Speed / (stepLength * Mathf.Lerp(1f, 1.9f, running)) * 2f * Mathf.PI * dt;

        UpdateEmote(dt);
        PosePose(time, running);
        PoseLegs(running);
        if (emoteWeight > 0f) StandOnGround();
        PoseHead(time, dt);
        PoseWings(time);
        tail.localRotation = Quaternion.Euler(Mathf.Sin(time * 1.3f) * 4f, Mathf.Sin(time * 2.6f) * 16f * (1f - deadWeight), 0f);
    }

    private void UpdateEmote(float dt)
    {
        if (Emote != Emote.None && Emote != shownEmote)
        {
            shownEmote = Emote;
            emoteTime = 0f;
        }
        emoteWeight = Mathf.MoveTowards(emoteWeight, Emote != Emote.None ? 1f : 0f, dt * 5f);
        if (emoteWeight <= 0f) shownEmote = Emote.None;
        emoteTime += dt;
        emotePose = Emotes.Animal(shownEmote, emoteTime);
    }

    private void PosePose(float time, float running)
    {
        float lie = Mathf.SmoothStep(0f, 1f, lieWeight);
        float bob = Mathf.Abs(Mathf.Sin(phase)) * stepLength * Mathf.Lerp(0.025f, 0.09f, running) * moveWeight;
        float breath = Mathf.Sin(time * 1.7f) * 0.004f * (1f - deadWeight);
        float fall = Mathf.SmoothStep(0f, 1f, deadWeight);

        float rear = Mathf.Max(Rear, emotePose.Rear * emoteWeight);

        // Птахи на ходу перевалюються з боку на бік
        float roll = IsBird ? Mathf.Sin(phase) * 5f * moveWeight : 0f;
        float rock = Mathf.Sin(phase * 2f) * 4f * running;
        // Їсти й лежати сідає на землю
        float flying = hover * (1f - fall) * (1f - lie) * (1f - 0.85f * Mathf.SmoothStep(0f, 1f, eatWeight)) * (1f - rear);
        bob = hover > 0f ? flying + Mathf.Sin(time * 2.3f) * 0.05f * flying / hover : bob;
        pose.localPosition = new Vector3(0f, bob + breath - lieDrop * lie * (1f - fall) + halfWidth * fall + rear * lieDrop, 0f);
        pose.localRotation = Quaternion.Euler(rock - 62f * rear, 0f, roll + 90f * fall);
        if (emoteWeight <= 0f) return;
        pose.localPosition += emotePose.Hips * (cameraHeight * emoteWeight);
        pose.localRotation = Quaternion.Euler(0f, emotePose.Turn * emoteWeight, 0f) * pose.localRotation * Quaternion.Euler(emotePose.Lean * emoteWeight);
    }

    // Як не нахилилася б тварина в танці, найнижча лапа стоїть на землі. Вище - лише коли емоція підстрибує
    private void StandOnGround()
    {
        if (hover > 0f) return;
        float low = float.MaxValue;
        foreach (Transform leg in legs) low = Mathf.Min(low, Lowest(leg, leg.GetComponent<MeshFilter>().sharedMesh.bounds));
        // Кит лежить на череві
        if (legs.Length == 0) low = Lowest(body.transform, body.sharedMesh.bounds);
        pose.localPosition += Vector3.up * ((emotePose.Hips.y * cameraHeight - low) * emoteWeight);
    }

    private float Lowest(Transform part, Bounds bounds)
    {
        Vector3 up = part.InverseTransformDirection(transform.up);
        return transform.InverseTransformPoint(part.TransformPoint(bounds.center)).y - Vector3.Scale(up, bounds.extents).magnitude;
    }

    private void PoseLegs(float running)
    {
        float swing = legSwing * Mathf.Lerp(1f, 1.45f, running) * moveWeight;
        for (int i = 0; i < legs.Length; i++)
        {
            // Лапи навхрест рухаються разом
            float side = i == 0 || i == 3 ? 0f : Mathf.PI;
            float angle = Mathf.Sin(phase + side) * swing;
            float folded = IsBird ? 0f : i < 2 ? -82f : 82f;
            float tucked = IsBird ? 45f : i < 2 ? -30f : 30f;
            angle = Mathf.Lerp(angle, tucked, airWeight);
            angle = Mathf.Lerp(angle, folded, Mathf.SmoothStep(0f, 1f, lieWeight));
            angle = Mathf.Lerp(angle, DanceAngle(i), emoteWeight);
            legs[i].localRotation = legRest[i] * Quaternion.Euler(angle, 0f, 0f);
        }
    }

    private float DanceAngle(int leg)
    {
        bool right = leg % 2 == 0;
        if (IsBird || leg >= 2) return right ? emotePose.StepR : emotePose.StepL;
        return -75f * (right ? emotePose.PawR : emotePose.PawL);
    }

    private void PoseHead(float time, float dt)
    {
        float calm = 1f - deadWeight;
        float eat = Mathf.SmoothStep(0f, 1f, eatWeight);
        // Птахи клюють різко, решта жує поволі
        float bite = IsBird
            ? Mathf.Pow(Mathf.Abs(Mathf.Sin(time * 5f)), 3f) * 0.55f - 0.45f
            : Mathf.Sin(time * 5f) * 0.05f;
        float pitch = eatPitch * eat * (1f + bite) + Mathf.Sin(time * 0.8f) * 3f * calm;
        pitch += Mathf.Sin(phase * 2f) * 3f * moveWeight;
        if (sayTimer > 0f) pitch -= Mathf.Sin(sayTimer / 0.6f * Mathf.PI) * 16f;
        float yaw = (Mathf.PerlinNoise(time * 0.35f, seed) - 0.5f) * 70f * (1f - eat) * (1f - moveWeight * 0.7f) * calm;

        // Курка й качка на ходу хитають головою вперед-назад
        float nod = IsBird ? Mathf.Sin(phase * 2f) * 0.02f * moveWeight : 0f;
        head.localPosition = headRest + new Vector3(0f, -eatDrop * eat, nod);
        head.localRotation = Quaternion.Slerp(Quaternion.Euler(pitch, yaw, 0f), Quaternion.Euler(emotePose.Head), emoteWeight);
    }

    private void PoseWings(float time)
    {
        if (!IsBird) return;
        float flap = airWeight * (45f + Mathf.Sin(time * 38f) * 45f);
        if (hover > 0f) flap = Mathf.Sin(time * 70f) * 32f * (1f - lieWeight) * (1f - deadWeight);
        // У жестах PawR і PawL - нулі, і крила складені, як звичайно
        wings[0].localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(flap, 110f * emotePose.PawR, emoteWeight));
        wings[1].localRotation = Quaternion.Euler(0f, 0f, -Mathf.Lerp(flap, 110f * emotePose.PawL, emoteWeight));
    }
}
