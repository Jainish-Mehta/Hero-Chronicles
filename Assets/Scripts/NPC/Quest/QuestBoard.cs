using UnityEngine;
using UnityEngine.InputSystem;

public class QuestBoard : MonoBehaviour
{
    [SerializeField] private QuestSO questToOffer;
    [SerializeField] private QuestSO questToTurnIn;
    [SerializeField] private CanvasGroup questCanvas;

    private bool playerInRange;

    public QuestSO QuestToOffer => questToOffer;
    public QuestSO QuestToTurnIn => questToTurnIn;

    public bool HasActiveInteraction()
    {
        QuestManager qm = QuestManager.Instance;
        if (questToTurnIn != null && qm != null && qm.IsQuestAccepted(questToTurnIn) && qm.IsQuestComplete(questToTurnIn))
            return true;

        if (questToOffer != null &&
            questToOffer.questName != "No Quest Available" &&
            (qm == null || (!qm.IsQuestAccepted(questToOffer) && !qm.IsQuestHandedIn(questToOffer))))
            return true;

        return false;
    }

    private void OnDisable()
    {
        InteractPromptUI.UnregisterTarget(this);
    }

    private void Update()
    {
        if (!playerInRange) return;
        if (!HasActiveInteraction()) return;
        if (PauseManager.IsPaused) return;

#if UNITY_EDITOR || UNITY_STANDALONE
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            if (InteractPromptUI.IsCurrentTarget(this))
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
        bool canTurnIn = questToTurnIn != null && QuestEvents.IsQuestComplete != null && QuestEvents.IsQuestComplete.Invoke(questToTurnIn);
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
        {
            playerInRange = true;
            InteractPromptUI.RegisterTarget(
                this,
                InteractPromptUI.PromptKind.QuestBoard,
                () => "QUEST BOARD",
                InteractWithBoard,
                HasActiveInteraction);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            playerInRange = false;
            InteractPromptUI.UnregisterTarget(this);
        }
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