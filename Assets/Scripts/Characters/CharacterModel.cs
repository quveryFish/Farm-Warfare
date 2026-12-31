using UnityEngine;

// Тварина на повний зріст, яка тримає зброю: дихає, крутить головою, махає хвостом.
// Руки самі тягнуться до місць хвату, тому підходить будь-яка зброя.
public class CharacterModel : MonoBehaviour
{
    [SerializeField] private Transform head;
    [SerializeField] private Transform tail;
    [SerializeField] private Transform upperArmR;
    [SerializeField] private Transform lowerArmR;
    [SerializeField] private Transform upperArmL;
    [SerializeField] private Transform lowerArmL;
    [Tooltip("Де знаходиться руків'я зброї і куди вона дивиться")]
    [SerializeField] private Transform grip;

    private WeaponModel weapon;
    private float armLength;
    private Vector3 gripRest;

    private void Awake()
    {
        armLength = Vector3.Distance(upperArmR.localPosition, lowerArmR.localPosition);
        gripRest = grip.localPosition;
    }

    public void Hold(WeaponData data, AttachmentData[] fitted)
    {
        if (weapon != null) Destroy(weapon.Root);
        weapon = new WeaponModel(data, grip);
        weapon.Fit(fitted);
        Animate();
    }

    private void LateUpdate()
    {
        Animate();
    }

    private void Animate()
    {
        float time = Time.time;
        grip.localPosition = gripRest + Vector3.up * (Mathf.Sin(time * 1.8f) * 0.006f);
        head.localRotation = Quaternion.Euler(Mathf.Sin(time * 0.9f) * 2.5f, Mathf.Sin(time * 0.55f) * 9f, Mathf.Sin(time * 0.7f) * 2f);
        tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 3.2f) * 14f, 0f);

        if (weapon == null) return;
        Reach(upperArmR, lowerArmR, weapon.GripR, 1f);
        Reach(upperArmL, lowerArmL, weapon.GripL != null ? weapon.GripL : weapon.GripR, -1f);
    }

    // Згинає руку в лікті так, щоб кисть була в точці target
    private void Reach(Transform upper, Transform lower, Transform target, float side)
    {
        Vector3 shoulder = upper.localPosition;
        Vector3 toTarget = transform.InverseTransformPoint(target.position) - shoulder;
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
}
