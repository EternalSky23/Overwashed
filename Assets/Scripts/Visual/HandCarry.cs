using System;
using UnityEngine;

/// <summary>
/// Carry pose for characters holding something in both hands (the player and the customers).
///  - facing the camera: the item is held in front of the belly, a hand on each side of it
///  - facing left / right: the character sprite switches to a pose with the arm reaching forward
///    (CharacterAnimator.Carrying) and the item hangs from that hand in front of the body
///  - facing away: the item is in front of them, so it peeks out on both sides behind the body
/// The item bobs while walking. Hands use the character's skin colour.
/// </summary>
public class HandCarry : MonoBehaviour
{
    private Transform item;
    private Action<int> setSorting;
    private float baseScale = 0.7f;
    private SpriteRenderer handL, handR;
    private CharacterAnimator anim;
    private float bob;

    public bool IsCarrying => item != null;
    public Transform Item => item;

    public static HandCarry Attach(GameObject character, Color skin, CharacterAnimator animator = null)
    {
        var hc = character.AddComponent<HandCarry>();
        hc.handL = MakeHand(character.transform, skin);
        hc.handR = MakeHand(character.transform, skin);
        hc.anim = animator;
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
    /// <param name="scale">item size when held facing away; front / side views use 80 % of it</param>
    public void Carry(Transform t, Action<int> sorting, float scale = 0.7f)
    {
        item = t;
        setSorting = sorting;
        baseScale = scale;
        item.SetParent(transform, false);
        item.localRotation = Quaternion.identity;
    }

    /// <summary>Stop carrying (the item was put down or destroyed elsewhere).</summary>
    public void Drop()
    {
        item = null;
        setSorting = null;
        handL.enabled = handR.enabled = false;
        if (anim != null) anim.Carrying = false;
    }

    /// <summary>Call every frame after the character moved.</summary>
    public void Tick(Vector2 facing, bool moving)
    {
        if (item != null && item.parent != transform) Drop(); // someone else took it
        if (anim != null) anim.Carrying = item != null;
        if (item == null)
        {
            if (handL.enabled) handL.enabled = handR.enabled = false;
            return;
        }
        bob = moving ? bob + Time.deltaTime * 14f : 0f;
        float dy = moving ? Mathf.Abs(Mathf.Sin(bob)) * 0.035f : 0f;

        int dir; // 0 down, 1 left, 2 right, 3 up (same as CharacterAnimator)
        if (Mathf.Abs(facing.x) > Mathf.Abs(facing.y)) dir = facing.x < 0f ? 1 : 2;
        else dir = facing.y > 0f ? 3 : 0;

        const int front = 12;
        float small = baseScale * 0.8f;
        float half = small * 0.5f; // held items are about one unit wide at scale 1
        switch (dir)
        {
            case 0:
                item.localScale = Vector3.one * small;
                item.localPosition = new Vector3(0f, -0.28f + dy, 0f);
                Hands(true, true, new Vector2(-half + 0.02f, -0.3f + dy), new Vector2(half - 0.02f, -0.3f + dy), front + 4);
                setSorting?.Invoke(front);
                break;
            case 1:
            case 2:
                // the generated side pose has its hand at pixel (22, 20.5) of the 32 px frame
                float s = dir == 2 ? 1f : -1f;
                item.localScale = Vector3.one * small;
                item.localPosition = new Vector3(s * (0.25f + half * 0.85f), -0.24f + dy, 0f);
                var hand = new Vector2(s * 0.25f, -0.19f + dy);
                Hands(dir == 1, dir == 2, hand, hand, front + 4);
                setSorting?.Invoke(front);
                break;
            default:
                item.localScale = Vector3.one * baseScale;
                item.localPosition = new Vector3(0f, -0.12f + dy, 0f);
                Hands(false, false, Vector2.zero, Vector2.zero, 0);
                setSorting?.Invoke(5);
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
