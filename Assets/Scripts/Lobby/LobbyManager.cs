using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LobbyManager : MonoBehaviour
{
    [SerializeField] private GameObject playerPrefab;

    private void Start()
    {
        DontDestroyOnLoad(gameObject);

        var transport = NetworkManager.Singleton.GetComponent<Unity.Netcode.Transports.UTP.UnityTransport>();

        if (PlayerData.isHost)
        {
            if (transport != null)
            {
                transport.SetConnectionData(GetLocalIPAdress(), 7777, "0.0.0.0");
                Debug.Log("Host's IP: " + GetLocalIPAdress());
            }

            NetworkManager.Singleton.StartHost();
        }
        else
        {
            if (transport != null)
            {
                transport.SetConnectionData(PlayerData.targetIP, 7777);
                transport.ConnectTimeoutMS = 1000;
                transport.MaxConnectAttempts = 8;

                Debug.Log("Trying to connect to IP: " + PlayerData.targetIP);
            }

            NetworkManager.Singleton.StartClient();
        }

        NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += OnSceneLoaded;
        NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
    }

    private void OnClientDisconnected(ulong clientId)
    {
        Debug.Log("Se ha entrado en client disconnected");

        if (NetworkManager.Singleton.IsServer) return;

        Debug.Log("El cliente desconectado no es servidor");

        if (clientId == NetworkManager.ServerClientId) return;

        Debug.Log("El id del cliente no es el mismo que el id del servidor");

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            NetworkManager.Singleton.Shutdown();
        }

        Debug.LogWarning("HOST DESCONECTADO. Volviendo a MainScene.");

        SceneManager.LoadScene("MainScene");
    }

    private void OnDestroy()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
        {
            NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= OnSceneLoaded;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    private void OnSceneLoaded(string sceneName, LoadSceneMode mode, List<ulong> clientsIds, List<ulong> clientsTimedOut)
    {
        if (!NetworkManager.Singleton.IsServer) return;

        if (sceneName != "TestScene") return;

        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            SpawnPlayers(clientId);
        }
    }

    private void SpawnPlayers(ulong clientId)
    {
        GameObject player = Instantiate(playerPrefab);

        player.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId);
    }

    private string GetLocalIPAdress()
    {
        try
        {
            var host = System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName());

            foreach (var ip in host.AddressList)
            {
                if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    string ipString = ip.ToString();

                    if (!ipString.StartsWith("127."))
                    {
                        return ipString;
                    }
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"No se pudo obtener la IP local: {e.Message}");
        }

        return "127.0.0.1";
    }
}
