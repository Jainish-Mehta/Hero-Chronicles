using Unity.Netcode.Components;
using UnityEngine;

// This forces the transform to listen to the CLIENT (Owner), not the Server.
[DisallowMultipleComponent]
public class ClientNetworkTransform : NetworkTransform
{
    // This function tells Netcode: "Do not let the Server control this object's position."
    // "Let the Owner (the Player) control it instead."
    protected override bool OnIsServerAuthoritative()
    {
        return false;
    }
}