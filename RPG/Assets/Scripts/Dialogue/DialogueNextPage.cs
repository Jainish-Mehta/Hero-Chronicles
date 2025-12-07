using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;

public class DialogueNextPage : MonoBehaviour
{
    public TextMeshProUGUI dialogueText;
    public int currentPage = 1;
    private CanvasGroup dialogueCanvas;

    private void Start()
    {
        dialogueCanvas = dialogueText.GetComponentInParent<CanvasGroup>();
        if (dialogueCanvas == null)
        {
            Debug.LogError("CanvasGroup not found in parent hierarchy.");
        }
    }

    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            if (IsPointerOverText())
            {
                dialogueText.ForceMeshUpdate();
                int totalPages = dialogueText.textInfo.pageCount;

                if (currentPage < totalPages)
                {
                    currentPage++;
                    dialogueText.pageToDisplay = currentPage;
                }
                else
                {
                    dialogueCanvas.alpha = 0;
                    currentPage = 1;
                    dialogueText.pageToDisplay = currentPage;
                    dialogueCanvas.interactable = false;
                    dialogueCanvas.blocksRaycasts = false;
                }
            }
        }
    }

    bool IsPointerOverText()
    {
        PointerEventData pointerData = new PointerEventData(EventSystem.current)
        {
            position = Input.mousePosition
        };

        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointerData, results);

        foreach (RaycastResult result in results)
        {
            if (result.gameObject == dialogueText.gameObject)
                return true;
        }

        return false;
    }
}