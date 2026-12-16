using System;
using Unity.Collections;
using Unity.Netcode;

public struct LobbyPlayerState : INetworkSerializable, IEquatable<LobbyPlayerState>
{
    public ulong clientId;
    public FixedString32Bytes playerName;
    public bool isReady;

    public int totalScore;
    public float totalTime;

    public LobbyPlayerState(ulong clientId, FixedString32Bytes playerName, bool isReady)
    {
        this.clientId = clientId;
        this.playerName = playerName;
        this.isReady = isReady;

        totalScore = 0;
        totalTime = 0;
    }

    public void AddScore(int score)
    {
        totalScore += score;
    }

    public void AddTime(float time)
    {
        totalTime += time;
    }

    public bool Equals(LobbyPlayerState other)
    {
        return clientId == other.clientId && playerName == other.playerName && isReady == other.isReady;
    }

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref clientId);
        serializer.SerializeValue(ref playerName);
        serializer.SerializeValue(ref isReady);
    }
}
