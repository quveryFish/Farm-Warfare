using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Тіло, яким після смерті керує фізика. Частини й суглоби додають CharacterModel та AnimalModel:
// опорна точка кожної частини якраз у суглобі, тому окремого скелета не треба.
public class Ragdoll : MonoBehaviour
{
    // Кулі, камера й перевірка землі цей шар не бачать, тож тіло нікому не заважає
    public const int Layer = 2;

    private readonly List<Rigidbody> bones = new List<Rigidbody>();
    private readonly List<Collider> shapes = new List<Collider>();

    // Тулуб: за ним стежить камера
    public Rigidbody Center => bones[0];

    public static Ragdoll On(GameObject model)
    {
        // Вбитий теж бачить своє тіло
        if (model.TryGetComponent(out ViewerFilter filter))
        {
            filter.enabled = false;
            Destroy(filter);
        }
        foreach (Renderer part in model.GetComponentsInChildren<Renderer>(true))
        {
            part.forceRenderingOff = false;
            part.shadowCastingMode = ShadowCastingMode.On;
        }
        foreach (Transform part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = Layer;
        model.name = "Ragdoll";
        return model.AddComponent<Ragdoll>();
    }

    public Rigidbody Add(Transform part, float mass)
    {
        AddShape(part);
        Rigidbody bone = part.gameObject.AddComponent<Rigidbody>();
        bone.mass = mass;
        bone.angularDamping = 0.6f;
        bone.interpolation = RigidbodyInterpolation.Interpolate;
        bone.collisionDetectionMode = CollisionDetectionMode.Continuous;
        bone.solverIterations = 14;
        // Якщо тіло вже торкалося стіни, його не викидає звідти ривком
        bone.maxDepenetrationVelocity = 3f;
        bones.Add(bone);
        return bone;
    }

    // Кути в градусах від пози на момент смерті: назад, уперед і вбік
    public Rigidbody Join(Transform part, Rigidbody parent, float mass, float back, float forward, float side)
    {
        Rigidbody bone = Add(part, mass);
        CharacterJoint joint = part.gameObject.AddComponent<CharacterJoint>();
        joint.connectedBody = parent;
        // Закріплюємо одразу: сам Unity зробив би це вже після поштовху, і частина відірвалася б
        joint.autoConfigureConnectedAnchor = false;
        joint.anchor = Vector3.zero;
        joint.connectedAnchor = parent.transform.InverseTransformPoint(part.position);
        joint.axis = Vector3.right;
        joint.swingAxis = Vector3.forward;
        joint.lowTwistLimit = new SoftJointLimit { limit = -Mathf.Clamp(back, 0f, 170f) };
        joint.highTwistLimit = new SoftJointLimit { limit = Mathf.Clamp(forward, 0f, 170f) };
        joint.swing1Limit = new SoftJointLimit { limit = side };
        joint.swing2Limit = new SoftJointLimit { limit = side };
        joint.enableProjection = true;
        joint.projectionDistance = 0.01f;
        return bone;
    }

    // Зброя випадає з рук і летить окремо
    public void Drop(Transform item, float mass)
    {
        item.SetParent(transform, true);
        var bounds = new Bounds();
        bool any = false;
        foreach (MeshFilter mesh in item.GetComponentsInChildren<MeshFilter>())
        {
            Bounds part = mesh.sharedMesh.bounds;
            Matrix4x4 toItem = item.worldToLocalMatrix * mesh.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(i & 1, i >> 1 & 1, i >> 2 & 1);
                Vector3 point = toItem.MultiplyPoint3x4(part.min + Vector3.Scale(part.size, corner));
                if (any) bounds.Encapsulate(point);
                else bounds = new Bounds(point, Vector3.zero);
                any = true;
            }
        }
        BoxCollider box = item.gameObject.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = bounds.size;
        Add(item, mass);
    }

    // velocity - як рухався гравець, push - куди його відкинуло, point - куди влучили
    public void Launch(Vector3 velocity, Vector3 push, Vector3 point)
    {
        // Частини перетинаються вже від початку, тож між собою не стикаються
        for (int i = 0; i < shapes.Count; i++)
        for (int k = 0; k < i; k++)
            Physics.IgnoreCollision(shapes[i], shapes[k]);

        // Падає в той бік, куди відкинуло
        Vector3 spin = Vector3.Cross(Vector3.up, push) * 0.7f;
        Vector3 middle = Center.worldCenterOfMass;
        Rigidbody struck = Center;
        foreach (Rigidbody bone in bones)
        {
            bone.linearVelocity = velocity + push + Vector3.Cross(spin, bone.worldCenterOfMass - middle);
            bone.angularVelocity = spin + Random.insideUnitSphere;
            if ((bone.worldCenterOfMass - point).sqrMagnitude < (struck.worldCenterOfMass - point).sqrMagnitude) struck = bone;
        }
        // Легкі частини штовхаємо слабше, інакше вони смикають усе тіло
        struck.AddForceAtPosition(push * Mathf.Min(3f, struck.mass * 0.4f), point, ForceMode.Impulse);
    }

    private void AddShape(Transform part)
    {
        if (part.TryGetComponent(out Collider shape))
        {
            shape.enabled = true;
        }
        else
        {
            // Капсула вздовж найдовшого боку частини
            Bounds bounds = part.GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 size = bounds.size;
            int axis = size.x > size.y && size.x > size.z ? 0 : size.y > size.z ? 1 : 2;
            CapsuleCollider capsule = part.gameObject.AddComponent<CapsuleCollider>();
            capsule.center = bounds.center;
            capsule.direction = axis;
            capsule.height = size[axis];
            capsule.radius = (size[(axis + 1) % 3] + size[(axis + 2) % 3]) * 0.22f;
            shape = capsule;
        }
        shapes.Add(shape);
    }
}
