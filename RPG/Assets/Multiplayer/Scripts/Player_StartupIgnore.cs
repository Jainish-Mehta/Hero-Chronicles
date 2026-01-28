using UnityEngine;
using Unity.Netcode;

public class Player_StartupIgnore : NetworkBehaviour
{
    // Tags allow us to find the walls without dragging them 100 times
    public string boundaryTag = "Boundary";

    public override void OnNetworkSpawn()
    {
        if (!IsOwner) return;

        Collider2D[] myColliders = GetComponents<Collider2D>();
        GameObject[] walls = GameObject.FindGameObjectsWithTag(boundaryTag);

        foreach (Collider2D myCol in myColliders)
        {
            if (myCol.isTrigger) continue; // Don't worry about attack triggers

            foreach (GameObject wall in walls)
            {
                Collider2D wallCol = wall.GetComponent<Collider2D>();
                if (wallCol == null) wallCol = wall.GetComponent<CompositeCollider2D>();

                if (wallCol != null)
                {
                    // TRUE = IGNORE (Walk through wall)
                    Physics2D.IgnoreCollision(myCol, wallCol, true);
                }
            }
        }
    }
}