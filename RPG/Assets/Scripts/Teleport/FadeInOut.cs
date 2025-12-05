using UnityEngine;
using System.Collections;

public class FadeInOut : MonoBehaviour
{
    public Animator animator;
    public float fadeDuration = 1.5f; // Match this to your animation length

    public IEnumerator FadeIn()
    {
        if (animator != null)
        {
            animator.Play("FadeToWhite");
            yield return new WaitForSeconds(fadeDuration);
        }
    }

    public IEnumerator FadeOut()
    {
        if (animator != null)
        {
            yield return new WaitForSeconds(fadeDuration);
            animator.Play("FadeFromWhite");
            yield return new WaitForSeconds(fadeDuration);
        }
    }
}