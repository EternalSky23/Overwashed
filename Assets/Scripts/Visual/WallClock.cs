using UnityEngine;

/// <summary>
/// A clock on the wall whose hands show the shop's time of day (GameManager.ShopHours: the round runs from opening
/// to closing time), the same time as the HUD clock.
/// </summary>
public class WallClock : MonoBehaviour
{
    private Transform hour, minute;

    public static WallClock Create(Vector2 pos)
    {
        var face = new GameObject("WallClock").AddComponent<SpriteRenderer>();
        face.sprite = PixelArt.Get("deco_clock");
        face.sortingOrder = -98;
        face.transform.position = pos;
        var c = face.gameObject.AddComponent<WallClock>();
        c.hour = Hand(face.transform, "clock_hand_h", -97);
        c.minute = Hand(face.transform, "clock_hand_m", -96);
        c.Update();
        return c;
    }

    private static Transform Hand(Transform face, string sprite, int order)
    {
        var sr = new GameObject(sprite).AddComponent<SpriteRenderer>();
        sr.sprite = PixelArt.Get(sprite);
        sr.sortingOrder = order;
        sr.transform.SetParent(face, false);
        return sr.transform;
    }

    private void Update()
    {
        float h = GameManager.Instance != null ? GameManager.Instance.ShopHours : GameData.Balance.openHour;
        // clockwise from 12: the hour hand goes round once in 12 hours, the minute hand once an hour
        hour.localRotation = Quaternion.Euler(0f, 0f, -(h % 12f) / 12f * 360f);
        minute.localRotation = Quaternion.Euler(0f, 0f, -(h % 1f) * 360f);
    }
}
