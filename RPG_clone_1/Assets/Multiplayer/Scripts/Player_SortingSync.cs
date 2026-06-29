using UnityEngine;
using Unity.Netcode;

public class Player_SortingSync : NetworkBehaviour
{
    private SpriteRenderer sr;

    [Header("Hierarchy References")]
    [Tooltip("Drag the child object containing your SpriteRenderer here.")]
    public Transform visualsChild;

    public NetworkVariable<int> netSortingOrder = new NetworkVariable<int>(
        9,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private void Awake()
    {
        // 1. Try to find the SpriteRenderer on the visualsChild if assigned
        if (visualsChild != null)
        {
            sr = visualsChild.GetComponent<SpriteRenderer>();
        }

        // 2. Fallback: Search all children if visualsChild wasn't assigned
        if (sr == null)
        {
            sr = GetComponentInChildren<SpriteRenderer>();
        }
    }

    public override void OnNetworkSpawn()
    {
        netSortingOrder.OnValueChanged += OnOrderChanged;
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
        // Ensure we have the reference, specifically looking at the child
        if (sr == null && visualsChild != null) sr = visualsChild.GetComponent<SpriteRenderer>();

        if (sr != null)
        {
            sr.sortingOrder = order;
            Debug.Log($"[Sync] Updated {name} Visuals Sorting Order to {order}");
        }
    }

    public void SetSortingOrder(int newOrder)
    {
        if (IsServer)
        {
            if (netSortingOrder.Value != newOrder)
            {
                netSortingOrder.Value = newOrder;
            }
        }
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