using UnityEngine;
using UnityEngine.EventSystems;

public class SimpleJoystick : MonoBehaviour, IDragHandler, IPointerDownHandler, IPointerUpHandler
{
    public RectTransform joystickBG;      // Background of joystick
    public RectTransform joystickHandle;  // Handle of joystick

    [HideInInspector] public float Horizontal;
    [HideInInspector] public float Vertical;

    private float radius;

    private void Start()
    {
        if (joystickBG != null)
            radius = joystickBG.sizeDelta.x / 2;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        Vector2 pos;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(joystickBG, eventData.position, eventData.pressEventCamera, out pos))
        {
            pos.x /= radius;
            pos.y /= radius;

            Vector2 input = new Vector2(pos.x, pos.y);
            if (input.magnitude > 1) input.Normalize();

            Horizontal = input.x;
            Vertical = input.y;

            if (joystickHandle != null)
                joystickHandle.anchoredPosition = new Vector2(Horizontal * radius, Vertical * radius);
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        Horizontal = 0;
        Vertical = 0;

        if (joystickHandle != null)
            joystickHandle.anchoredPosition = Vector2.zero;
    }
}
