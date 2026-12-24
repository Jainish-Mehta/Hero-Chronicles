using UnityEngine;
using UnityEngine.EventSystems;

public class SimpleJoystick : MonoBehaviour, IDragHandler, IPointerDownHandler, IPointerUpHandler
{
    public RectTransform joystickBG;      // Background of joystick
    public RectTransform joystickHandle;  // Handle of joystick

    [Range(0.2f, 1f)]
    public float handleRange = 0.65f;

    [HideInInspector] public float Horizontal;
    [HideInInspector] public float Vertical;

    private float GetRadius()
    {
        if (joystickBG == null) return 0f;
        return Mathf.Min(joystickBG.rect.width, joystickBG.rect.height) * 0.5f;
    }

    private void OnDisable()
    {
        ResetJoystick();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        float radius = GetRadius();
        if (radius <= 0f) return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            joystickBG, eventData.position, eventData.pressEventCamera, out Vector2 pos))
        {
            Vector2 input = pos / radius;
            if (input.sqrMagnitude > 1f) input.Normalize();

            Horizontal = input.x;
            Vertical = input.y;

            if (joystickHandle != null)
                joystickHandle.anchoredPosition = input * (radius * handleRange);
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        ResetJoystick();
    }

    public void ResetJoystick()
    {
        Horizontal = 0f;
        Vertical = 0f;

        if (joystickHandle != null)
            joystickHandle.anchoredPosition = Vector2.zero;
    }
}