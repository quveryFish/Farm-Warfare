using UnityEngine;

// Одна рука: кисть із пальцями та передпліччя, що тягнеться до ліктя за межами екрана.
// Модель - права рука, ліва виходить дзеркальним відображенням.
// Пальців може бути менше чотирьох (копита), але вказівний Index1-3 є завжди.
// Усі положення задаються в просторі камери.
public class WeaponHand
{
    private const float BlendTime = 0.16f;
    private static readonly string[] FingerNames = { "Index", "Middle", "Ring", "Little" };
    // Кут кожної фаланги у стиснутій руці
    private static readonly float[] ClosedAngles = { 62f, 75f, 45f };
    private static readonly float[] TriggerAngles = { 12f, 48f, 30f };

    private readonly Transform hand;
    private readonly Transform forearm;
    private readonly Transform[,] fingers = new Transform[4, 3];
    private readonly Transform[] thumb = new Transform[2];
    private readonly Vector3 wrist;
    private readonly Vector3 elbow;
    private readonly float forearmLength;

    private Pose pose;
    private float curl = 1f;
    private bool rebase;
    private Vector3 offset;
    private Quaternion turn = Quaternion.identity;
    private float blend;

    public Pose Pose => pose;

    public WeaponHand(GameObject prefab, Transform parent, bool left, Vector3 elbow)
    {
        this.elbow = elbow;
        hand = Object.Instantiate(prefab, parent).transform;
        hand.name = left ? "LeftHand" : "RightHand";

        for (int f = 0; f < FingerNames.Length; f++)
            for (int i = 0; i < 3; i++)
                fingers[f, i] = Find(FingerNames[f] + (i + 1), f == 0);
        for (int i = 0; i < 2; i++) thumb[i] = Find("Thumb" + (i + 1));

        forearm = Find("Forearm");
        wrist = hand.InverseTransformPoint(forearm.position);
        if (left) wrist.x = -wrist.x;
        forearmLength = Length(forearm);
        forearm.SetParent(parent, false);
        if (left) hand.localScale = new Vector3(-1f, 1f, 1f);
    }

    // Рука плавно перейде в нову дію з того місця, де вона зараз
    public void StartBlend()
    {
        rebase = true;
    }

    public void SkipBlend()
    {
        rebase = false;
        blend = 0f;
    }

    // onTrigger: 0 - вказівний палець разом з іншими, 1 - лежить на гачку
    public void Solve(Pose target, float targetCurl, float onTrigger, float triggerPull, float dt)
    {
        if (rebase)
        {
            rebase = false;
            blend = 1f;
            offset = pose.position - target.position;
            turn = pose.rotation * Quaternion.Inverse(target.rotation);
        }
        blend = Mathf.MoveTowards(blend, 0f, dt / BlendTime);
        float weight = Mathf.SmoothStep(0f, 1f, blend);
        pose.position = target.position + offset * weight;
        pose.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * target.rotation;
        curl = Mathf.Lerp(curl, targetCurl, 1f - Mathf.Exp(-22f * dt));

        hand.SetLocalPositionAndRotation(pose.position, pose.rotation);

        for (int f = 0; f < FingerNames.Length; f++)
            for (int i = 0; i < 3; i++)
            {
                if (fingers[f, i] == null) continue;
                float angle = ClosedAngles[i] * curl;
                if (f == 0) angle = Mathf.Lerp(angle, TriggerAngles[i] + triggerPull * 14f, onTrigger);
                fingers[f, i].localRotation = Quaternion.Euler(angle, 0f, 0f);
            }
        // Великий палець обгортає руків'я з іншого боку
        thumb[0].localRotation = Quaternion.Euler(Mathf.Lerp(12f, 58f, curl), Mathf.Lerp(-35f, -8f, curl), 0f);
        thumb[1].localRotation = Quaternion.Euler(Mathf.Lerp(8f, 25f, curl), Mathf.Lerp(0f, 20f, curl), 0f);

        Vector3 joint = pose.position + pose.rotation * wrist;
        forearm.SetLocalPositionAndRotation(joint, Quaternion.LookRotation(joint - elbow, pose.rotation * Vector3.up));
        // Далеко витягнута рука довшає до ліктя, інакше на екрані видно обрізаний край
        forearm.localScale = new Vector3(1f, 1f, Mathf.Max(1f, (joint - elbow).magnitude / forearmLength));
    }

    // Від зап'ястя назад уздовж осі Z
    private static float Length(Transform arm)
    {
        float length = 0.01f;
        foreach (MeshFilter part in arm.GetComponentsInChildren<MeshFilter>())
        {
            Bounds box = part.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1));
                length = Mathf.Max(length, -arm.InverseTransformPoint(part.transform.TransformPoint(corner)).z);
            }
        }
        return length;
    }

    private Transform Find(string childName, bool required = true)
    {
        foreach (Transform child in hand.GetComponentsInChildren<Transform>())
            if (child.name == childName) return child;
        if (!required) return null;
        throw new MissingReferenceException("The hand model has no part " + childName);
    }
}
