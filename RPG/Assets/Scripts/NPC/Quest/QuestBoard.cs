using UnityEngine;
using UnityEngine.InputSystem;

public class QuestBoard : MonoBehaviour
{
    [SerializeField] private QuestSO questToOffer;
    [SerializeField] private QuestSO questToTurnIn;
    [SerializeField] private CanvasGroup questCanvas;

    private bool playerInRange;

    private void Update()
    {
        if (!playerInRange) return;
        if (questToOffer == null && questToTurnIn == null) return;

#if UNITY_EDITOR || UNITY_STANDALONE
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            InteractWithBoard();
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            CheckTap(Mouse.current.position.ReadValue());
        }
#endif

#if UNITY_ANDROID || UNITY_IOS
        if (Touchscreen.current != null &&
            Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            CheckTap(Touchscreen.current.primaryTouch.position.ReadValue());
        }
#endif
    }

    private void InteractWithBoard()
    {
        bool canTurnIn = questToTurnIn != null && QuestEvents.IsQuestComplete?.Invoke(questToTurnIn) == true;
        if (canTurnIn)
        {
            QuestEvents.OnQuestTurnInRequested?.Invoke(questToTurnIn);
        }
        else if (questToOffer != null)
        {
            QuestEvents.OnQuestOfferRequested?.Invoke(questToOffer);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
            playerInRange = true;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
            playerInRange = false;
    }

    private void CheckTap(Vector2 screenPos)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 worldPos = cam.ScreenToWorldPoint(screenPos);
        RaycastHit2D hit = Physics2D.Raycast(new Vector2(worldPos.x, worldPos.y), Vector2.zero);

        if (hit.collider != null && hit.collider.gameObject == gameObject)
        {
            InteractWithBoard();
        }
    }
}
