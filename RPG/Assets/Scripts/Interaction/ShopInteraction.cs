using UnityEngine;

public class ShopInteraction : MonoBehaviour
{
    public CanvasGroup shopButtonCanvas;

    private void OnCollisionEnter2D(Collision2D other)
    {
        if (other.collider.CompareTag("Player"))
        {
            shopButtonCanvas.alpha = 1;
            shopButtonCanvas.interactable = true;
            shopButtonCanvas.blocksRaycasts = true;
        }
    }

    private void OnCollisionExit2D(Collision2D other)
    {
        if (other.collider.CompareTag("Player"))
        {
            shopButtonCanvas.alpha = 0;
            shopButtonCanvas.interactable = false;
            shopButtonCanvas.blocksRaycasts = false;
        }
    }
}
