using UnityEngine;

public class QuestLogUI : MonoBehaviour
{
    [SerializeField] private NewQuestManager newQuestManager;

    public void HandleQuestClicked(QuestSO questSO)
    {
        Debug.Log($"===Clicked Quest: {questSO.questName}===");

        foreach(var objective in questSO.objectives)
        {
            //Debug.Log(questSO.objectives);
            newQuestManager.UpdateObjectiveProgress(questSO, objective);
            Debug.Log($"Objective: {objective.description}=> {newQuestManager.GetProgressText(questSO,objective)}");
        }
    }
}
