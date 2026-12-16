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
    [SerializeField] private RawImage playerImage;
    [SerializeField] private Toggle readyToggle;

    private RenderTexture renderTexture;
    private Camera previewCamera;

    public void UpdateCard(LobbyPlayerState lobbyPlayerState, PlayerIdentity player)
    {
        Debug.Log($"Updating card: {lobbyPlayerState.playerName}");

        playerNameText.text = lobbyPlayerState.playerName.ToString();
        readyToggle.isOn = lobbyPlayerState.isReady;
        CreateRenderTexture(player);

        waitingForPlayerPanel.SetActive(false);
        playerDataPanel.SetActive(true);
    }

    private void CreateRenderTexture(PlayerIdentity player)
    {
        renderTexture = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32);

        previewCamera = player.GetSelfCamera();

        renderTexture.name = "CharacterPreview_RT";

        renderTexture.Create();

        previewCamera.targetTexture = renderTexture;

        playerImage.texture = renderTexture;
    }

    public void DisableCard()
    {
        waitingForPlayerPanel.SetActive(true);
        playerDataPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (previewCamera != null)
            previewCamera.targetTexture = null;

        if (playerImage != null)
            playerImage.texture = null;

        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
        }
    }
}
