# Please Read!!

為避免之後可能的問題，以及增加效率，請各位組員注意以下命名相關規則。

## File Structure

由於可能因為空資料夾不會push到GitHub，所以如果發現沒有資料夾，請按照以下命名規則。
Audio/ -> 音樂/音效
Materials/ -> 材質相關
Scripts/ -> 所有程式碼
Prefabs/ -> 放Prefabs
Scenes/ -> 遊戲場景（Scene/ 保留舊版獨立場景）
Resources/ -> 其他可能無法分類到上述資料夾的檔案

若有其他較大的檔案，或因copyright無法上傳，請丟到 ThirdParty/ 並在DC群內放上網址。

## 一些規則

- 上述資料夾內可以自己按照功能分進subfolder裡面，命名還請不要太過奔放
- 如果需要測試自己寫的功能，或是要push測試/示範用場景，請**務必**自己建立一個場景，多個人處理同個場景容易造成衝突

## 組員更新指南（`scene` 分支）

這版整合了 `prototype-events` 的遊戲功能，更新人物、拿衣動作、兩個房間的美術、櫃檯碰撞與工作台的衣物位置。**程式碼從 Git 取得，美術包另從 Discord 下載。** 只做其中一步，畫面可能和其他組員不同。

1. 關閉 Unity。若有自己的修改，先提交或暫存，再於專案根目錄執行以下指令。

   ```powershell
   git fetch origin
   git switch scene
   git pull --ff-only origin scene
   ```

   第一次切換時，Git 會從 `origin/scene` 建立本機分支。如果無法快轉，先保留本機提交並和組員確認如何合併。

2. 從 Discord 取得 **`Overwashed-Art-20261218.zip`**。將壓縮檔內的兩個資料夾與同名 `.meta` 檔直接解壓至 `Assets/ThirdParty/Resources/Art/`，允許覆蓋同名檔案。若有自行修改的素材，請先備份。保留既有的 `Icons/` 和 `Townsfolk/`，不要多套一層壓縮檔名稱。
3. 檢查下列檔案是否存在。其他組員若已安裝同一版美術包，後續只更新程式碼時可以跳過解壓。

   ```text
   Assets/ThirdParty/Resources/Art/
   ├── Character.meta
   ├── Character/characters.json
   ├── Laundromat.meta
   └── Laundromat/Custom/
       ├── desk_drop.png
       ├── desk_pickup.png
       ├── pack_clear.png
       └── kit.png
   ```

4. 使用 Unity **2021.3.5f1** 開啟專案，等待匯入完成。開啟 **`Assets/Scenes/Menu.unity`** 按 Play。進入遊戲後應可看到大廳的綠色條紋牆、加深的櫃檯，以及洗衣間藍色打包台左上角的包材盒。

若仍看到替代圖，請檢查解壓路徑，並確認 `Assets/Scenes/MainGame.unity` 的 `GameBootstrap` 已勾選 `Use Third Party Art`。`Assets/Scene/Overwashed.unity` 是保留下來的舊版獨立場景，使用另一套美術與程式。

## 遊戲操作與設定

開 `Assets/Scenes/Menu.unity` 按 Play 就能玩（Build Settings 已設好 Menu → MainGame）。
整個關卡由 `GameBootstrap` 在執行時用程式組出來。**所有數值**（機器時間、客人耐心、時段、商店價格…）都在 `Assets/Resources/Data/Balance.asset`，每種衣服的流程／價錢在 `Assets/Resources/Data/Cloth_*.asset`，直接在 Inspector 改。（檔案不在的話執行 `Overwashed > Create Data Assets`。）

- 操作：WASD/方向鍵移動、Space 拿起／放下／交換、E 或滑鼠左鍵工作（長按或連點）、**Tab 展開／收合訂單列表**、**B 商店**、Esc 暫停、M 靜音
- **自由選天**：5 天和無盡模式一開始就全部可以選，不用照順序打。每天只擺出當天用得到的站（Day 1 沒有手洗盆、乾洗機、Bag Rack，毛衣、西裝、多件訂單出現的那天才會有）。
- **最佳成績和無盡模式**：選天卡片下面顯示每天賺最多的一次（Best $…）。第 6 張卡是 **ENDLESS**：沒有打烊時間、每 45 秒一波越來越忙，洗壞的衣服或等到離開的客人累積 5 個就關店，比撐多久、賺多少（細節見 Balancing.md §10）
- **雙人模式（同一台鍵盤）**：選天畫面切到 2 PLAYERS（或按 P）。P1 = WASD 移動、Space 拿放、E 工作（滑鼠也是 P1 的）；P2 = IJKL（或方向鍵）移動、U（或右 Shift）拿放、O（或 Enter）工作。兩個老闆頭上有 P1／P2 名牌，訂單卡的框用拿著那件衣服的人的顏色。雙人時鏡頭固定拉遠，同一個畫面同時照到內場（上）和外場（下），HUD 顯示 BOTH ROOMS。星星門檻 ×1.5
- 客人流程：進門在左邊 **Drop-off 櫃台**前排隊，第一個人按鈴（DING = 有人在櫃台需要你）→ 按 **E 接單**，衣服留在 Drop-off、客人離開 → 訂單卡倒數「客人回來的時間」→ 做好放到右邊 **Pickup 櫃台**先收錢，客人回來自己拿走；沒做好就在 Pickup 前排隊等、只付一半（等太久會暴怒，只付四分之一），但不會丟下衣服離開。每件衣服都要經過內場門邊的 **包裝台（Pack）**：做好的摺好裝綠色袋；沒有垃圾桶，洗壞的裝紅色袋、做不完想退件的長按 E 裝黃色袋（只裝袋、不摺，比較快），再交回 Pickup，客人來拿時賠錢（洗壞 1.5 倍、退件 0.5 倍）。細節見 Balancing.md
- 地圖分 **外場 FRONT DESK**（客人排隊、櫃台接單交件）和 **內場 WORKSHOP**（所有機器），門在外場後牆正中間、內場下牆正中間，外場就在內場正下方，門是牆上真的開口，走過門口時鏡頭跟著老闆的位置上下移動到另一個房間（走到一半就停在一半，回頭就跟著回去）；外場兩個櫃台：Drop-off 7 格寬 5 個位置、Pickup 5 格寬 5 個位置；內場照工作流程排列（見 Balancing.md）
- 新版店員使用 `Character` 素材包的四向走路與拿衣動畫。只有走路圖的顧客沿用走路動作，衣物顯示在胸前。
- 做錯不會直接丟掉：-1★ + 瑕疵 → **Fix Bench** 修好後從同一步繼續（三顆星扣光才壞）。去漬和修補是同一個站：衣服有問題（污漬或瑕疵）就拿去 Fix Bench，它會依問題用不同工具（噴劑＋刷子、海綿、針線、蒸氣機、染料），衣服上也看得出是哪種問題
- **衣物流程圖**：[`docs/ClothFlow.md`](docs/ClothFlow.md)；**數值／節奏設計**：[`docs/Balancing.md`](docs/Balancing.md)（每張單耗時怎麼算、什麼時候來客人）
- 新版美術的安裝步驟見本頁頂端的組員更新指南。素材缺少時，遊戲會嘗試載入舊素材或 `PixelArt.cs` 的替代圖。
- 選單 `Overwashed > Setup Prototype Scenes / Create Data Assets / Build Mac / Build Windows`
- Development build 作弊鍵：F1 生訂單、F2 小孩、F3 升級套件、F4 結束回合、F7 VIP、F8 +$500、F9 停電、F10 專注時刻、F11 泡泡大暴走、F12 超頻暴走、F5 迷幻薰衣草、F6 盲盒蒸氣、0 靜電塊魂
- 測試：執行檔加 `-selftest`（衣物流程＋節奏模型）或 `-playtest`（模擬完整遊玩流程：交件、修補、交換、遲到、機器放太久（發霉、起火、滅火）、多件單、袋子、每天的設定、商店、員工、換房間），結果寫在 Player.log 的 `[SELFTEST]`／`[PLAYTEST]` 行；`[PACING]` 行是每張單的估算耗時
- 新手教學：`Scripts/UI/TutorialPanel.cs`，精簡成 5 頁（← → / A D / Enter 翻頁），主選單 TUTORIAL、暫停選單、第一次開局會自動跳出

### 11/25 回饋 → 對應改動

| 回饋 | 改了什麼 | 程式 |
|---|---|---|
| A 助教：Iron 成功的提示更明確 | 成功時 PERFECT! 大字、蒸氣、彈跳、音效、提示下一步；燙太久冒煙 BURNT!；集氣時即時提示 RELEASE NOW! / TOO HOT! | `IronStation` |
| A 助教：手上的衣服跟 table 上的互換 | 拿著東西對滿的桌子／櫃台／完成的機器／還沒開始的工作台按 Space 會直接交換 | `Station.TrySwap`、`MachineStation` |
| A 助教：流程更細緻，洗壞不要直接丟 | ★★★ 品質 + 瑕疵 + Fix Bench，修好從同一步繼續；遲到客人多等一下但付 50% | `ClothBase`、`HoldWorkStation`(Fix)、`OrderManager` |
| 物件貼圖更有立體感 | 所有物件／角色加陰影，桌子、櫃台、機器有正面與側面明暗 | `PixelArt`、`Fx.AddShadow` |
| 訂單用右上角 pop-up + 快捷鍵叫出訂單管理 | 新訂單只在右上角跳出精簡通知約 4 秒後滑走；按 Tab 展開／收合完整訂單列表（每張單的步驟、在哪、耐心、星等、金額），不再固定佔用右側 | `HUD` |
| 精簡教學 | 10 頁 → 5 頁，流程圖保留 | `TutorialPanel` |
| 地圖分內外場，穿過門畫面轉換 | 外場有櫃台、紅龍柱、客人 NPC，通往內場的是雙向彈簧門（有人走過就往行進方向擺開、再彈回來），下牆有玻璃拉門的入口；內場只有機器；走過門鏡頭上下滑過去；上方一行顯示「另一個房間」發生的事 | `RoomManager`、`DoorPortal`、`Customer` |
| 隨機事件補足 | 新增 VIP 客人；事件照最短間隔排，rush 時延後（原本的機器卡住、肥皂水滑倒後來拿掉了，改成機器放太久會發霉／起火） | `RandomEventManager` |
| UI 按鈕風格 | 圓角像素面板、按鈕有立體底邊、滑鼠移上去放大、按下去下沉 | `UIFactory`、`HoverGrow` |
| 金錢使用方式（雇用員工…） | B 商店：雇用 Runner（搬機器、把洗壞的衣服搬到包裝台、送件到 Pickup 櫃台）、Folder（幫忙在包裝台摺衣、幫洗壞的衣服裝袋／去漬），每 30 秒付薪水；機器升級、多一台洗衣機、咖啡角（客人耐心 +25%） | `ShopManager`、`Assistant` |
| 教授：像 Overcooked 一樣計算耗時，而不是盲目丟衣服 | 依真實走路距離＋工作時間算出每張單的 Busy／Lead 時間；客人耐心由此推算；依一天的時段（含 rush）與玩家實際速度決定何時來客人；事件也照表排。詳見 [`docs/Balancing.md`](docs/Balancing.md) | `PacingModel`、`OrderManager`、`BalanceConfig` |

### 從 `order-and-garment-system`（Cyuan）分支採用的部分

| 那邊的設計 | 在 prototype 的做法 |
|---|---|
| `GarmentData` ScriptableObject（衣物名稱、圖示、`requiredProcessFlow`） | ✅ 採用成 `ClothData`（`Assets/Resources/Data/Cloth_*.asset`），流程與價錢從程式搬到資料檔，企劃可以直接改 |
| `OrderData` ScriptableObject（每種訂單的時間、分數） | ✅ 概念採用，延伸成 `BalanceConfig`；但訂單時間不再手填，而是由 `PacingModel` 依流程算出來（回應教授回饋） |
| `GarmentInstance.OnStateChanged` 事件給 UI 監聽 | ✅ 保留同樣做法：`ClothBase.OnChanged / OnDefect / OnBroken`，HUD 與 OrderManager 監聽 |
| 交件時用「衣物種類」去找符合的訂單 | ⏸ 沒採用：這邊每件衣服直接綁一張訂單（`cloth.Order`），不會出現交錯客人的情況 |
| 做錯一步直接 `Ruined` | ⏸ 依 11/25 回饋改成扣星＋修補 |
| `GameManager.GameState` 狀態機 | ⏸ 暫不合併，沿用組長的 `GameManager`（`IsRunning`），之後合併主線時再統一 |

### 音樂／音效（不在 git 裡，要自己下載）

音效系統在 `Scripts/Managers/AudioManager.cs`。音檔來自 [魔王魂](https://maou.audio/)（BGM）與 [効果音ラボ](https://soundeffect-lab.info/)（音效），兩站都可免費用在遊戲、可剪輯、不需標示出處，**但禁止再散佈原檔**；我們的 repo 是公開的，所以音檔放在 git-ignore 的 `Assets/ThirdParty/Resources/Audio/`，請照下表自己下載（或從 DC 拿打包好的資料夾）。**沒有音檔遊戲也能正常玩，只是沒聲音。**

下載方式：
1. 用瀏覽器打開下表的頁面，點對應的檔案下載（魔王魂選「ループ版」的 **OGG**）。
2. Mac：全部下載到「下載項目」後執行 `bash Tools/import_audio.sh`，會自動複製並改名。Windows：全部下載到「下載」資料夾後在專案根目錄執行 `powershell -ExecutionPolicy Bypass -File Tools\import_audio.ps1`（可在後面加下載資料夾路徑），效果同上。
3. 回到 Unity 讓它匯入即可。遊戲中按 **M** 可靜音。

| 遊戲內檔名 | 用途 | 網站上的名稱 | 頁面 | 原始檔名 |
|---|---|---|---|---|
| `bgm_menu.ogg` | 主選單 BGM | アコースティック50「至福の隙間」（ループ版 OGG） | [魔王魂](https://maou.audio/bgm_acoustic50/) | maou_loop_bgm_acoustic50.ogg |
| `bgm_game.ogg` | 遊戲中 BGM | 8bit29「子猫のもんたのクッキー屋さん」（ループ版 OGG） | [魔王魂](https://maou.audio/bgm_8bit29/) | maou_loop_bgm_8bit29.ogg |
| `bgm_hurry.ogg` | 最後 30 秒 BGM | ファンタジー15「駆け抜ける戦場の嵐」（ループ版 OGG） | [魔王魂](https://maou.audio/bgm_fantasy15/) | maou_loop_bgm_fantasy15.ogg |
| `sfx_pickup.mp3` | 拿起衣服 | 洗濯機から服を取り出す | [生活・家電](https://soundeffect-lab.info/sound/various/) | washing-machine-laundry-takeout1.mp3 |
| `sfx_putdown.mp3` | 放下衣服 | 洗濯機に服を入れる「ボフッ」 | [生活・家電](https://soundeffect-lab.info/sound/various/) | washing-machine-laundry-put1.mp3 |
| `sfx_machine_start.mp3` | 機器開始 | 洗濯機スイッチオン | [生活・家電](https://soundeffect-lab.info/sound/various/) | washing-machine-switch1.mp3 |
| `sfx_machine_done.mp3` | 機器完成 | 洗濯機動作終了「ガコンピーッピーッ」 | [生活・家電](https://soundeffect-lab.info/sound/various/) | washing-machine-operation-completed1.mp3 |
| `sfx_scrub.mp3` | 手洗刷洗 | お風呂でごしごし1 | [生活・家電](https://soundeffect-lab.info/sound/various/) | bath-wash1.mp3 |
| `sfx_iron.mp3` | 燙衣（暫代） | 電車の圧搾空気排出「プシューッ」 | [機械](https://soundeffect-lab.info/sound/machine/) | train-steam1.mp3 |
| `sfx_stain.mp3` | 去漬（暫代） | 水をバシャッとかける1 | [生活・家電](https://soundeffect-lab.info/sound/various/) | sprinkle-water1.mp3 |
| `sfx_fold.mp3` | 摺衣 | 濡れた洗濯物を広げる | [生活・家電](https://soundeffect-lab.info/sound/various/) | laundry-spread1.mp3 |
| `sfx_order.mp3` | 新訂單 | ドアチャイム1「玄関のピンポン」 | [生活・家電](https://soundeffect-lab.info/sound/various/) | doorchime1.mp3 |
| `sfx_deliver.mp3` | 交件收錢 | レジスターで精算 | [生活・家電](https://soundeffect-lab.info/sound/various/) | clearing1.mp3 |
| `sfx_ruined.mp3` | 衣服壞掉 | クイズ不正解1「ブブー」 | [アニメ・ゲーム](https://soundeffect-lab.info/sound/anime/) | incorrect1.mp3 |
| `sfx_kid.mp3` | 小孩出現 | 盗賊の少年「べ～だ」 | [声素材・ゲーム](https://soundeffect-lab.info/sound/voice/game.html) | thief-boy-guard1.mp3 |
| `sfx_kit.mp3` | 撿到升級套件 | アイテムを入手1 | [アニメ・ゲーム](https://soundeffect-lab.info/sound/anime/) | item-get1.mp3 |
| `sfx_upgrade.mp3` | 機器升級 | レベルアップ「テッテレー」 | [アニメ・ゲーム](https://soundeffect-lab.info/sound/anime/) | levelup1.mp3 |
| `sfx_click.mp3` | 按鈕 | 決定ボタンを押す31「カチッ」 | [ボタン・システム音](https://soundeffect-lab.info/sound/button/) | decision31.mp3 |
| `sfx_timeup.mp3` | 時間到 | 試合終了のゴング | [アニメ・ゲーム](https://soundeffect-lab.info/sound/anime/) | gong-played2.mp3 |

想換音效：把新檔案用同樣的「遊戲內檔名」放進資料夾即可（mp3 / ogg / wav 都行），不用改程式。

### 舊版第三方美術素材（選用，未包含在新版 ZIP）

以下兩包像素素材的授權都**禁止再散佈原檔**，所以放在 git-ignore 的資料夾；**沒有這些檔案遊戲照樣能玩**，會自動改用程式產生的替代圖。

| 素材 | 放在哪裡 | 用在哪 |
|---|---|---|
| Pixel Townsfolk（by Anemon Creative） | `Assets/ThirdParty/Resources/Art/Townsfolk/`（保留原本的 `sheets/` 子資料夾） | 玩家（預設 Mailman）、搗亂小孩（Kid），四方向走路／待機動畫 |
| Pixel Bathroom & Laundry Icons（by reodesuxz） | `Assets/ThirdParty/Resources/Art/Icons/`（保留原本的 `PNG/32x32/...` 子資料夾） | 洗衣機、烘乾機、燙衣板、垃圾桶 |

- 拿到 DC 上的兩個資料夾後，改名成 `Townsfolk`、`Icons` 放到上表位置即可，Unity 會自動用像素風設定匯入（`Editor/ThirdPartyArtImporter.cs`）。
- 新版角色在 `Assets/Scripts/Visual/ThirdPartyArt.cs` 的 `TryGetPackCharacter` 選取。若缺少新版角色素材，才會嘗試載入 Townsfolk。
- 想關掉第三方美術：取消勾選 `GameBootstrap` → `Use Third Party Art`。
- 工作台及物件的對應位置見 `ThirdPartyArt.cs` 的 `PackSprites`、`PackMachine` 和 `LaundromatSprite`。舊版圖示的對應位置見 `IconMap`。
- 另外三包 3D 素材（CubedBear、PSX Laundromat ×2）不適合目前的 2D 俯視風格，沒有使用；已加進 `.gitignore` 避免誤傳。

### 給組長／組員：相對於 `base-impl` 的變更

以下是 prototype 對組長原本程式或專案設定做的改動，合併前請確認：

1. **移除 `com.unity.ads` 套件**（`Packages/manifest.json`）
   在 Unity 2021.3.5f1 上這個套件本身會編譯失敗（`ScreenOrientation.Landscape` obsolete），導致無法 Build。專案內沒有任何地方使用廣告功能。之後若真的需要再用 Package Manager 裝新版即可。
2. **`ClothBase` 的加錢時機改為「交件時」**
   原本 `ChangeState(Finished)` 時就加錢加分，現在改成把衣服送回櫃台時才呼叫 `Deliver()` 加錢加分；否則衣服摺好但沒交、或訂單逾時，都會已經拿到錢。壞掉時扣賠償金的邏輯維持原樣。
   其他命名與結構都保留：`ClothState`、`ChangeState`、`Wash(WashMethod, args)` / `Dry(DryMethod, args)` 抽象方法都還在，四種衣服（`TShirt`/`Shirt`/`Sweater`/`Suit`）就是實作這兩個方法。
3. **`ClothBase` 的 `profit` / `compensate` / `scoreGain` 加上 `[SerializeField]`**
   原本是 private 又沒序列化，數值永遠是 0。
4. **`GameManager` 新增 `ResetGame()`、`IsRunning`、統計欄位**
   因為 `DontDestroyOnLoad`，重開一局時要重置時間／金錢／分數；倒數仍在原本的 `FixedUpdate`，回合長度維持 600 秒。
5. **新增 `ProcessStep` enum**（在 `ProcedureEnum.cs`）
   原本的 `WashMethod` / `DryMethod` 保留，另外加上去漬、燙衣、摺衣等步驟，用來定義每種衣服的流程。
6. **場景與設定**
   `Menu.unity`、`MainGame.unity` 各多了一個 bootstrap 物件（MainGame 另有 `ArtLibrary`）；Build Settings 改為 Menu → MainGame；Player Settings 改為視窗模式 1600×900、可調整視窗大小。`SampleScene`、`UI Test` 沒有動。
7. **規格外的小調整**
   店中間多放 2 張桌子，讓衣服可以暫放（小孩也碰得到）。

8. **11/25 之後**：`ClothBase` 加了星等／瑕疵（`AddDefect`、`Repair`），`Deliver(int cash, int score)` 改由 OrderManager 算金額；`GameManager` 新增 `Elapsed`、`Repairs`、`LateDeliveries`、`MoneySpent`，回合長度與起始金額改讀 `Balance.asset`（起始金額 $500）。

**還沒做／之後可以做：** 正式美術、更多衣物種類、多關卡（不同 load curve）、員工 AI 更聰明（目前 Runner 只做固定兩件事）。
