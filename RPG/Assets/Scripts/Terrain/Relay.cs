using UnityEngine;

public class Relay : MonoBehaviour
{
    public enum ZoneType { Outer, Middle, Inner }
    public ZoneType zone;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            ElevationController.Instance.OnZoneTriggered(zone); // full toggle logic
        }
        else if (collision.CompareTag("Enemy"))
        {
            ElevationController.Instance.UpdateEnemySorting(); // just update sorting
        }
    }
}
