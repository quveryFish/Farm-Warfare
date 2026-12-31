using UnityEngine;

// Модель зброї: рухомі частини та місця, за які її тримають руки.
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

    public readonly GameObject Root;
    public readonly Transform Muzzle;
    public readonly Vector3 Sight;
    public readonly float Length;

    public readonly Part Bolt, Mag, Pump, Cylinder, Rounds, Shell, Trigger, Hammer;
    // Місця для рук. MagGrip - також під барабаном револьвера, Port - вікно для набоїв
    public readonly Transform GripR, GripL, MagGrip, BoltGrip, Port;

    public WeaponModel(GameObject prefab, Transform parent)
    {
        Root = Object.Instantiate(prefab, parent);
        Muzzle = Find("Muzzle");
        Transform sight = Find("Sight");
        Sight = sight != null ? sight.localPosition : Vector3.zero;
        Length = Muzzle != null ? Muzzle.localPosition.z : 0.3f;
        if (Muzzle == null) Muzzle = Root.transform;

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
        MagGrip = Find("MagGrip");
        BoltGrip = Find("BoltGrip");
        Port = Find("Port");

        // Рука рухається разом із тією частиною, яку тримає
        Attach(MagGrip, Mag);
        Attach(BoltGrip, Bolt);
        Attach(GripL, Pump);
        Shell?.Show(false);
    }

    private static void Attach(Transform grip, Part part)
    {
        if (grip != null && part != null) grip.SetParent(part.Transform, true);
    }

    private Part FindPart(string partName)
    {
        Transform found = Find(partName);
        return found != null ? new Part(found) : null;
    }

    private Transform Find(string childName)
    {
        foreach (Transform child in Root.GetComponentsInChildren<Transform>(true))
            if (child.name == childName) return child;
        return null;
    }
}
