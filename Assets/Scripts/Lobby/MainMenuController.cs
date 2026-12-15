using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    public void SetPlayerName(string newName)
    {
        PlayerData.playerName = newName;
    }

    public void SetTargetIP(string newIP)
    {
        PlayerData.targetIP = newIP;
    }

    public void HostGame()
    {
        PlayerData.isHost = true;
        SceneManager.LoadScene("LobbyScene");
    }

    public void JoinGame()
    {
        PlayerData.isHost = false;
        SceneManager.LoadScene("LobbyScene");
    }
}
