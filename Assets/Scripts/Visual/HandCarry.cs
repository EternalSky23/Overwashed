using System;
using UnityEngine;

/// <summary>
/// Makes a character hold something with both hands in front of the body (customers bringing / taking clothes).
/// The item sits at hand height, follows the facing direction, bobs while walking, and two small hands in the
/// character's skin colour are drawn over its edges so it reads as "held", not "stuck to the sprite".
/// Facing away from the camera, the item is carried at the side (behind the body, one hand visible).
/// </summary>
public class HandCarry : MonoBehaviour
{
    private Transform item;
    private Action<int> setSorting;
    private SpriteRenderer handL, handR;
    private float bob;

    public bool IsCarrying => item != null;
    public Transform Item => item;

    public static HandCarry Attach(GameObject character, Color skin)
    {
        var hc = character.AddComponent<HandCarry>();
        hc.handL = MakeHand(character.transform, skin);
        hc.handR = MakeHand(character.transform, skin);
        return hc;
    }

    private static SpriteRenderer MakeHand(Transform parent, Color skin)
    {
        var sr = new GameObject("Hand").AddComponent<SpriteRenderer>();
        sr.transform.SetParent(parent, false);
        sr.sprite = PixelArt.Get("hand");
        sr.color = skin;
        sr.enabled = false;
        return sr;
    }

    /// <param name="sorting">sets the item's sorting order (a cloth has several renderers)</param>
    public void Carry(Transform t, Action<int> sorting)
    {
        item = t;
        setSorting = sorting;
        item.SetParent(transform, false);
        item.localRotation = Quaternion.identity;
    }

    /// <summary>Stop carrying (the item was put down or destroyed elsewhere).</summary>
    public void Drop()
    {
        item = null;
        setSorting = null;
        handL.enabled = handR.enabled = false;
    }

    /// <summary>Call every frame after the character moved.</summary>
    public void Tick(Vector2 facing, bool moving)
    {
        if (item != null && item.parent != transform) Drop(); // someone else took it
        if (item == null)
        {
            if (handL.enabled) handL.enabled = handR.enabled = false;
            return;
        }
        bob = moving ? bob + Time.deltaTime * 14f : 0f;
        float dy = moving ? Mathf.Abs(Mathf.Sin(bob)) * 0.04f : 0f;

        int dir; // 0 down, 1 left, 2 right, 3 up (same as CharacterAnimator)
        if (Mathf.Abs(facing.x) > Mathf.Abs(facing.y)) dir = facing.x < 0f ? 1 : 2;
        else dir = facing.y > 0f ? 3 : 0;

        const int front = 12;
        switch (dir)
        {
            case 0: // facing the camera: item in front of the belly, one hand on each side
                item.localPosition = new Vector3(0f, -0.24f + dy, 0f);
                Hands(true, true, new Vector2(-0.24f, -0.26f + dy), new Vector2(0.24f, -0.26f + dy), front + 4);
                setSorting?.Invoke(front);
                break;
            case 1: // facing left: arms reach forward to the left
                item.localPosition = new Vector3(-0.42f, -0.27f + dy, 0f);
                Hands(true, false, new Vector2(-0.2f, -0.24f + dy), Vector2.zero, front + 4);
                setSorting?.Invoke(front);
                break;
            case 2:
                item.localPosition = new Vector3(0.42f, -0.27f + dy, 0f);
                Hands(false, true, Vector2.zero, new Vector2(0.2f, -0.24f + dy), front + 4);
                setSorting?.Invoke(front);
                break;
            default: // walking away from the camera: carried at the right side so it stays visible
                item.localPosition = new Vector3(0.3f, -0.2f + dy, 0f);
                Hands(false, true, Vector2.zero, new Vector2(0.2f, -0.22f + dy), front + 4);
                setSorting?.Invoke(9);
                break;
        }
    }

    private void Hands(bool l, bool r, Vector2 pl, Vector2 pr, int order)
    {
        handL.enabled = l;
        handR.enabled = r;
        handL.transform.localPosition = pl;
        handR.transform.localPosition = pr;
        handL.sortingOrder = handR.sortingOrder = order;
    }
}
