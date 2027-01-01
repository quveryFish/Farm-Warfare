using UnityEngine;

// Клубок, з якого там, де впаде, виростає хмара
public class CloudSeed : ThrownShape
{
    private CloudAbility data;
    private Pl_ability owner;

    public static void Launch(CloudAbility data, Pl_ability owner, Rigidbody thrower, Vector3 position, Vector3 velocity)
    {
        CloudSeed seed = Launch<CloudSeed>(thrower, position, velocity, Vector3.one * 0.26f, data.shell);
        seed.data = data;
        seed.owner = owner;
    }

    protected override void Land(Vector3 point) => Cloud.Grow(data, owner, point);
}
