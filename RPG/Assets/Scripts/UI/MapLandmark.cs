using UnityEngine;

public class MapLandmark : MonoBehaviour
{
    public enum LandmarkKind
    {
        Shop,
        Guild,
        Custom
    }

    public LandmarkKind kind = LandmarkKind.Shop;
    public string landmarkName = "Item Shop";
    public Sprite customIcon;
}
