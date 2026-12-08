# 關卡節奏與數值設計（Balancing）

> 回應教授 11/25 的回饋：「要像 Overcooked 一樣，去算每個事件的耗時跟玩家的速度，推算每張訂單要花多少時間、某個時段應該有多少事件，而不是盲目地丟一堆衣服給玩家。」

現在的遊戲不再「每 15～25 秒隨機丟一張單」。所有數字都放在一個 ScriptableObject
`Assets/Resources/Data/Balance.asset`（`BalanceConfig`）裡，由 `PacingModel` 換算成時間，再由 `OrderManager` 決定**什麼時候**讓下一位客人進門、**每位客人**願意等多久。

程式：`Assets/Scripts/Managers/PacingModel.cs`、`OrderManager.cs`、`Events/RandomEventManager.cs`

---

## 1. 一張訂單要花多少時間？

`PacingModel.For(cloth, stained)` 沿著**真實的走路路線**計算：

```
櫃台（外場）→ 門 → 第 1 步的工作站 → 第 2 步 → … → 門 → 櫃台
```

| 項目 | 怎麼算 | 預設值 |
|---|---|---|
| 走路 Walk | 兩點距離 × `pathFactor` ÷ `playerSpeed`，經過門再加 `doorTime` | 1.35、5.2 格/秒、0.6 秒 |
| 拿放 Handle | 每次拿起／放下 `handleTime` | 0.35 秒 |
| 手作 Hands-on | 去漬 2 秒、手洗 10 下 ÷ 每秒 6 下、燙衣 = 集氣時間 × 綠區中點、摺衣 0.8 秒 | |
| 機器 Machines | 洗衣機 8、烘乾機 8、乾洗 10、曬衣架 10 秒（**玩家這段時間可以去做別的事**） | |

- **Busy（玩家忙碌時間）** = 走路 + 拿放 + 手作：這張單會「吃掉」玩家多少時間。
- **Lead（最快完成時間）** = Busy + 機器時間：從客人放下衣服到最快能交件。
- **Patience（客人耐心）** = Lead × `patienceFactor`(1.7) + `patienceBuffer`(20 秒)。
  - VIP 的耐心 × 0.75，但付兩倍錢。
  - 咖啡角（商店）會讓耐心 +25%。

### 目前數值算出來的表（遊戲開始時也會印在 log 的 `[PACING]` 行）

| Cloth | Stain | Walk | Handle | Hands-on | **Busy** | Machines | **Lead** | **Patience** | Pay | $/busy-s |
|---|---|---|---|---|---|---|---|---|---|---|
| T-shirt | no | 11.4 | 2.8 | 0.8 | **15.0** | 16 | **31.0** | **73 s** | $60 | 4.0 |
| T-shirt | yes | 15.7 | 3.5 | 2.8 | **22.0** | 16 | **38.0** | **85 s** | $60 | 2.7 |
| Shirt | no | 12.0 | 3.5 | 2.4 | **17.9** | 18 | **35.9** | **81 s** | $90 | 5.0 |
| Shirt | yes | 16.3 | 4.2 | 4.4 | **24.9** | 18 | **42.9** | **93 s** | $90 | 3.6 |
| Sweater | no | 9.6 | 2.8 | 2.5 | **14.9** | 10 | **24.9** | **62 s** | $100 | 6.7 |
| Suit | no | 10.3 | 2.8 | 2.4 | **15.6** | 10 | **25.6** | **64 s** | $140 | 9.0 |
| Suit | yes | 14.1 | 3.5 | 4.4 | **22.0** | 10 | **32.0** | **74 s** | $140 | 6.4 |

從表中可以讀出幾件事，也是調整數值的依據：
- **走路占了 Busy 的 65～75%**：外場與內場分開後，跑櫃台變成主要成本（門放在外場後牆中間、內場下牆中間之後，路線比原本走側門短了約 30%）。所以「雇用跑腿員工（Runner）」很有價值，也提供了「把錢花在哪裡」的選擇。
- 有污漬的 T-shirt 每秒賺的錢最少（$2.7/s），西裝最多（$9.0/s）。所以西裝 120 秒後才解鎖、出現權重也比較低。
- 耐心大約是最快完成時間的 2 倍。玩家可以同時處理 2～3 張單，但要排順序。

## 2. 什麼時候來客人？（Order Director）

每一幀計算：

```
backlog  = Σ 每張未完成訂單「剩下的」Busy 時間（做完幾步就扣掉幾成；有瑕疵要修就加上修理時間）
capacity = targetLoad(現在時段) × capacityWindow(60 秒) × pace(玩家速度)
```

下一位客人只有在以下條件**都成立**時才會進門：
- `backlog + 下一張單 Busy × 0.5 ≤ capacity`。
- 距離上一位客人至少 `minSpawnGap`（6 秒）。
- 同時最多 `maxActiveOrders`（4）張單。
- 櫃台還有空位。

另外，店裡完全沒單時一定會來客人，避免玩家發呆。

### 一天的時段（load curve）

| 時段 | 開始 | targetLoad | 意思 |
|---|---|---|---|
| Opening | 0:00 | 0.35 | 熱身：大約只排 21 秒的工作 |
| Morning | 1:00 | 0.55 | |
| **Lunch rush** | 3:00 | 0.85 | 畫面中央會跳出 **LUNCH RUSH!** |
| Afternoon | 4:10 | 0.60 | 喘口氣 |
| **Evening rush** | 6:20 | 0.95 | 最忙的時段 |
| Late evening | 7:40 | 0.70 | |
| Closing time | 9:10 | 0.40 | 收尾，讓玩家把手上的單做完 |

右上角的 **workload** 條就是 `backlog ÷ capacity`。

### 模擬結果（用 Python 照同樣規則模擬一位「標準玩家」）

| 玩家速度 pace | 一天總單數 | 最多同時 | 各時段單數（Opening / Morning / Lunch / Afternoon / Evening / Late / Closing） |
|---|---|---|---|
| 0.8（較慢） | 26 | 4 | 3 / 6 / 4 / 5 / 5 / 3 / 1 |
| 1.0（標準） | 34 | 4 | 3 / 7 / 5 / 7 / 5 / 5 / 2 |
| 1.2（較快） | 41 | 4 | 4 / 9 / 5 / 8 / 6 / 6 / 2 |

（門移到中間後重新模擬；300 次平均。路變短，每張單占用的時間變少，所以同樣的 workload 目標下會多來幾位客人。腳本：玩家一次只做一張單的手作部分，機器時間可以去做別張。）

## 3. 玩家速度 pace 怎麼來？

每次交件時：

```
expected = 這張單的 Lead + 它進門時已經排著的 backlog
actual   = 實際從進門到交件的時間
pace     = lerp(pace, clamp(expected / actual, 0.7, 1.4), 0.3)
```

- 做得比模型快，pace 會變大，capacity 也跟著變大，來的客人就多一點。
- 手忙腳亂時 pace 會變小，客人就少一點。

每次交件都會在 log 印出 `[PACING] order #n …`。結算畫面會顯示「平均每張單花了理想時間的幾倍」。上方的 workload 條顯示目前的負載。

## 4. 隨機事件也照表排

| 事件 | 最短間隔 | 內容 |
|---|---|---|
| Kid 小孩 | 50 秒 | 從外場門口跑進來，把放在外面的衣服弄髒（要從頭來） |
| Upgrade kit | 70 秒 | 內場地上出現，用在機器上速度 2 倍 |
| Machine jam 卡住 | 75 秒 | 洗衣機／烘乾機停住，長按 E 2.5 秒修好 |
| Soap spill 滑倒 | 65 秒 | 地上一灘肥皂水，經過時速度 × 0.45，長按 E 1.5 秒拖乾淨 |
| VIP | 90 秒 | 付 2 倍，但耐心 × 0.75 |

- 任兩個事件至少間隔 12 秒。
- workload 高於 `eventMaxLoad`（0.9）時，壞事件會延後，不會在 rush 時雪上加霜。升級套件是好事件，不受這條限制。

每個事件觸發時，log 會印 `[EVENT] <種類> at <秒數> (load …)`，方便事後檢查一局的事件分布。

## 5. 怎麼調整

- 在 Unity 中選 `Assets/Resources/Data/Balance.asset`，直接在 Inspector 改數字，不用改程式。
- 每種衣服的流程、價錢、污漬機率、解鎖時間、出現權重在 `Assets/Resources/Data/Cloth_*.asset`（`ClothData`）。
- 檔案不存在時，執行選單 **Overwashed > Create Data Assets**（或 Setup Prototype Scenes）會用預設值產生。
- 改完數值後跑一局，看 log 的 `[PACING]` 表就知道每張單的新耗時。
