using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LobbyPlayerCard : MonoBehaviour
{
    [Header("Panels:")]
    [SerializeField] private GameObject waitingForPlayerPanel;
    [SerializeField] private GameObject playerDataPanel;

    [Header("Data Display:")]
    [SerializeField] private TMP_Text playerNameText;
    [SerializeField] private Image playerImage;
    [SerializeField] private Toggle readyToggle;

    public void UpdateCard(LobbyPlayerState lobbyPlayerState)
    {
        Debug.Log($"Updating card: {lobbyPlayerState.playerName}");

        playerNameText.text = lobbyPlayerState.playerName.ToString();
        readyToggle.isOn = lobbyPlayerState.isReady;

        waitingForPlayerPanel.SetActive(false);
        playerDataPanel.SetActive(true);
    }

    public void DisableCard()
    {
        waitingForPlayerPanel.SetActive(true);
        playerDataPanel.SetActive(false);
    }
}
