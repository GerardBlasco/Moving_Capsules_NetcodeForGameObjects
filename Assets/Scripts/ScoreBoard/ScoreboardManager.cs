using UnityEngine;
using System.Collections.Generic;
using Unity.Netcode;

public class ScoreboardManager : NetworkBehaviour
{
    private static NetworkList<LobbyPlayerState> registeredPlayers = new NetworkList<LobbyPlayerState>();

    public static void RegisterPlayer(LobbyPlayerState newPlayer)
    {
        if (!NetworkManager.Singleton.IsServer) return;

        Debug.Log("Player registered on ScoreboardManager");

        registeredPlayers.Add(newPlayer);
    }

    public static void UpdatePlayerScore(ulong clientId, int score, float time = 0f)
    {
        if (!NetworkManager.Singleton.IsServer) return;

        foreach (LobbyPlayerState player in registeredPlayers)
        {
            if (player.clientId == clientId)
            {
                player.AddScore(score);
                player.AddTime(time);

                Debug.Log("Se ha actualizado la score del player: " + player.playerName);

                return;
            }
        }
    }
}
