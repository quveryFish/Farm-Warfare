using System;
using UnityEngine;

// Тварина на повний зріст, яка тримає зброю: дихає, ходить, біжить, цілиться, стрибає, перелазить через огорожі.
// Руки самі тягнуться до місць хвату, тому підходить будь-яка зброя, а ноги - до точок на землі,
// тому кроки однаково працюють для довгоногого коня й коротконогої качки.
public class CharacterModel : MonoBehaviour
{
    [Serializable]
    private class Leg
    {
        public Transform thigh;
        public Transform shin;
        public Transform foot;

        [NonSerialized] public Vector3 Hip;
        [NonSerialized] public Vector3 Ankle;
        [NonSerialized] public float Upper;
        [NonSerialized] public float Lower;
    }

    // Наскільки стискається тулуб і згинаються ноги, коли тварина присідає
    private const float CrouchScale = 0.78f;
    private const float CrouchKnees = 0.3f;
    private const float RunSpeed = 9f;
    // Найбільший крок відносно довжини ноги та найбільше кроків (правий + лівий) за секунду
    private const float LongestStride = 0.7f;
    private const float FastestCadence = 5f;
    private const float LandTime = 0.3f;
    // У скільки разів рука може видовжитись, якщо не дістає
    private const float LongestArm = 1.6f;

    [Tooltip("Усе, крім ніг: гойдається й нахиляється разом")]
    [SerializeField] private Transform torso;
    [SerializeField] private Transform body;
    [SerializeField] private Transform head;
    [SerializeField] private Transform tail;
    [SerializeField] private Transform upperArmR;
    [SerializeField] private Transform lowerArmR;
    [SerializeField] private Transform upperArmL;
    [SerializeField] private Transform lowerArmL;
    [Tooltip("Де знаходиться руків'я зброї і куди вона дивиться")]
    [SerializeField] private Transform grip;
    [Tooltip("Права, ліва")]
    [SerializeField] private Leg[] legs;

    private WeaponModel weapon;
    private float armLength;
    private float legLength;
    private Vector3 gripRest;
    private Vector3 headRest;
    private Vector3 tailRest;
    private Vector3 shoulderR;
    private Vector3 shoulderL;

    private Vector3 stride;
    private float phase;
    private float moveWeight;
    private float crouchWeight;
    private float airWeight;
    private float slideWeight;
    private Vector3 slope = Vector3.up;

    private Vector3 aimRest;
    private Vector3 carryRest;
    private float runWeight;
    private float aimWeight;
    private float vaultWeight;
    private float vaultProgress;
    private float fallSpeed;
    private float landImpact;
    private float landTimer;

    // Що робить гравець. Швидкість - відносно того, куди дивиться модель
    public Vector3 Velocity { get; set; }
    public bool Crouching { get; set; }
    public bool Airborne { get; set; }
    public bool Sliding { get; set; }
    // Нахил землі, теж відносно погляду
    public Vector3 GroundNormal { get; set; } = Vector3.up;
    public bool Sprinting { get; set; }
    // Від 0 (зброя біля пояса) до 1 (дивиться в приціл)
    public float Aim { get; set; }
    // Нахил погляду в градусах, додатний - униз
    public float Pitch { get; set; }
    // Від 0 до 1, поки перелазить через огорожу, інакше -1
    public float Vault { get; set; } = -1f;
    // Місце на огорожі, куди спирається ліва рука, у світі
    public Vector3 VaultHand { get; set; }

    public Transform Head => head;
    public Vector3 Muzzle => weapon != null ? weapon.Muzzle.position : grip.position;

    // Ривок зброї від пострілу назад або випад ножем уперед, у метрах
    private float jolt;
    private float joltTime;

    public void Jolt(float reach)
    {
        jolt = reach;
        joltTime = 1f;
    }

    private void Awake()
    {
        armLength = Vector3.Distance(upperArmR.localPosition, lowerArmR.localPosition);
        gripRest = grip.localPosition;
        headRest = head.localPosition;
        tailRest = tail.localPosition;
        shoulderR = upperArmR.localPosition;
        shoulderL = upperArmL.localPosition;
        // Приціл трохи нижче очей, збоку від носа, а на бігу зброя навскіс біля грудей
        aimRest = new Vector3(shoulderR.x * 0.6f, Mathf.Lerp(shoulderR.y, headRest.y + 0.2f, 0.75f), shoulderR.z + 0.3f);
        carryRest = new Vector3(0.07f, Mathf.Lerp(gripRest.y, shoulderR.y, 0.4f), gripRest.z * 0.95f);
        foreach (Leg leg in legs)
        {
            leg.Hip = leg.thigh.localPosition;
            leg.Ankle = leg.foot.localPosition;
            leg.Upper = Vector3.Distance(leg.Hip, leg.shin.localPosition);
            leg.Lower = Vector3.Distance(leg.shin.localPosition, leg.Ankle);
        }
        legLength = legs[0].Upper + legs[0].Lower;
    }

    public void Hold(WeaponData data, AttachmentData[] fitted)
    {
        if (weapon != null) Destroy(weapon.Root);
        weapon = new WeaponModel(data, grip);
        weapon.Fit(fitted);
        Animate(0f);
    }

    private void LateUpdate()
    {
        Animate(Time.deltaTime);
    }

    private void Animate(float dt)
    {
        float time = Time.time;
        UpdateMovement(dt);
        float crouch = Mathf.SmoothStep(0f, 1f, crouchWeight);
        var squat = new Vector3(1f, Mathf.Lerp(1f, CrouchScale, crouch), 1f);
        PoseTorso(crouch, squat);

        // Стискається лише тулуб, решта частин опускається разом із ним
        body.localScale = squat;
        head.localPosition = Vector3.Scale(headRest, squat);
        tail.localPosition = Vector3.Scale(tailRest, squat);
        upperArmR.localPosition = Vector3.Scale(shoulderR, squat);
        upperArmL.localPosition = Vector3.Scale(shoulderL, squat);
        PoseHead(time);
        PoseGrip(time, squat);
        joltTime = Mathf.MoveTowards(joltTime, 0f, dt * 4f);
        grip.localPosition += grip.localRotation * Vector3.forward * (jolt * Mathf.Sin(joltTime * Mathf.PI));
        tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 3.2f) * 14f, 0f);

        for (int i = 0; i < legs.Length; i++) PoseLeg(legs[i], i, squat);

        if (weapon == null) return;
        Reach(upperArmR, lowerArmR, torso.InverseTransformPoint(weapon.GripR.position), 1f);
        Reach(upperArmL, lowerArmL, LeftHandTarget(squat), -1f);
    }

    private Vector3 LeftHandTarget(Vector3 squat)
    {
        Transform hold = weapon.GripL != null ? weapon.GripL : weapon.GripR;
        Vector3 target = torso.InverseTransformPoint(hold.position);
        // Із ножем ліва рука на бігу вільна й розмахує
        if (weapon.GripL == null)
        {
            float swing = Mathf.Sin(phase * 2f * Mathf.PI);
            Vector3 free = Vector3.Scale(shoulderL, squat) + new Vector3(-0.03f, -armLength, armLength * (0.6f + swing * 0.9f));
            target = Vector3.Lerp(target, free, runWeight);
        }
        // Рука спирається на огорожу, доки тіло її не минуло
        float plant = vaultWeight * (1f - Mathf.SmoothStep(0f, 1f, (vaultProgress - 0.6f) / 0.2f));
        return plant > 0f ? Vector3.Lerp(target, torso.InverseTransformPoint(VaultHand), plant) : target;
    }

    private void PoseHead(float time)
    {
        float calm = (1f - runWeight) * (1f - aimWeight);
        float pitch = Mathf.Clamp(Pitch, -45f, 45f) * 0.8f + Mathf.Sin(time * 0.9f) * 2.5f * calm;
        // Дивиться туди, куди гравець, хоч би як нахилився тулуб. Цілячись, схиляє голову до прицілу
        Quaternion gaze = Quaternion.Euler(pitch + 4f * aimWeight, Mathf.Sin(time * 0.55f) * 9f * calm, Mathf.Sin(time * 0.7f) * 2f * calm - 13f * aimWeight);
        gaze = Quaternion.Slerp(gaze, torso.localRotation, 0.5f * vaultWeight);
        head.localRotation = Quaternion.Inverse(torso.localRotation) * gaze;
    }

    private void PoseGrip(float time, Vector3 squat)
    {
        float wave = phase * 2f * Mathf.PI;
        Quaternion lean = torso.localRotation;
        Vector3 breath = Vector3.up * (Mathf.Sin(time * 1.8f) * 0.006f);

        // Біля пояса або біля ока. Обертається навколо плечей слідом за поглядом
        Vector3 hip = torso.localPosition + lean * (Vector3.Scale(gripRest, squat) + breath);
        Vector3 chest = torso.localPosition + lean * Vector3.Scale(new Vector3(0f, shoulderR.y, shoulderR.z), squat);
        Vector3 aim = Vector3.Scale(aimRest, squat) + breath * 0.4f;
        aim.y += torso.localPosition.y;
        Quaternion direction = Quaternion.Euler(Pitch, 0f, 0f);
        Vector3 ready = chest + direction * (Vector3.Lerp(hip, aim, aimWeight) - chest);
        ready.y += 0.07f * airWeight;

        // На бігу дуло дивиться вгору-вліво, а зброя хитається в такт крокам
        Vector3 sway = new Vector3(Mathf.Sin(wave) * 0.045f, Mathf.Abs(Mathf.Cos(wave)) * 0.035f, 0f);
        Vector3 carry = torso.localPosition + lean * (Vector3.Scale(carryRest, squat) + sway);
        Quaternion carryTurn = lean * Quaternion.Euler(-32f, -48f + Mathf.Sin(wave) * 6f, 0f);

        float carried = Mathf.Max(runWeight * (1f - aimWeight), vaultWeight);
        Quaternion unlean = Quaternion.Inverse(lean);
        grip.localPosition = unlean * (Vector3.Lerp(ready, carry, carried) - torso.localPosition);
        grip.localRotation = unlean * Quaternion.Slerp(direction, carryTurn, carried);
    }

    private void UpdateMovement(float dt)
    {
        var flat = new Vector3(Velocity.x, 0f, Velocity.z);
        float speed = flat.magnitude;
        bool walking = speed > 0.3f && !Airborne && !Sliding;
        moveWeight = Mathf.MoveTowards(moveWeight, walking ? 1f : 0f, dt * 7f);
        crouchWeight = Mathf.MoveTowards(crouchWeight, Crouching ? 1f : 0f, dt * 8f);
        airWeight = Mathf.MoveTowards(airWeight, Airborne ? 1f : 0f, dt * 8f);
        slideWeight = Mathf.MoveTowards(slideWeight, Sliding ? 1f : 0f, dt * 8f);
        runWeight = Mathf.MoveTowards(runWeight, Sprinting && walking ? 1f : 0f, dt * 6f);
        aimWeight = Mathf.SmoothStep(0f, 1f, Aim);

        // Перекидання починається й закінчується плавно, на ногах
        if (Vault >= 0f) vaultProgress = Vault;
        float over = Vault >= 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Min(Vault / 0.3f, (1f - Vault) / 0.25f)) : 0f;
        vaultWeight = Mathf.MoveTowards(vaultWeight, over, dt * 12f);

        // Що швидше падав, то глибше присідає після приземлення
        landTimer -= dt;
        if (Airborne) fallSpeed = Mathf.Max(-Velocity.y, 0f);
        else if (fallSpeed > 2f)
        {
            landImpact = Mathf.Clamp01(fallSpeed / 12f);
            landTimer = LandTime;
        }
        if (!Airborne) fallSpeed = 0f;

        slope = Vector3.Slerp(slope, Airborne ? Vector3.up : GroundNormal, 1f - Mathf.Exp(-14f * dt));

        if (!walking) return;
        float longest = legLength * LongestStride;
        // Короткі ноги перебирають частіше
        float needed = speed * StanceShare(speed) * 0.5f / longest;
        float cadence = Mathf.Max(Mathf.Lerp(1.1f, 3.3f, speed / RunSpeed), Mathf.Min(needed, FastestCadence));
        phase = Mathf.Repeat(phase + cadence * dt, 1f);
        // Поки ступня на землі, вона відходить назад саме так швидко, як іде гравець, тож не ковзає.
        // Качці й курці на бігу не вистачає навіть найчастіших кроків, тому довжину обмежено
        Vector3 wanted = flat * (StanceShare(speed) / cadence * 0.5f);
        stride = Vector3.Lerp(stride, Vector3.ClampMagnitude(wanted, longest), 1f - Mathf.Exp(-14f * dt));
    }

    // Яку частину кроку ступня стоїть на землі. На бігу менше половини, тобто обидві ноги бувають у повітрі
    private static float StanceShare(float speed)
    {
        return Mathf.Lerp(0.6f, 0.38f, speed / RunSpeed);
    }

    private void PoseTorso(float crouch, Vector3 squat)
    {
        float hip = legs[0].Hip.y * squat.y;
        float wave = phase * 2f * Mathf.PI;
        // На кожен крок тулуб раз піднімається, а стегна хитаються з ноги на ногу
        float bob = -Mathf.Cos(wave * 2f) * 0.05f - 0.07f;
        float landing = landTimer > 0f ? Mathf.Sin(landTimer / LandTime * Mathf.PI) * landImpact : 0f;
        float bend = Mathf.Max(CrouchKnees * Mathf.Max(crouch, slideWeight), 0.45f * landing);
        float drop = legs[0].Hip.y * (Mathf.Max(bend, 0.06f * aimWeight) + 0.3f * vaultWeight) - legLength * bob * moveWeight;

        float forward = Mathf.Clamp(Velocity.z * 1.1f, -5f, 10f) * moveWeight - 18f * slideWeight;
        forward += 13f * runWeight + 14f * landing + 6f * airWeight + 22f * vaultWeight;
        // Цілячись, стає боком: ліве плече попереду
        float twist = 24f * aimWeight + Mathf.Sin(wave) * Mathf.Lerp(3f, 9f, runWeight) * moveWeight;
        float side = -Mathf.Clamp(Velocity.x * 0.7f, -5f, 5f) * moveWeight;
        Quaternion lean = Quaternion.Euler(forward, twist, side + Mathf.Sin(wave) * 2f * moveWeight + 48f * vaultWeight);
        // Нахил навколо стегон, щоб ноги не відривалися від тулуба
        Vector3 pivot = Vector3.up * hip;
        torso.localPosition = pivot - lean * pivot + Vector3.down * drop;
        torso.localRotation = lean;
    }

    private void PoseLeg(Leg leg, int index, Vector3 squat)
    {
        float stance = StanceShare(new Vector2(Velocity.x, Velocity.z).magnitude);
        float u = Mathf.Repeat(phase + index * 0.5f, 1f);
        Vector3 step;
        float pitch;
        if (u < stance)
        {
            step = stride * Mathf.Lerp(1f, -1f, u / stance);
            pitch = 0f;
        }
        else
        {
            float swing = (u - stance) / (1f - stance);
            step = stride * Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, swing));
            float lift = Mathf.Sin(swing * Mathf.PI);
            step.y = lift * Mathf.Min(legLength * Mathf.Lerp(0.3f, 0.45f, runWeight), stride.magnitude * 0.6f);
            // Відштовхується носком, а перед землею ступня вирівнюється
            pitch = lift * (1f - swing) * Mathf.Lerp(50f, 80f, runWeight);
        }
        step *= moveWeight;
        pitch *= moveWeight;

        // На злеті одне коліно вгорі, друга нога відштовхнулась назад. Падаючи, обидві тягнуться до землі
        float falling = Mathf.InverseLerp(3f, -5f, Velocity.y);
        Vector3 rising = index == 0 ? new Vector3(0f, 0.6f, 0.4f) : new Vector3(0f, 0.25f, -0.45f);
        Vector3 reaching = index == 0 ? new Vector3(0f, 0.15f, 0.25f) : new Vector3(0f, 0.22f, -0.05f);
        step = Vector3.Lerp(step, Vector3.Lerp(rising, reaching, falling) * legLength, airWeight);
        step = Vector3.Lerp(step, new Vector3(0f, 0.05f, index == 0 ? 0.75f : 0.45f) * legLength, slideWeight);
        // Через огорожу обидві ноги перемахують праворуч від тіла
        var swung = new Vector3(0.75f, 0.5f - index * 0.12f, Mathf.Lerp(-0.6f, 0.7f, vaultProgress) - index * 0.2f);
        step = Vector3.Lerp(step, swung * legLength, vaultWeight);
        pitch = Mathf.Lerp(Mathf.Lerp(pitch, Mathf.Lerp(40f, 5f, falling), airWeight), -25f, slideWeight);
        pitch = Mathf.Lerp(pitch, 30f, vaultWeight);

        Vector3 hip = torso.localPosition + torso.localRotation * Vector3.Scale(leg.Hip, squat);
        Vector3 target = leg.Ankle + step;
        // На схилі одна ступня стоїть вище за іншу
        target.y -= (slope.x * target.x + slope.z * target.z) / Mathf.Max(slope.y, 0.5f);
        Vector3 toFoot = Vector3.ClampMagnitude(target - hip, legLength * 0.999f);
        float distance = Mathf.Max(toFoot.magnitude, Mathf.Abs(leg.Upper - leg.Lower) + 0.001f);
        Vector3 direction = toFoot.normalized;

        // Коліно завжди згинається вперед
        float along = (leg.Upper * leg.Upper - leg.Lower * leg.Lower + distance * distance) / (2f * distance);
        float bend = Mathf.Sqrt(Mathf.Max(0f, leg.Upper * leg.Upper - along * along));
        Vector3 front = Vector3.ProjectOnPlane(new Vector3(0f, 0.25f, 1f), direction).normalized;
        Vector3 knee = hip + direction * along + front * bend;
        Vector3 ankle = hip + direction * distance;

        leg.thigh.localPosition = hip;
        leg.thigh.localRotation = Along(hip - knee);
        leg.shin.localPosition = knee;
        leg.shin.localRotation = Along(knee - ankle);
        leg.foot.localPosition = ankle;
        leg.foot.localRotation = Quaternion.FromToRotation(Vector3.up, slope) * Quaternion.Euler(pitch, 0f, 0f);
    }

    // Поворот, за якого вісь y частини дивиться вздовж up, а перед лишається попереду
    private static Quaternion Along(Vector3 up)
    {
        return Quaternion.LookRotation(Vector3.ProjectOnPlane(new Vector3(0f, 0.25f, 1f), up), up);
    }

    // Згинає руку в лікті так, щоб кисть була в точці target (відносно тулуба)
    private void Reach(Transform upper, Transform lower, Vector3 target, float side)
    {
        Vector3 shoulder = upper.localPosition;
        Vector3 toTarget = Vector3.ClampMagnitude(target - shoulder, armLength * 2f * LongestArm);
        float distance = toTarget.magnitude;
        Vector3 direction = toTarget / distance;

        // Якщо не дістає, рука трохи видовжується
        float stretch = Mathf.Max(1f, distance / (armLength * 1.99f));
        float bone = armLength * stretch;
        float bend = Mathf.Sqrt(Mathf.Max(0f, bone * bone - distance * distance / 4f));
        Vector3 down = Vector3.ProjectOnPlane(new Vector3(side * 0.7f, -1f, -0.4f), direction).normalized;
        Vector3 elbow = shoulder + direction * (distance / 2f) + down * bend;

        upper.localRotation = Quaternion.LookRotation(elbow - shoulder);
        lower.localPosition = elbow;
        lower.localRotation = Quaternion.LookRotation(shoulder + toTarget - elbow);
        upper.localScale = lower.localScale = new Vector3(1f, 1f, stretch);
    }

    // Копія в тій самій позі, якою далі керує фізика. Сама модель лишається для наступного життя
    public Ragdoll MakeRagdoll()
    {
        CharacterModel copy = Instantiate(this, transform.position, transform.rotation);
        copy.transform.localScale = transform.lossyScale;
        copy.enabled = false;
        return copy.LoosenBody();
    }

    private Ragdoll LoosenBody()
    {
        Ragdoll doll = Ragdoll.On(gameObject);
        Rigidbody chest = doll.Add(body, 20f);
        doll.Join(head, chest, 5f, 25f, 25f, 25f);
        doll.Join(tail, chest, 1f, 25f, 25f, 25f);
        LoosenArm(doll, chest, upperArmR, lowerArmR);
        LoosenArm(doll, chest, upperArmL, lowerArmL);
        foreach (Leg leg in legs)
        {
            // Коліна згинаються лише назад, а поза на момент смерті вже могла бути зігнута
            float raised = -Bend(torso, leg.thigh);
            float bent = Bend(leg.thigh, leg.shin);
            Rigidbody thigh = doll.Join(leg.thigh, chest, 5f, 25f + raised, 80f - raised, 30f);
            Rigidbody shin = doll.Join(leg.shin, thigh, 3f, 110f - bent, bent, 4f);
            doll.Join(leg.foot, shin, 1f, 20f, 20f, 10f);
        }
        if (grip.childCount > 0) doll.Drop(grip.GetChild(grip.childCount - 1), 3f);
        return doll;
    }

    private static void LoosenArm(Ragdoll doll, Rigidbody chest, Transform upper, Transform lower)
    {
        Rigidbody arm = doll.Join(upper, chest, 2f, 70f, 70f, 60f);
        doll.Join(lower, arm, 2f, 60f, 60f, 40f);
    }

    // На скільки градусів частина відхилена назад відносно попередньої
    private static float Bend(Transform from, Transform to)
    {
        return Vector3.SignedAngle(from.up, Vector3.ProjectOnPlane(to.up, from.right), from.right);
    }
}