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
        if (questToOffer == null) return;

#if UNITY_EDITOR || UNITY_STANDALONE
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame && playerInRange)
        {
            InteractWithBoard();
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            Vector2 clickPos = Mouse.current.position.ReadValue();
            CheckTap(clickPos);
        }
#endif

#if UNITY_ANDROID || UNITY_IOS
        if (Touchscreen.current != null &&
            Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            Vector2 touchPos = Touchscreen.current.primaryTouch.position.ReadValue();
            CheckTap(touchPos);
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
        else
        {
            QuestEvents.OnQuestOfferRequested?.Invoke(questToOffer);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            playerInRange = true;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            playerInRange = false;
        }
    }

    private void CheckTap(Vector2 screenPos)
    {
        Vector3 worldPos = Camera.main.ScreenToWorldPoint(screenPos);
        Vector2 worldPoint2D = new Vector2(worldPos.x, worldPos.y);

        RaycastHit2D hit = Physics2D.Raycast(worldPoint2D, Vector2.zero);

        if (hit.collider != null && hit.collider.gameObject == gameObject)
        {
            if (playerInRange)
            {
                InteractWithBoard();
                questCanvas.alpha = 1;
                questCanvas.interactable = true;
                questCanvas.blocksRaycasts = true;
            }
        }
    }
}
