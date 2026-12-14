using Unity.Netcode;
using UnityEngine;

public class LobbyConnection : MonoBehaviour
{
    private void Start()
    {
        if (PlayerData.isHost)
        {
            NetworkManager.Singleton.StartHost();
        }
        else
        {
            NetworkManager.Singleton.StartClient();
        }
    }
}
