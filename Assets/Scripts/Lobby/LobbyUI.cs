using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class LobbyUI : NetworkBehaviour
{
    [Header("References:")]
    [SerializeField] private LobbyPlayerCard[] lobbyPlayerCards;
    [SerializeField] private Button startGameButton;

    private NetworkList<LobbyPlayerState> lobbyPlayers = new NetworkList<LobbyPlayerState>();

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        Debug.Log($"OnNetworkSpawn {name} {GetInstanceID()}");

        if (IsClient)
        {
            lobbyPlayers.OnListChanged += HandleLobbyPlayerStateChanged;

            SubmitNewPlayerDataServerRpc(PlayerData.playerName);

            Debug.Log("New client's name: " + PlayerData.playerName);
        }

        if (IsServer)
        {
            startGameButton.gameObject.SetActive(true);

            Debug.Log("New server's name: " + PlayerData.playerName);

            NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;

            foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
            {
                HandleClientConnected(client.ClientId);
            }
        }
    }

    public override void OnDestroy()
    {
        lobbyPlayers.OnListChanged -= HandleLobbyPlayerStateChanged;

        if (NetworkManager.Singleton)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
        }
    }

    private bool AllPlayersReady()
    {
        if (lobbyPlayers.Count < 2)
        {
            return false;
        }

        foreach (LobbyPlayerState player in lobbyPlayers)
        {
            if (!player.isReady)
            {
                return false;
            }
        }

        return true;
    }

    private void HandleLobbyPlayerStateChanged(NetworkListEvent<LobbyPlayerState> changeEvent)
    {
        for (int i = 0; i < lobbyPlayerCards.Length; i++)
        {
            if (lobbyPlayers.Count > i)
            {
                lobbyPlayerCards[i].UpdateCard(lobbyPlayers[i]);
            }
            else
            {
                lobbyPlayerCards[i].DisableCard();
            }

            if (IsHost)
            {
                startGameButton.interactable = AllPlayersReady();
            }
        }
    }

    private void HandleClientConnected(ulong clientId)
    {
        Debug.Log($"Client connected: {clientId}");

        foreach (LobbyPlayerState player in lobbyPlayers)
        {
            if (player.clientId == clientId)
            {
                return;
            }
        }

        Debug.Log($"Players count = {lobbyPlayers.Count}");
    }

    private void HandleClientDisconnected(ulong clientId)
    {
        for (int i = 0; i < lobbyPlayers.Count; i++)
        {
            if (lobbyPlayers[i].clientId == clientId)
            {
                lobbyPlayers.RemoveAt(i);
                break;
            }
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ToggleReadyServerRpc(RpcParams rpcParams = default)
    {
        for (int i = 0; i < lobbyPlayers.Count; i++)
        {
            if (lobbyPlayers[i].clientId == rpcParams.Receive.SenderClientId)
            {
                lobbyPlayers[i] = new LobbyPlayerState(lobbyPlayers[i].clientId, lobbyPlayers[i].playerName, !lobbyPlayers[i].isReady);
            }
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void StartGameServerRpc(RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != NetworkManager.Singleton.LocalClientId) return;

        if (!AllPlayersReady()) return;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SubmitNewPlayerDataServerRpc(string playerName, RpcParams rpcParams = default)
    {
        lobbyPlayers.Add(new LobbyPlayerState(rpcParams.Receive.SenderClientId, playerName, false));
    }

    public void OnLeaveClicked()
    {
        
    }

    public void OnReadyClicked()
    {
        ToggleReadyServerRpc();
    }

    public void OnStartClicked()
    {
        StartGameServerRpc();
    }
}
