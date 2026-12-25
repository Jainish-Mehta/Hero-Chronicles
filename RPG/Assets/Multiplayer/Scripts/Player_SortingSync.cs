using Unity.Netcode;
using UnityEngine;

public class Player_SortingSync : NetworkBehaviour
{
    private SpriteRenderer sr;

    [Header("Hierarchy References")]
    [Tooltip("Drag the child object containing your SpriteRenderer here (leave empty if on root).")]
    public Transform visualsChild;

    public NetworkVariable<int> netSortingOrder = new NetworkVariable<int>(
        9,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private bool IsOffline => NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening;

    private void Awake()
    {
        ResolveSpriteRenderer();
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

    private void ResolveSpriteRenderer()
    {
        if (visualsChild != null)
            sr = visualsChild.GetComponent<SpriteRenderer>();

        if (sr == null)
            sr = GetComponent<SpriteRenderer>();

        if (sr == null)
            sr = GetComponentInChildren<SpriteRenderer>();
    }

    private void OnOrderChanged(int previousValue, int newValue)
    {
        UpdateSprite(newValue);
    }

    private void UpdateSprite(int order)
    {
        if (sr == null) ResolveSpriteRenderer();

        if (sr != null)
        {
            sr.sortingOrder = order;
        }
    }

    public void SetSortingOrder(int newOrder)
    {
        if (IsOffline)
        {
            UpdateSprite(newOrder);
            return;
        }

        if (IsServer)
        {
            if (netSortingOrder.Value != newOrder)
                netSortingOrder.Value = newOrder;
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
