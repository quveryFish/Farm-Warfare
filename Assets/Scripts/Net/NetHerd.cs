using Unity.Netcode;
using UnityEngine;

// Тварини на карті однакові для всіх: ними керує той, хто створив гру, а решта лише показує.
[RequireComponent(typeof(AnimalHerd))]
public class NetHerd : NetworkBehaviour
{
    private const float SendInterval = 0.1f;

    // Стан усіх тварин одразу: так дешевше, ніж окремий мережевий об'єкт на кожну
    private struct Frame : INetworkSerializable
    {
        public float Time;
        public AnimalState[] Animals;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Time);
            int count = serializer.IsWriter ? Animals.Length : 0;
            serializer.SerializeValue(ref count);
            if (serializer.IsReader) Animals = new AnimalState[Mathf.Clamp(count, 0, 200)];
            for (int i = 0; i < Animals.Length; i++) Animals[i].NetworkSerialize(serializer);
        }
    }

    private readonly SnapshotBuffer<AnimalState[]> frames = new SnapshotBuffer<AnimalState[]>();
    private AnimalHerd herd;
    private float sendTimer;

    private void Awake()
    {
        herd = GetComponent<AnimalHerd>();
    }

    private void Update()
    {
        if (!IsSpawned) return;
        if (!IsServer)
        {
            if (!frames.Sample(Time.unscaledDeltaTime, out AnimalState[] from, out AnimalState[] to, out float t)) return;
            for (int i = 0; i < herd.Animals.Count && i < from.Length && i < to.Length; i++)
                herd.Animals[i].Show(from[i], to[i], t);
            return;
        }

        sendTimer -= Time.unscaledDeltaTime;
        if (sendTimer > 0f || NetworkManager.ConnectedClientsIds.Count < 2) return;
        sendTimer = SendInterval;
        var animals = new AnimalState[herd.Animals.Count];
        for (int i = 0; i < animals.Length; i++) animals[i] = herd.Animals[i].Read();
        FrameRpc(new Frame { Time = Time.realtimeSinceStartup, Animals = animals });
    }

    public void SendHit(int index, float damage, Vector3 point, Vector3 direction) => HitRpc((byte)index, damage, point, direction);
    public void SendStun(int index, float seconds) => StunRpc((byte)index, seconds);
    public void SendBlind(int index, float seconds) => BlindRpc((byte)index, seconds);
    public void SendPush(int index, Vector3 velocity) => PushRpc((byte)index, velocity);

    [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Server)]
    private void FrameRpc(Frame frame)
    {
        frames.Add(frame.Time, frame.Animals);
    }

    [Rpc(SendTo.Server)]
    private void HitRpc(byte index, float damage, Vector3 point, Vector3 direction, RpcParams rpc = default)
    {
        if (index >= herd.Animals.Count) return;
        bool killed = herd.Animals[index].GetComponent<Health>().TakeDamage(damage, point, direction);
        if (killed) KilledRpc(RpcTarget.Single(rpc.Receive.SenderClientId, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    private void KilledRpc(RpcParams rpc)
    {
        if (NetPlayer.Mine != null) NetPlayer.Mine.ConfirmKill();
    }

    [Rpc(SendTo.Server)]
    private void StunRpc(byte index, float seconds)
    {
        if (index < herd.Animals.Count) herd.Animals[index].Stun(seconds);
    }

    [Rpc(SendTo.Server)]
    private void BlindRpc(byte index, float seconds)
    {
        if (index < herd.Animals.Count) herd.Animals[index].Blind(seconds);
    }

    [Rpc(SendTo.Server)]
    private void PushRpc(byte index, Vector3 velocity)
    {
        if (index < herd.Animals.Count) herd.Animals[index].Push(velocity);
    }
}