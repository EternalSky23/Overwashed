# 衣物處理流程圖（Cloth Flow）

這份文件說明每件衣服從「送到店裡」到「交回客人」的完整流程，以及過程中出事時會跑到哪一步。
遊戲內的新手教學最後一頁（Cloth Flow Chart）也是同一張圖，那一頁是直接讀取程式裡的流程畫出來的，改程式就會跟著變。

![遊戲內流程圖](cloth_flow_tutorial.png)

> 程式對應：流程定義在 `Assets/Resources/Data/Cloth_*.asset`（`ClothData`，沒有檔案時用 `GameData.DefaultCloth()` 的預設值）；判斷邏輯在 `ClothBase.TryProcess()`。
>
> **11/25 回饋後的改動**：做錯不再直接丟掉衣服。每件衣服有 ★★★，做錯扣一顆星並得到一個「瑕疵」，到 **修補台 Repair Bench** 修好後，**從原本那一步繼續**。三顆星都扣光才會壞掉。

---

## 1. 整體流程

```mermaid
flowchart LR
    A([客人送衣服到櫃台<br/>Order arrives]) --> S{有污漬？<br/>Stained?}
    S -- 有 --> SR[去漬台 Stain Remover<br/>長按 E / 滑鼠]
    S -- 沒有 --> P
    SR --> P[[依衣物種類的流程<br/>見下方第 2 節]]
    P --> F[摺衣台 Fold & Pack<br/>長按 E / 滑鼠]
    F --> D([送回櫃台交件 Deliver<br/>+ 金錢 + 分數])

    P -. 做錯一步 .-> DF[-1★ + 瑕疵 Defect]
    DF --> RB[修補台 Repair Bench<br/>長按 E]
    RB -- 從同一步繼續 --> P
    DF -. 星星扣光 .-> X[壞掉 RUINED<br/>扣賠償金、訂單取消]
    X --> T[垃圾桶 Trash]

    P -. 小孩搗亂 .-> K[沾上污漬 STAINED]
    K --> SR2[去漬台] --> R[從第 1 步重新開始]
    R --> P
```

## 2. 各衣物的正確流程

| 衣物 | 正確流程（有污漬時先去漬） | 交件金額 | 壞掉賠償 |
|---|---|---|---|
| 👕 T-shirt | 洗衣機 → 烘乾機 → 摺衣 | $60 | $40 |
| 👔 Shirt 襯衫 | 洗衣機 → 曬衣架 → 燙衣 → 摺衣 | $90 | $60 |
| 🧶 Sweater 毛衣 | 手洗盆（狂點） → 曬衣架 → 摺衣 | $100 | $80 |
| 🤵 Suit 西裝 | 乾洗機 → 燙衣 → 摺衣 | $140 | $120 |

```mermaid
flowchart LR
    subgraph TS[T-shirt]
        direction LR
        t0[去漬?] --> t1[洗衣機] --> t2[烘乾機] --> t3[摺衣] --> t4([交件 $60])
    end
    subgraph SH[Shirt 襯衫]
        direction LR
        s0[去漬?] --> s1[洗衣機] --> s2[曬衣架] --> s3[燙衣] --> s4[摺衣] --> s5([交件 $90])
    end
    subgraph SW[Sweater 毛衣]
        direction LR
        w0[去漬?] --> w1[手洗盆] --> w2[曬衣架] --> w3[摺衣] --> w4([交件 $100])
    end
    subgraph SU[Suit 西裝]
        direction LR
        u0[去漬?] --> u1[乾洗機] --> u2[燙衣] --> u3[摺衣] --> u4([交件 $140])
    end
```

## 3. 出事時會到哪一步

| 狀況 | 結果 | 接下來 |
|---|---|---|
| 放到錯的工作站（例：毛衣進烘乾機、西裝進洗衣機） | **-1★**，瑕疵「縮水 Shrunk」「褪色 Faded」「皺 Wrinkled」「燙焦 Burnt」 | 修補台修好 → 從原本那一步繼續 |
| 有污漬就直接洗／烘 | **-1★**，瑕疵「污漬定色 Set-in stain」 | 修補台（同時清掉污漬）→ 繼續 |
| 機器做完約 20 秒沒取出 | **-1★**，瑕疵「發霉 Moldy／過熱 Overheated」；之後每 20 秒再扣 | 取出 → 修補台 |
| 燙衣時按太久 | **-1★**，瑕疵「燙焦 Burnt」，冒煙 | 修補台 → 再燙一次 |
| 三顆星都扣光 | **壞掉**，扣賠償金，訂單取消 | 垃圾桶 |
| 客人耐心歸零 | 客人變生氣但還會再等一半的時間，交件只拿 **50%** | 盡快交件 |
| 生氣的客人也等不下去了 | 客人離開，衣服算**壞掉**、扣賠償金 | 垃圾桶 |
| 小孩把衣服弄髒（只會碰不在機器裡的衣服） | **沾上污漬**，進度歸零（不扣星） | 去漬台 → 從第 1 步重新開始 |
| 燙衣時太早放開 | 沒事，停在「燙衣」這一步 | 再燙一次，在綠色區間放開（成功時會顯示 PERFECT! 並噴蒸氣） |
| 衣服沒污漬卻放到去漬台 | 沒事，提示「沒有污漬」 | 拿起來繼續下一步 |
| 有瑕疵的衣服放到其他工作站 | 不能放，會提示要先去修補台 | 修補台 |

交件金額 = 價錢 × 星星倍率（3★ 100%、2★ 75%、1★ 50%）× 遲到（50%）× VIP（200%）。

## 4. 程式裡的狀態（給寫程式的組員）

`ClothBase` 用組長原本的 `ClothState` 表示大階段，再用 `stepIndex` 記錄目前做到流程的第幾步：

```mermaid
stateDiagram-v2
    [*] --> NotHandled
    NotHandled --> Washed: 洗衣機 / 手洗 / 乾洗
    Washed --> Dried: 烘乾機 / 曬衣架
    Washed --> Washed: 燙衣（西裝）
    Dried --> Dried: 燙衣（襯衫）
    Dried --> Finished: 摺衣
    Washed --> Finished: 摺衣（西裝）
    Finished --> [*]: 交件 Deliver()

    NotHandled --> NotHandled: 做錯一步 → -1★ 瑕疵 → 修補台
    Washed --> Washed: 做錯 / 放太久 → -1★ → 修補台
    Dried --> Dried: 做錯 / 燙焦 → -1★ → 修補台
    NotHandled --> Broken: 星星扣光
    Washed --> Broken: 星星扣光
    Dried --> Broken: 星星扣光
    Finished --> Broken: 客人生氣離開

    Washed --> NotHandled: 小孩弄髒（加污漬）
    Dried --> NotHandled: 小孩弄髒（加污漬）
    Finished --> NotHandled: 小孩弄髒（加污漬）
    Broken --> [*]: 垃圾桶
```

- `Broken` 之後不能再回復（`ChangeState` 會直接 return）。只有星星扣光、或客人離開時才會進到 `Broken`。
- 瑕疵 `CurrentDefect` 和星星 `Stars` 是另外記錄的：有瑕疵時 `NextStep` 會是 null，所有工作站都會拒收，只有修補台、桌子、櫃台可以放。`Repair()` 只清掉瑕疵，`stepIndex` 不動，所以修好後會從同一步繼續。
- 污漬 `IsStained` 是獨立的旗標：有污漬時下一步一定是去漬；沒去漬就洗，會得到「Set-in stain」瑕疵。
