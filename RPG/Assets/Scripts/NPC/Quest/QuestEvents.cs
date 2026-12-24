using System;
using UnityEngine;

public class QuestEvents : MonoBehaviour
{
    public static Action<QuestSO> OnQuestOfferRequested;
    public static Action<QuestSO> OnQuestTurnInRequested;
    public static Action<QuestSO> OnQuestAccepted;
    public static Action<QuestSO> OnQuestCompleted;

    public static Func<QuestSO, bool> IsQuestComplete;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents()
    {
        OnQuestOfferRequested = null;
        OnQuestTurnInRequested = null;
        OnQuestAccepted = null;
        OnQuestCompleted = null;
        IsQuestComplete = null;
    }
}
