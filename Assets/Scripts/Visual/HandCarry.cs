using System;
using UnityEngine;

/// <summary>
/// Carry pose for characters holding something in both hands (the player and the customers).
/// The hands are always under the item's bottom corners, so it rests on them:
///  - facing the camera: the item is in front of the belly, a hand under each bottom corner
///  - facing left / right: CharacterAnimator draws one arm reaching forward; the item's near bottom corner rests
///    on that hand in front of the body
///  - facing away: the item is in front of the chest, hidden by the body; the hands show at the sides
/// Item and hands follow the body's walking bob (CharacterAnimator.BodyBob). Hands use the skin colour.
/// </summary>
public class HandCarry : MonoBehaviour
{
    private Transform item;
    private Action<int> setSorting;
    private float baseScale = 0.7f;
    private SpriteRenderer handL, handR;
    private CharacterAnimator anim;
    private float bob;
    private Shape shape;

    /// <summary>Opaque area of the item's sprite in its local units (pivot at the centre).</summary>
    private struct Shape { public float minX, maxX, minY, bottomMinX, bottomMaxX; }
    private static readonly System.Collections.Generic.Dictionary<Sprite, Shape> shapes = new System.Collections.Generic.Dictionary<Sprite, Shape>();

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
    /// <param name="scale">item size (ClothBase.Size for clothes, so it does not change when picked up)</param>
    public void Carry(Transform t, Action<int> sorting, float scale = 0.7f)
    {
        item = t;
        setSorting = sorting;
        baseScale = scale;
        item.SetParent(transform, false);
        item.localRotation = Quaternion.identity;
        var sr = t.GetComponent<SpriteRenderer>();
        shape = ShapeOf(sr != null ? sr.sprite : null);
    }

    private static Shape ShapeOf(Sprite sp)
    {
        var whole = new Shape { minX = -0.5f, maxX = 0.5f, minY = -0.5f, bottomMinX = -0.4f, bottomMaxX = 0.4f };
        if (sp == null) return whole;
        if (shapes.TryGetValue(sp, out var cached)) return cached;
        var tex = sp.texture;
        if (tex == null || !tex.isReadable) return shapes[sp] = whole;
        var r = sp.rect;
        int w = (int)r.width, h = (int)r.height, x0 = (int)r.x, y0 = (int)r.y;
        int minX = w, maxX = -1, minY = h, bMin = w, bMax = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (tex.GetPixel(x0 + x, y0 + y).a < 0.5f) continue;
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                if (y < minY) { minY = y; bMin = x; bMax = x; }
                else if (y == minY) { bMin = Mathf.Min(bMin, x); bMax = Mathf.Max(bMax, x); }
            }
        if (maxX < 0) return shapes[sp] = whole;
        float ppu = sp.pixelsPerUnit, px = sp.pivot.x, py = sp.pivot.y;
        return shapes[sp] = new Shape
        {
            minX = (minX - px) / ppu, maxX = (maxX + 1 - px) / ppu, minY = (minY - py) / ppu,
            bottomMinX = (bMin - px) / ppu, bottomMaxX = (bMax + 1 - px) / ppu,
        };
    }

    /// <summary>A point on the character's 32 px frame (pixel edges, rows from the top) in local units.</summary>
    private static Vector2 P(float col, float row) => new Vector2((col - 16f) / 24f, (16f - row) / 24f);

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
        if (anim != null && anim.PoseItem(item, baseScale, setSorting)) return;
        float dy;
        if (anim != null) dy = anim.BodyBob;
        else { bob = moving ? bob + Time.deltaTime * 14f : 0f; dy = moving ? -Mathf.Abs(Mathf.Sin(bob)) * 0.04f : 0f; }
        var up = new Vector2(0f, dy);

        int dir; // 0 down, 1 left, 2 right, 3 up (same as CharacterAnimator)
        if (Mathf.Abs(facing.x) > Mathf.Abs(facing.y)) dir = facing.x < 0f ? 1 : 2;
        else dir = facing.y > 0f ? 3 : 0;

        const int front = 12;
        const float px = 1f / 24f;
        float k = baseScale; // the same size as on a table (ClothBase.Size)
        item.localScale = Vector3.one * k;
        switch (dir)
        {
            case 0:
            {
                // bottom edge at the thighs (row 26) so the face stays visible, hands under both bottom corners
                float bottom = P(0, 26).y + dy;
                float cx = -(shape.minX + shape.maxX) * 0.5f * k;
                item.localPosition = new Vector3(cx, bottom - shape.minY * k, 0f);
                var l = new Vector2(cx + shape.bottomMinX * k + px, bottom);
                var r = new Vector2(cx + shape.bottomMaxX * k - px, bottom);
                Hands(true, true, l, r, front + 5);
                setSorting?.Invoke(front);
                break;
            }
            case 1:
            case 2:
            {
                // the arm drawn by CharacterAnimator ends at (19, 22); the hand is just in front of it and the
                // item's near bottom corner rests on it
                float s = dir == 2 ? 1f : -1f;
                var hand = P(16f + s * 5f, 24f) + up;
                float corner = s > 0 ? shape.bottomMinX : shape.bottomMaxX;
                item.localPosition = new Vector3(hand.x - s * px - corner * k, hand.y - shape.minY * k, 0f);
                Hands(dir == 1, dir == 2, hand, hand, front + 5);
                setSorting?.Invoke(front);
                break;
            }
            default:
            {
                // in front of the chest, hidden by the body (smaller so nothing peeks out around the head)
                item.localScale = Vector3.one * baseScale * 0.8f;
                float bottom = P(0, 24).y + dy;
                item.localPosition = new Vector3(0f, bottom - shape.minY * baseScale * 0.8f, 0f);
                Hands(true, true, P(9f, 21f) + up, P(23f, 21f) + up, front - 1);
                setSorting?.Invoke(5);
                break;
            }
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
