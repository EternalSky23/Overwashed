using UnityEngine;
using UnityEngine.UI;

/// <summary>Blackens the gameplay view and cuts a small opening around each local player.</summary>
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(RawImage))]
internal sealed class BlackoutMask : MonoBehaviour
{
    private const float Radius = 1.4f;
    private static readonly int FirstSpot = Shader.PropertyToID("_Spotlight1");
    private static readonly int SecondSpot = Shader.PropertyToID("_Spotlight2");
    private static readonly int Aspect = Shader.PropertyToID("_ScreenAspect");

    private Material mask;

    internal static BlackoutMask Create(Transform parent)
    {
        // Above gameplay and its HUD, below the pause and result menus built after it.
        var rect = UIFactory.Rect(parent, "Blackout lighting", Vector2.zero, Vector2.one,
            Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
        var view = rect.gameObject.AddComponent<BlackoutMask>();
        rect.gameObject.SetActive(false);
        return view;
    }

    private void Awake()
    {
        var image = GetComponent<RawImage>();
        image.color = Color.black;
        image.raycastTarget = false;
        var shader = Resources.Load<Shader>("BlackoutMask");
        if (shader == null || !shader.isSupported) return;

        mask = new Material(shader);
        image.material = mask;
    }

    private void LateUpdate()
    {
        var camera = Camera.main;
        if (mask == null || Screen.width <= 0 || Screen.height <= 0) return;

        mask.SetFloat(Aspect, (float)Screen.width / Screen.height);
        mask.SetVector(FirstSpot, ProjectSpot(camera, 0));
        mask.SetVector(SecondSpot, ProjectSpot(camera, 1));
    }

    private static Vector4 ProjectSpot(Camera camera, int index)
    {
        var players = PlayerController.All;
        if (camera == null || index >= players.Count || players[index] == null) return Vector4.zero;

        var center = players[index].transform.position + Vector3.up * 0.12f;
        var pixel = camera.WorldToScreenPoint(center);
        if (pixel.z <= 0f) return Vector4.zero;

        float radius = camera.WorldToScreenPoint(center + Vector3.up * Radius).y - pixel.y;
        return new Vector4(pixel.x / Screen.width, pixel.y / Screen.height, radius / Screen.height, 0f);
    }

    private void OnDestroy()
    {
        if (mask != null) Destroy(mask);
    }
}
