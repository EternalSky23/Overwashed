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
    public int ClothesReturned = 0; // handed back unfinished
    public int Repairs = 0;
    public int MoneySpent = 0;

    /// <summary>Seconds since the round started.</summary>
    public float Elapsed => roundLength - GameTime;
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
        roundLength = GameData.Balance.roundLength;
        startingCash = GameData.Balance.startingCash;
        GameTime = roundLength;
        Cash = startingCash;
        Score = 0;
        ClothesDelivered = 0;
        ClothesRuined = 0;
        CustomersLost = 0;
        LateDeliveries = 0;
        ClothesReturned = 0;
        Repairs = 0;
        MoneySpent = 0;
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

        if (GameTime > 0f)
        {
            GameTime = Mathf.Max(0f, GameTime - Time.fixedDeltaTime);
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
        return true;
    }

    /// <summary>Shop time of day in hours (openHour at the start of the round, closeHour at the end).</summary>
    public float ShopHours
    {
        get
        {
            var b = GameData.Balance;
            float t = roundLength > 0f ? Mathf.Clamp01(Elapsed / roundLength) : 0f;
            return Mathf.Lerp(b.openHour, b.closeHour, t);
        }
    }

    /// <summary>The shop clock as "h:mm" (the HUD clock; the wall clocks show the same).</summary>
    public string GetShopClock()
    {
        int minutes = Mathf.FloorToInt(ShopHours * 60f);
        return $"{minutes / 60}:{minutes % 60:00}";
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
