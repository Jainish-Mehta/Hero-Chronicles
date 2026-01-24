using UnityEngine;
using System.Collections;

public class FadeInOut : MonoBehaviour
{
    public Animator animator;
    public float fadeDuration = 1.5f;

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
            Debug.Log("Animator Null");
            yield return new WaitForSeconds(fadeDuration);
            if(animator != null)
            {
                animator.Play("FadeFromWhite");
            }
            yield return new WaitForSeconds(fadeDuration);
        }
    }
}