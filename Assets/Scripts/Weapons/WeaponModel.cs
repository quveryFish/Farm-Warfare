using System.Collections.Generic;
using UnityEngine;

// Модель зброї: рухомі частини, місця для рук та знімні модифікації.
// Будь-якої частини може не бути, тоді її рух просто пропускається.
public class WeaponModel
{
    // Рухома частина: зсув і поворот відносно свого початкового місця
    public class Part
    {
        private readonly Vector3 restPosition;
        public readonly Transform Transform;

        public Part(Transform transform)
        {
            Transform = transform;
            restPosition = transform.localPosition;
        }

        public Vector3 RestWorld => Transform.parent.TransformPoint(restPosition);

        public void Set(Vector3 move, Vector3 angles)
        {
            Transform.SetLocalPositionAndRotation(restPosition + move, Quaternion.Euler(angles));
        }

        public void Show(bool visible)
        {
            if (Transform.gameObject.activeSelf != visible) Transform.gameObject.SetActive(visible);
        }
    }

    // Змінні магазини, які вже є в моделі зброї
    private static readonly string[] MagazineVariants = { "MagExtended", "MagFast" };

    public readonly GameObject Root;
    public readonly Part Bolt, Mag, Pump, Cylinder, Rounds, Shell, Trigger, Hammer;
    // Місця для рук. MagGrip - також під барабаном револьвера, Port - вікно для набоїв
    public readonly Transform GripR, GripL, BoltGrip, Port;

    private readonly Transform stockMuzzle;
    private readonly Transform stockMagGrip;
    private readonly Transform stockSight;
    private readonly Transform rail;
    private readonly Vector3 stockSightPoint;
    private readonly Vector3 stockMuzzlePoint;
    private readonly Vector3 railPoint;
    private readonly Renderer stockMag;
    private readonly List<GameObject> mounted = new List<GameObject>();

    private Transform lens;
    private Transform reticle;
    private Vector2 lensSize;

    // Залежать від поставлених модифікацій
    public Transform Muzzle { get; private set; }
    public Transform MagGrip { get; private set; }
    public Vector3 Sight { get; private set; }
    public float Length { get; private set; }

    public WeaponModel(WeaponData weapon, Transform parent)
    {
        Root = Object.Instantiate(weapon.model, parent);
        stockMuzzle = Find("Muzzle");
        if (stockMuzzle == null) stockMuzzle = Root.transform;
        stockMuzzlePoint = stockMuzzle == Root.transform ? new Vector3(0f, 0f, 0.3f) : stockMuzzle.localPosition;
        Transform sight = Find("Sight");
        if (sight != null) stockSightPoint = sight.localPosition;
        stockSight = Find("StockSight");
        rail = Find("Rail");
        if (rail != null) railPoint = rail.localPosition;

        Cylinder = FindPart("Cylinder");
        if (Cylinder != null) Find("Rounds").SetParent(Cylinder.Transform, true);
        Rounds = FindPart("Rounds");
        Bolt = FindPart("Bolt");
        Mag = FindPart("Mag");
        Pump = FindPart("Pump");
        Shell = FindPart("Shell");
        Trigger = FindPart("Trigger");
        Hammer = FindPart("Hammer");

        GripR = Find("GripR");
        GripL = Find("GripL");
        stockMagGrip = Find("MagGrip");
        BoltGrip = Find("BoltGrip");
        Port = Find("Port");

        // Рука рухається разом із тією частиною, яку тримає
        Attach(stockMagGrip, Mag);
        Attach(BoltGrip, Bolt);
        Attach(GripL, Pump);
        Shell?.Show(false);

        if (Mag != null) stockMag = Mag.Transform.GetComponent<Renderer>();
        foreach (string variant in MagazineVariants)
        {
            Attach(Find(variant), Mag);
            Attach(Find(variant + "Grip"), Mag);
        }

        // У пістолета приціл стоїть на затворі та їздить разом з ним
        if (weapon.mechanism == WeaponMechanism.Pistol)
        {
            Attach(stockSight, Bolt);
            Attach(rail, Bolt);
        }

        Fit(new AttachmentData[AttachmentData.SlotCount]);
    }

    // Ставить модифікації. fitted - по одній на кожен AttachmentSlot, null - заводська частина
    public void Fit(AttachmentData[] fitted)
    {
        foreach (GameObject old in mounted)
        {
            old.SetActive(false);
            Object.Destroy(old);
        }
        mounted.Clear();

        FitSight(fitted[(int)AttachmentSlot.Sight]);
        FitMuzzle(fitted[(int)AttachmentSlot.Muzzle]);
        FitMagazine(fitted[(int)AttachmentSlot.Magazine]);
    }

    private void FitSight(AttachmentData data)
    {
        Sight = stockSightPoint;
        lens = reticle = null;
        bool custom = data != null && data.model != null && rail != null;
        if (stockSight != null) stockSight.gameObject.SetActive(!custom);
        if (!custom) return;

        Transform optic = Mount(data.model, rail);
        Sight = railPoint + optic.Find("Sight").localPosition;
        lens = Find("Lens", optic);
        reticle = Find("Reticle", optic);
        if (lens != null) lensSize = lens.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
    }

    private void FitMuzzle(AttachmentData data)
    {
        Muzzle = stockMuzzle;
        Length = stockMuzzlePoint.z;
        if (data == null || data.model == null) return;

        Muzzle = Mount(data.model, stockMuzzle).Find("Muzzle");
        Length += Muzzle.localPosition.z;
    }

    private void FitMagazine(AttachmentData data)
    {
        string chosen = data != null ? data.weaponPart : null;
        bool replaced = false;
        MagGrip = stockMagGrip;
        foreach (string variant in MagazineVariants)
        {
            Transform part = Find(variant);
            if (part == null) continue;
            bool use = variant == chosen;
            part.gameObject.SetActive(use);
            if (!use) continue;
            replaced = true;
            Transform grip = Find(variant + "Grip");
            if (grip != null) MagGrip = grip;
        }
        if (stockMag != null) stockMag.enabled = !replaced;
    }

    // Марка коліматора ніби намальована на нескінченності: вона завжди показує туди,
    // куди дивиться ствол, навіть якщо око не по центру скла
    public void AimReticle(Vector3 eye)
    {
        if (reticle == null) return;
        Vector3 point = lens.InverseTransformPoint(eye);
        bool visible = point.z < 0f && Mathf.Abs(point.x) < lensSize.x * 0.95f && Mathf.Abs(point.y) < lensSize.y * 0.95f;
        if (reticle.gameObject.activeSelf != visible) reticle.gameObject.SetActive(visible);
        reticle.localPosition = lens.localPosition + new Vector3(point.x, point.y, -0.001f);
    }

    private Transform Mount(GameObject prefab, Transform place)
    {
        GameObject part = Object.Instantiate(prefab, place);
        part.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        mounted.Add(part);
        return part.transform;
    }

    private static void Attach(Transform child, Part part)
    {
        if (child != null && part != null) child.SetParent(part.Transform, true);
    }

    private Part FindPart(string partName)
    {
        Transform found = Find(partName);
        return found != null ? new Part(found) : null;
    }

    private Transform Find(string childName)
    {
        return Find(childName, Root.transform);
    }

    private static Transform Find(string childName, Transform parent)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            if (child.name == childName) return child;
        return null;
    }
}
