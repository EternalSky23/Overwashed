using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Helpers to build uGUI in code (no prefabs needed for the prototype).</summary>
public static class UIFactory
{
    public static Canvas CreateCanvas(string name, int sortingOrder = 0)
    {
        var go = new GameObject(name);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
        return canvas;
    }

    public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static Image Panel(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool blockClicks = false)
    {
        var rt = Rect(parent, name, anchorMin, anchorMax, pivot, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = blockClicks;
        return img;
    }

    public static Image Stretch(Transform parent, string name, Color color, bool blockClicks)
    {
        var img = Panel(parent, name, color, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, blockClicks);
        return img;
    }

    public static Text Label(Transform parent, string name, string text, int fontSize, Color color, TextAnchor align,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var rt = Rect(parent, name, anchorMin, anchorMax, pivot, pos, size);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = WorldText.DefaultFont;
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var shadow = rt.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
        shadow.effectDistance = new Vector2(2f, -2f);
        return t;
    }

    /// <summary>Make an Image a rounded 9-slice panel (UI style feedback).</summary>
    public static Image Round(Image img, string sprite = "ui_panel")
    {
        img.sprite = PixelArt.Get(sprite);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 2f; // sprite 16 ppu, border 8 px -> 25 canvas px
        return img;
    }

    /// <summary>Rounded panel, centred on the parent.</summary>
    public static Image Card(Transform parent, string name, Color color, Vector2 pos, Vector2 size, bool blockClicks = true)
    {
        var img = Panel(parent, name, color, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size, blockClicks);
        return Round(img);
    }

    /// <summary>Rounded pixel button with a darker bottom edge, hover grow and click sound.</summary>
    public static Button Button(Transform parent, string label, Vector2 pos, Vector2 size, Color color, UnityAction onClick)
    {
        // bottom "3D" edge
        var edge = Panel(parent, "Edge_" + label, new Color(color.r * 0.55f, color.g * 0.55f, color.b * 0.55f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos + new Vector2(0, -6), size);
        Round(edge, "ui_button");
        var img = Panel(parent, "Button_" + label, color, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size, true);
        Round(img, "ui_button");
        var btn = img.gameObject.AddComponent<Button>();
        var colors = btn.colors;
        colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        colors.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.8f);
        btn.colors = colors;
        btn.onClick.AddListener(() => AudioManager.Play(AudioManager.Sfx.Click, 0.7f));
        btn.onClick.AddListener(onClick);
        img.gameObject.AddComponent<HoverGrow>().Edge = edge.rectTransform;
        Label(img.transform, "Text", label, Mathf.RoundToInt(Mathf.Min(36f, size.y * 0.45f)), Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        return btn;
    }
}

/// <summary>Buttons grow a little under the mouse and press down when clicked.</summary>
public class HoverGrow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public RectTransform Edge;
    /// <summary>Picked with the keyboard: grows like under the mouse (lists where mouse and keys pick the same thing).</summary>
    public bool Selected;
    /// <summary>Called when the mouse comes over it (so a list can move its selection there).</summary>
    public System.Action OnHover;
    private bool hovered;
    private float press;
    private Vector2 basePos;
    private RectTransform rt;
    private Selectable sel;

    private void Awake()
    {
        rt = (RectTransform)transform;
        basePos = rt.anchoredPosition;
        sel = GetComponent<Selectable>();
    }

    /// <summary>The button was moved: this is where it rests.</summary>
    public void SetHome(Vector2 pos)
    {
        if (rt == null) Awake();
        basePos = pos;
    }

    public void OnPointerEnter(PointerEventData e) { if (sel == null || sel.interactable) hovered = true; OnHover?.Invoke(); }
    public void OnPointerExit(PointerEventData e) { hovered = false; press = 0f; }
    public void OnPointerDown(PointerEventData e) { if (sel == null || sel.interactable) press = 4f; }
    public void OnPointerUp(PointerEventData e) { press = 0f; }

    private void Update()
    {
        float target = hovered || Selected ? 1.05f : 1f;
        float s = Mathf.Lerp(rt.localScale.x, target, Time.unscaledDeltaTime * 14f);
        rt.localScale = new Vector3(s, s, 1f);
        rt.anchoredPosition = basePos + new Vector2(0f, -press);
        if (Edge != null)
        {
            Edge.localScale = rt.localScale;
            Edge.gameObject.SetActive(gameObject.activeInHierarchy);
        }
    }

    private void OnDisable() { if (Edge != null) Edge.gameObject.SetActive(false); }
    private void OnEnable() { if (Edge != null) Edge.gameObject.SetActive(true); }
}
