using UnityEngine;

/// <summary>
/// Number keys start the random events at once, for testing and for showing them off: key N starts event N in the
/// order of <see cref="EventInfo.All"/> (the order of the event chips on the main menu, which show the keys):
/// 1-9, then 0 = 10, - = 11, = = 12 (the number pad works too). Works in every build while
/// <see cref="BalanceConfig.eventHotkeys"/> is on.
/// </summary>
public class EventHotkeys : MonoBehaviour
{
    /// <summary>The key label for event number i (0-based), as the menu chips show it.</summary>
    public static string KeyLabel(int i) => i < 9 ? (i + 1).ToString() : i == 9 ? "0" : i == 10 ? "-" : "=";

    private static readonly KeyCode[][] Keys =
    {
        new[] { KeyCode.Alpha1, KeyCode.Keypad1 }, new[] { KeyCode.Alpha2, KeyCode.Keypad2 },
        new[] { KeyCode.Alpha3, KeyCode.Keypad3 }, new[] { KeyCode.Alpha4, KeyCode.Keypad4 },
        new[] { KeyCode.Alpha5, KeyCode.Keypad5 }, new[] { KeyCode.Alpha6, KeyCode.Keypad6 },
        new[] { KeyCode.Alpha7, KeyCode.Keypad7 }, new[] { KeyCode.Alpha8, KeyCode.Keypad8 },
        new[] { KeyCode.Alpha9, KeyCode.Keypad9 }, new[] { KeyCode.Alpha0, KeyCode.Keypad0 },
        new[] { KeyCode.Minus, KeyCode.KeypadMinus }, new[] { KeyCode.Equals, KeyCode.KeypadPlus },
    };

    public static bool Enabled => GameData.Balance != null && GameData.Balance.eventHotkeys;

    private void Update()
    {
        if (!Enabled || RandomEventManager.Instance == null) return;
        if (GameManager.Instance == null || !GameManager.Instance.IsRunning || Time.timeScale <= 0f) return;
        var all = EventInfo.All;
        for (int i = 0; i < all.Length && i < Keys.Length; i++)
        {
            if (!Input.GetKeyDown(Keys[i][0]) && !Input.GetKeyDown(Keys[i][1])) continue;
            if (!RandomEventManager.Instance.ForceFire(all[i].Kind))
                HUD.Toast($"[{KeyLabel(i)}] {all[i].Name} can't start right now (it may already be going on).", HUD.Info);
        }
    }
}
