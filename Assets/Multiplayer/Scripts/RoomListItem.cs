using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class RoomListItem : MonoBehaviour
{
    [Header("UI Components")]
    public TMP_Text roomNameText;    // Drag "Name Text" here
    public TMP_Text playerCountText; // Drag "Count Text" here
    public Button joinButton;        // Drag the "Join Button" here

    // The Manager calls this function to fill in the data
    public void Setup(string name, int currentPlayers, int maxPlayers, System.Action onJoinClick)
    {
        // 1. Fill Text
        if (roomNameText != null)
            roomNameText.text = name;

        if (playerCountText != null)
            playerCountText.text = $"{currentPlayers}/{maxPlayers}";

        // 2. Setup Button Click
        if (joinButton != null)
        {
            joinButton.onClick.RemoveAllListeners();
            joinButton.onClick.AddListener(() => onJoinClick());
        }
    }
}