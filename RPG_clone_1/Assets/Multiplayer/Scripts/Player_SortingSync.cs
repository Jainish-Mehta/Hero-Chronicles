using UnityEngine;
using Unity.Netcode;

public class Player_SortingSync : NetworkBehaviour
{
    private SpriteRenderer sr;

    public NetworkVariable<int> netSortingOrder = new NetworkVariable<int>(
        9, // Default value
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    public override void OnNetworkSpawn()
    {
        // 1. Listen for future changes
        netSortingOrder.OnValueChanged += OnOrderChanged;

        // 2. CRITICAL FIX: Force update visuals RIGHT NOW for the current state
        // This ensures that if the Host is ALREADY on the mountain, 
        // the Client sees it immediately when they join.
        UpdateSprite(netSortingOrder.Value);
    }

    public override void OnNetworkDespawn()
    {
        netSortingOrder.OnValueChanged -= OnOrderChanged;
    }

    private void OnOrderChanged(int previousValue, int newValue)
    {
        UpdateSprite(newValue);
    }

    private void UpdateSprite(int order)
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>(); // Double check safety
        if (sr != null)
        {
            sr.sortingOrder = order;
            Debug.Log($"[Sync] Updated {name} Sorting Order to {order}");
        }
    }

    // --- LOGIC TO UPDATE THE VARIABLE ---
    public void SetSortingOrder(int newOrder)
    {
        // 1. If Server (Host) hits the trigger
        if (IsServer)
        {
            if (netSortingOrder.Value != newOrder)
            {
                netSortingOrder.Value = newOrder;
            }
        }
        // 2. If Client hits the trigger (Prediction)
        else if (IsOwner)
        {
            RequestOrderChangeRpc(newOrder);
        }
    }

    [Rpc(SendTo.Server)]
    private void RequestOrderChangeRpc(int newOrder)
    {
        netSortingOrder.Value = newOrder;
    }
}