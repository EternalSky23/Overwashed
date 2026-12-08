using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Everyone who walks around (player, staff, customers, kids):
///  - draw order: each character is one SortingGroup (body, head, hands, what they carry, labels), and the one
///    lower on screen (nearer the camera) is drawn in front. Groups use orders 12.. so they stay above stations
///    and the clothes on them, and below the HUD-like world texts.
///  - personal space: NPCs that walk keep a little distance from the others (Avoid).
/// </summary>
public class Crowd : MonoBehaviour
{
    private const int BaseOrder = 12;
    /// <summary>How close two characters may come (their feet), in units.</summary>
    public const float Space = 0.6f;

    private static readonly List<(Transform t, SortingGroup g)> members = new List<(Transform, SortingGroup)>();
    private static Crowd instance;

    public static void Register(GameObject go)
    {
        if (instance == null)
        {
            instance = new GameObject("Crowd").AddComponent<Crowd>();
            DontDestroyOnLoad(instance.gameObject);
        }
        var g = go.GetComponent<SortingGroup>();
        if (g == null) g = go.AddComponent<SortingGroup>();
        g.sortingOrder = BaseOrder;
        members.Add((go.transform, g));
    }

    /// <summary>A step from 'pos' to 'next', bent away from anyone standing too close (not 'self'). Near the
    /// goal it stops bending, so someone can always reach their spot (a line spot, a station).</summary>
    public static Vector2 Avoid(Transform self, Vector2 next, Vector2 goal)
    {
        if ((goal - next).sqrMagnitude < Space * Space) return next;
        Vector2 push = Vector2.zero;
        foreach (var m in members)
        {
            if (m.t == null || m.t == self || !m.t.gameObject.activeInHierarchy) continue;
            Vector2 d = next - (Vector2)m.t.position;
            float dist = d.magnitude;
            if (dist >= Space) continue;
            // straight on top of someone: step sideways
            Vector2 dir = dist > 0.001f ? d / dist : Vector2.right;
            push += dir * (Space - dist);
        }
        return next + push * Mathf.Clamp01(Time.deltaTime * 10f);
    }

    private void LateUpdate()
    {
        members.RemoveAll(m => m.t == null);
        // higher on screen = further back = drawn first
        members.Sort((a, b) => b.t.position.y.CompareTo(a.t.position.y));
        for (int i = 0; i < members.Count; i++) members[i].g.sortingOrder = BaseOrder + i;
    }
}
