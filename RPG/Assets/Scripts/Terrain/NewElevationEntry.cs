using UnityEngine;

public class NewElevationEntry : MonoBehaviour
{
    public Collider2D[] mountainColliders;
    public Collider2D[] groundColliders;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.gameObject.tag == "Player")
        {
            foreach (Collider2D mountain in mountainColliders)
            {
                mountain.enabled = false;
            }

            foreach (Collider2D ground in groundColliders)
            {
                ground.enabled = true;
            }

            collision.gameObject.GetComponent<SpriteRenderer>().sortingOrder = 15;
        }
    }
}
