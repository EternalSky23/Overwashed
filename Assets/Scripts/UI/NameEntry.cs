using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// "NEW BEST!" pop-up over the result screen: type a name for the record (shown on the day's card in Choose a Day).
/// Enter or OK saves it, Esc / Skip leaves the record without a name. The last name typed is filled in next time.
/// </summary>
public class NameEntry : MonoBehaviour
{
    private const string LastNameKey = "overwashed_last_name";
    public const int MaxLength = 12;

    private InputField field;
    private Action<string> done;
    private bool closed;

    public static bool IsOpen { get; private set; }

    public static NameEntry Show(Transform parent, string what, Action<string> onDone)
    {
        var dim = UIFactory.Stretch(parent, "NameEntry", new Color(0.05f, 0.04f, 0.08f, 0.75f), true);
        var ne = dim.gameObject.AddComponent<NameEntry>();
        ne.done = onDone;
        var box = UIFactory.Card(dim.transform, "Box", new Color(0.22f, 0.18f, 0.3f, 1f), Vector2.zero, new Vector2(760, 420));
        UIFactory.Label(box.transform, "Title", "NEW BEST!", 64, new Color(0.49f, 0.94f, 0.5f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(720, 90));
        UIFactory.Label(box.transform, "What", what + "\nYour name:", 30, new Color(0.85f, 0.85f, 0.92f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(720, 90));

        // the text box
        var bg = UIFactory.Panel(box.transform, "Field", new Color(0.95f, 0.93f, 0.86f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(520, 76), true);
        UIFactory.Round(bg, "ui_button");
        var text = UIFactory.Label(bg.transform, "Text", "", 40, new Color(0.2f, 0.17f, 0.28f), TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-30, 0));
        text.GetComponent<Shadow>().enabled = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        var hint = UIFactory.Label(bg.transform, "Hint", "type your name", 34, new Color(0.2f, 0.17f, 0.28f, 0.35f), TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-30, 0));
        hint.GetComponent<Shadow>().enabled = false;
        ne.field = bg.gameObject.AddComponent<InputField>();
        ne.field.textComponent = text;
        ne.field.placeholder = hint;
        ne.field.characterLimit = MaxLength;
        ne.field.lineType = InputField.LineType.SingleLine;
        ne.field.caretWidth = 3;
        ne.field.customCaretColor = true;
        ne.field.caretColor = new Color(0.2f, 0.17f, 0.28f);
        ne.field.text = PlayerPrefs.GetString(LastNameKey, "");
        ne.field.onValidateInput = (s, i, c) => c == '<' || c == '>' || c == '\n' ? '\0' : c; // no rich-text tags in a name
        ne.field.onSubmit.AddListener(_ => ne.Close(true));

        UIFactory.Button(box.transform, "Skip", new Vector2(-150, -150), new Vector2(240, 76), new Color(0.45f, 0.42f, 0.52f), () => ne.Close(false));
        UIFactory.Button(box.transform, "OK", new Vector2(150, -150), new Vector2(240, 76), new Color(0.25f, 0.6f, 0.35f), () => ne.Close(true));
        IsOpen = true;
        return ne;
    }

    private void Start()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(field.gameObject);
        field.ActivateInputField();
        field.MoveTextEnd(false);
    }

    private void Update()
    {
        if (closed) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(false); return; }
        if (!field.isFocused && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) Close(true);
    }

    private void Close(bool save)
    {
        if (closed) return;
        closed = true;
        IsOpen = false;
        string name = save ? field.text.Trim() : "";
        if (name.Length > 0) PlayerPrefs.SetString(LastNameKey, name);
        done?.Invoke(name);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (!closed) IsOpen = false;
    }
}
