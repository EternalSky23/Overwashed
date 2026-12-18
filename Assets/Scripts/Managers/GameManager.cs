using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [SerializeField]
    public float GameTime = 600f;
    public int Cash = 1000;
    public int Score = 0;

    [Header("Round settings")]
    [SerializeField]
    private float roundLength = 600f;
    [SerializeField]
    private int startingCash = 1000;

    // Round statistics (shown on the result panel)
    public int ClothesDelivered = 0;
    public int ClothesRuined = 0;
    public int CustomersLost = 0; // left the line before the order was taken
    public int LateDeliveries = 0;
    /// <summary>Tips earned from on-time streaks, and the longest streak this round.</summary>
    public int TipsEarned = 0;
    public int BestStreak = 0;
    public int ClothesReturned = 0; // handed back unfinished
    public int Repairs = 0;
    public int MoneySpent = 0;          // shop items + staff wages (ShopBuys + Wages)

    // today's money, by kind (the result screen lists these)
    public int IncomePay;   // paid for finished clothes (+ the bonus for a full bag)
    public int Refunds;     // paid back to customers for ruined / unfinished clothes
    public int Supplies;    // new packs of bags
    public int ShopBuys;    // shop items
    public int Wages;       // staff

    /// <summary>What the shop earned today: pay + tips - refunds - supplies. The day's stars are rated on this;
    /// the shop and the staff wages do not count against it (spending is an investment, not a penalty).</summary>
    public int EarnedToday => Cash - startingCash + ShopBuys + Wages;
    /// <summary>Stars earned so far today (0 in free play and the endless mode).</summary>
    public int StarsNow => GameData.Day != null && !GameData.Day.endless ? GameData.Day.StarsFor(EarnedToday) : 0;

    /// <summary>Endless mode: no closing time, the shop closes after too many strikes.</summary>
    public bool Endless => GameData.Day != null && GameData.Day.endless;
    /// <summary>Endless: ruined clothes + customers who gave up in line.</summary>
    public int Strikes => ClothesRuined + CustomersLost;
    public int StrikeLimit => GameData.Day != null ? Mathf.Max(1, GameData.Day.strikes) : 5;
    /// <summary>Endless: the shop closed (too many strikes).</summary>
    public bool ShopClosed { get; private set; }

    /// <summary>Seconds since the round started.</summary>
    public float Elapsed => ShopClosed ? closedAt : roundLength - GameTime;
    private float closedAt;
    public float RoundLength => roundLength;

    /// <summary>True while a round is being played (timer counting down).</summary>
    public bool IsRunning { get; private set; }

    // Attribute getting
    public bool IsTimeOver => GameTime <= 0f;


    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Reset every value for a new round. Needed because this object survives scene loads.
    /// </summary>
    public void ResetGame()
    {
        var day = GameData.Day;
        roundLength = day != null && day.endless ? 36000f : day != null ? day.length : GameData.Balance.roundLength;
        ShopClosed = false;
        startingCash = GameData.Balance.startingCash;
        GameTime = roundLength;
        Cash = startingCash;
        Score = 0;
        ClothesDelivered = 0;
        ClothesRuined = 0;
        CustomersLost = 0;
        LateDeliveries = 0;
        TipsEarned = 0;
        BestStreak = 0;
        ClothesReturned = 0;
        Repairs = 0;
        MoneySpent = 0;
        IncomePay = Refunds = Supplies = ShopBuys = Wages = 0;
        IsRunning = true;
    }

    public void StopGame()
    {
        IsRunning = false;
    }

    private void Update()
    {

    }

    private void FixedUpdate()
    {
        if (!IsRunning) return;

        if (GameTime > 0f && !FocusTime.Active) // focus time: the shop clock stands still too
        {
            GameTime = Mathf.Max(0f, GameTime - Time.fixedDeltaTime);
        }
        if (Endless && Strikes >= StrikeLimit)
        {
            closedAt = roundLength - GameTime; // how long it stayed open (Elapsed keeps this)
            ShopClosed = true;
            GameTime = 0f;
        }
        if (IsTimeOver)
        {
            IsRunning = false;
        }
    }

    public void ModifyScore(int value)
    {
        // Allow negative value argument
        Score += value;
    }

    public void ModifyCash(int value)
    {
        // Allow negative cash
        Cash += value;
    }

    public bool UseCash(int value)
    {
        // Return true if enough cash, and successfully use cash.
        // false otherwise.
        if (value < 0 || value > Cash)
        {
            return false;
        }

        Cash -= value;
        MoneySpent += value;
        ShopBuys += value;
        return true;
    }

    public void AddPay(int v) { Cash += v; IncomePay += v; }
    public void AddTip(int v) { Cash += v; TipsEarned += v; }
    public void PayRefund(int v) { Cash -= v; Refunds += v; }
    public void PaySupplies(int v) { Cash -= v; Supplies += v; }
    public void PayWage(int v) { Cash -= v; Wages += v; MoneySpent += v; }

    /// <summary>Shop time of day in hours (openHour at the start of the round, closeHour at the end).</summary>
    public float ShopHours
    {
        get
        {
            var b = GameData.Balance;
            // endless: the clocks go round once every four minutes
            float t = Endless ? Mathf.Repeat(Elapsed / 240f, 1f) : roundLength > 0f ? Mathf.Clamp01(Elapsed / roundLength) : 0f;
            return Mathf.Lerp(b.openHour, b.closeHour, t);
        }
    }

    /// <summary>The shop clock as "h:mm" (the wall clocks show this; the HUD shows the time left).</summary>
    public string GetShopClock()
    {
        int minutes = Mathf.FloorToInt(ShopHours * 60f);
        return $"{minutes / 60}:{minutes % 60:00}";
    }

    /// <summary>Endless: how long the shop has been open, "m:ss".</summary>
    public string GetElapsedTime() => FormatTime(Elapsed);

    public static string FormatTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return $"{s / 60}:{s % 60:00}";
    }

    public string GetRemainingTime()
    {
        // Return a string format: "minute:second"
        int remainingSeconds = Mathf.Max(0, Mathf.FloorToInt(GameTime));
        int minutes = remainingSeconds / 60;
        int seconds = remainingSeconds % 60;

        return $"{minutes}:{seconds:00}";
    }
}
