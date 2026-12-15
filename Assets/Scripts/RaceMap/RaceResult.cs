using System;
using Unity.Netcode;

/// <summary>
/// Resultado individual de un participante
/// de la carrera.
/// </summary>
public struct RaceResult :
    INetworkSerializable,
    IEquatable<RaceResult>
{
    public ulong ClientId;

    public int Position;

    public float FinishTime;

    public bool Abandoned;

    public RaceResult(
        ulong clientId,
        int position,
        float finishTime,
        bool abandoned)
    {
        ClientId = clientId;
        Position = position;
        FinishTime = finishTime;
        Abandoned = abandoned;
    }

    public void NetworkSerialize<T>(
        BufferSerializer<T> serializer)
        where T : IReaderWriter
    {
        serializer.SerializeValue(ref ClientId);
        serializer.SerializeValue(ref Position);
        serializer.SerializeValue(ref FinishTime);
        serializer.SerializeValue(ref Abandoned);
    }

    public bool Equals(RaceResult other)
    {
        return ClientId == other.ClientId &&
               Position == other.Position &&
               FinishTime.Equals(other.FinishTime) &&
               Abandoned == other.Abandoned;
    }
}