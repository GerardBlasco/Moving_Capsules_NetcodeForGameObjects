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
        }

        if (IsServer)
        {
            startGameButton.gameObject.SetActive(true);

            NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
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
            NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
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

        Debug.Log($"Client connected: {clientId}");
        Debug.Log($"Adding player name: {PlayerData.playerName}");

        lobbyPlayers.Add(new LobbyPlayerState(clientId, PlayerData.playerName, false));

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
