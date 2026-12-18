# Please Read!!

為避免之後可能的問題，以及增加效率，請各位組員注意以下命名相關規則。

## File Structure

由於可能因為空資料夾不會push到GitHub，所以如果發現沒有資料夾，請按照以下命名規則。
Audio/ -> 音樂/音效
Materials/ -> 材質相關
Scripts/ -> 所有程式碼
Prefabs/ -> 放Prefabs
Scene/ -> 所有場景
Resources/ -> 其他可能無法分類到上述資料夾的檔案

若有其他較大的檔案，或因copyright無法上傳，請丟到 ThirdParty/ 並在DC群內放上網址。

## 一些規則

- 上述資料夾內可以自己按照功能分進subfolder裡面，命名還請不要太過奔放
- 如果需要測試自己寫的功能，或是要push測試/示範用場景，請**務必**自己建立一個場景，多個人處理同個場景容易造成衝突

## Prototype（`prototype` branch）

開 `Assets/Scenes/Menu.unity` 按 Play 就能玩（Build Settings 已設好 Menu → MainGame）。
整個關卡由 `GameBootstrap` 在執行時用程式組出來。**所有數值**（機器時間、客人耐心、時段、商店價格…）都在 `Assets/Resources/Data/Balance.asset`，每種衣服的流程／價錢在 `Assets/Resources/Data/Cloth_*.asset`，直接在 Inspector 改。（檔案不在的話執行 `Overwashed > Create Data Assets`。）

- 操作：WASD/方向鍵移動、Space 拿起／放下／交換、E 或滑鼠左鍵工作（長按或連點）、**Tab 展開／收合訂單列表**、**B 商店**、Esc 暫停、M 靜音
- **自由選天**：5 天和無盡模式一開始就全部可以選，不用照順序打。每天只擺出當天用得到的站（Day 1 沒有手洗盆、乾洗機、Bag Hooks，毛衣、西裝、多件訂單出現的那天才會有）。
- **最佳成績和無盡模式**：選天卡片下面顯示每天賺最多的一次（Best $…）。第 6 張卡是 **ENDLESS**：沒有打烊時間、每 45 秒一波越來越忙，洗壞的衣服或等到離開的客人累積 5 個就關店，比撐多久、賺多少（細節見 Balancing.md §10）
- **雙人模式（同一台鍵盤）**：選好天數後選 1 PLAYER 或 2 PLAYERS。P1 = WASD 移動、Space 拿放、E 工作（滑鼠也是 P1 的）；P2 = 方向鍵移動、右 Ctrl 拿放、右 Shift 工作、Enter 開／收訂單清單和事件卡、Backspace 暫停（同 Esc）、/ 收衣進雙層洗衣籃。兩個老闆頭上有 P1／P2 名牌，訂單卡的框用拿著那件衣服的人的顏色。雙人時鏡頭固定拉遠，同一個畫面同時照到內場（上）和外場（下），HUD 顯示 BOTH ROOMS。星星門檻 ×1.8，客人量 ×2（`GameData.CustomerScale`，最終人數之後再調）
- 客人流程：進門在左邊 **Drop-off 櫃台**前排隊，第一個人按鈴（DING = 有人在櫃台需要你）→ 按 **E 接單**，衣服留在 Drop-off、客人離開 → 訂單卡倒數「客人回來的時間」→ 做好放到右邊 **Pickup 櫃台**先收錢，客人回來自己拿走；沒做好就在 Pickup 前排隊等、只付一半（等太久會暴怒，只付四分之一），但不會丟下衣服離開。每件衣服都要經過內場門邊的 **包裝台（Pack）**：做好的摺好裝綠色袋；沒有垃圾桶，洗壞的裝紅色袋、做不完想退件的長按 E 裝黃色袋（只裝袋、不摺，比較快），再交回 Pickup，客人來拿時賠錢（洗壞 1.5 倍、退件 0.5 倍）。細節見 Balancing.md
- **用圖不用字**：場地上的機台和物件底下不再寫名字（Table、Pack、Fix Bench、Drop-off、Pickup…），靠圖認。訂單卡上的步驟也改成一排站的小圖（`ProcessStepUtil.StationArt`）：做完的變淡、打勾；現在要去的那站全彩、底下紅線、輕輕跳動；之後的灰掉。有污漬、破損時前面多一個修補台（橘線），有瑕疵時先顯示瑕疵記號再接修補台，做好了顯示 Pickup 櫃台。多件訂單在同一張卡上每件衣服一橫排：先是那件衣服的圖，後面接它完整的流程（跟單件的卡一樣），卡片會跟著變高。訂單卡的圖示會裁掉空白邊（`PixelArt.Icon`），晾衣架這種留白多的圖也置中。步驟之間有小箭頭；卡片下方不再有「@ 在哪裡 / back in」那行，時間條代替。畫面上也拿掉了：下方操作鍵列、底部訊息字（`HUD.ShowToasts`，訊息改寫到 Console）、頂部另一間房狀態那行（`HUD.ShowControls` / `ShowOtherRoomLine`，都可以再打開）。左上角事件卡只剩圖示（事件顏色的框，有時限的事件下方有倒數條）。人在內場時前台有客人等，客人一按鈴，內場中間門口上方就跳出白色對話框，裡面一個鈴鐺（`DoorBellBubble`）響、搖晃，約 1.8 秒後收起；等下次有人按鈴再彈出。有人在前台時不跳。
- 地圖分 **外場 FRONT DESK**（客人排隊、櫃台接單交件）和 **內場 WORKSHOP**（所有機器），門在外場後牆正中間、內場下牆正中間，外場就在內場正下方，門是牆上真的開口，走過門口時鏡頭跟著老闆的位置上下移動到另一個房間（走到一半就停在一半，回頭就跟著回去）；外場兩個櫃台：Drop-off 7 格寬 5 個位置、Pickup 5 格寬 5 個位置；內場照工作流程排列（見 Balancing.md）
- 角色動作：素材包只有站立／走路，店長四個方向的拿衣服動作由 `CharacterAnimator` 在執行時從原圖改出來；客人也會用雙手拿衣服進門、取件後拿著離開
- 做錯不會直接丟掉：-1★ + 瑕疵 → **Fix Bench** 修好後從同一步繼續（三顆星扣光才壞）。去漬和修補是同一個站：衣服有問題（污漬或瑕疵）就拿去 Fix Bench，它會依問題用不同工具（噴劑＋刷子、海綿、針線、蒸氣機、染料），衣服上也看得出是哪種問題
- **衣物流程圖**：[`docs/ClothFlow.md`](docs/ClothFlow.md)；**數值／節奏設計**：[`docs/Balancing.md`](docs/Balancing.md)（每張單耗時怎麼算、什麼時候來客人）
- 美術：目前是 `PixelArt.cs` 程式產生的像素圖（加了陰影與立體面）；第三方角色素材見下方
- 選單 `Overwashed > Setup Prototype Scenes / Create Data Assets / Build Mac / Build Windows`
- Development build 作弊鍵：F1 生訂單、F2 小孩、F3 升級套件、F4 結束回合、F7 VIP、F8 +$500、F9 停電、F10 專注時刻、F11 泡泡大暴走、F12 超頻暴走、F5 迷幻薰衣草、F6 盲盒蒸氣（只在 development build）
- **數字鍵馬上觸發隨機事件**（所有 build 都可以用，方便測試和展示）：按 N 就發生第 N 個事件，順序和主選單事件小卡一樣（小卡上不顯示數字，只有我們自己知道）：1 升級套件、2 搗亂小孩、3 專注時刻、4 超頻暴走、5 奈米萬能洗劑、6 VIP、7 泡泡大暴走、8 迷幻薰衣草、9 停電、0 盲盒蒸氣、- 雙層洗衣籃、= 靜電塊魂（數字鍵盤也可以）。不管今天有沒有這個事件、條件夠不夠都會直接發生；同一個事件正在進行時會提示無法開始。給玩家的版本可以在 Balance 把 `eventHotkeys` 關掉
- 測試：執行檔加 `-selftest`（衣物流程＋節奏模型）或 `-playtest`（模擬完整遊玩流程：交件、修補、交換、遲到、機器放太久（發霉、起火、滅火）、多件單、袋子、每天的設定、商店、員工、換房間），結果寫在 Player.log 的 `[SELFTEST]`／`[PLAYTEST]` 行；`[PACING]` 行是每張單的估算耗時
- 新手教學：`Scripts/UI/TutorialPanel.cs`，共 15 頁：基本操作、一張訂單從頭到尾（`LessonDemo` 小動畫，含客人排隊的耐心條）、2～3 件的訂單（Bag Hooks 一起裝袋、全做完有獎金）、每種衣服各一頁（`ClothDemo`：衣服在各站之間跳著走，並列出不能去的機器）、出錯與修補、賺錢與賠錢、一天的星星（都是 `LessonDemo`）、危險與商店，接著兩頁是 12 種隨機事件的循環小動畫（`EventDemo`），然後是單人／雙人按鍵（鍵盤圖示）和觸發事件的數字鍵。翻頁會滑入，用 ← → / A D / Enter 翻頁。主選單 TUTORIAL、暫停選單、第一次開局都會打開；主選單背景有泡泡和飄過的衣服（`MenuBackdrop`）

### 隨機事件一覽（合併 `add_random_event` 後）

`prototype-events` 和 tonyxax 的 `add_random_event` 各自做了隨機事件，12/18 合併成一套：泡泡用我們的 FoamBurst 加上 tonyxax 的冒泡預警；我們的停電和 tonyxax 的 Blackout 合成一個事件；奈米萬能洗劑和雙層洗衣籃整個收進來。每天會出現哪些事件在 `DayConfig.Defaults()`（`Scripts/Data/DayConfig.cs`），間隔與持續時間在 `Assets/Resources/Data/Balance.asset`。

| 事件 | 遊戲效果 | 從第幾天 | 數字鍵（舊的 F 鍵） |
|---|---|---|---|
| 搗亂小孩／升級套件／VIP | 原本就有 | 2／1／3 | **2**／**1**／**6**（F2／F3／F7） |
| 專注時刻、超頻暴走 | 原本就有 | 2 | **3**／**4**（F10／F12） |
| **奈米萬能洗劑**（tonyxax） | 24 秒內保護衣物品質：做錯工序不扣星，也不跳過正確步驟。左上角顯示剩餘時間 | 2 | **5** |
| **泡泡大暴走** | 運轉中的洗衣機先冒泡 1.6 秒，地上半透明標出會噴到的範圍（tonyxax 的預警），接著泡泡噴出、流向排水孔，踩到像溜冰一樣滑；滑出去撞到牆、站台或人會暈眩 1.6 秒（頭上星星轉圈，不能動也不能工作），沒撞到就只是滑 | 3 | **7**（F11） |
| 迷幻薰衣草 | 原本就有 | 3 | **8**（F5） |
| **停電**（合併） | 內場機器全部停住、整片全黑（連名稱、進度條、提示都蓋住），只有角色身邊一小圈有光（tonyxax 的聚光燈 shader，雙人各一圈）和 Breaker 閃爍的紅燈，要摸黑到右牆的 Breaker 長按 E 才會恢復；外場照常 | 4 | **9**（F9） |
| 盲盒蒸氣 | 原本就有 | 4 | **0**（F6） |
| **雙層洗衣籃**（tonyxax） | 32 秒內可帶 3 件。P1 按 **Q**、P2 按 **/** 收衣，用 **Space**／**右 Ctrl** 取用最上面一件。搬 1／2／3 件時分別有 100%／80%／60% 移速。到期後仍可卸下已收進籃子的衣物 | 4 | **-** |
| 靜電塊魂 | 原本就有 | 5 | **=** |

**事件導演（什麼時候來、來哪一個）**：`RandomEventManager` 不再照每個事件各自的計時器排，而是：

- **什麼時候**：隨機擲骰，平均每 `eventMeanGap`（26 秒）一個，再乘上當天的「緊湊度」`eventIntensity`：開店就 ×1 → 中段 ×1.1 → 打烊前 ×1.3（中間平滑過渡；無盡模式在 `eventEndlessRamp` 360 秒後算「打烊前」）。開店頭 `eventWarmup` 8 秒不出事件，兩個事件至少隔 `eventMinSpacing` 12 秒。
- **哪一個**：加權抽籤，權重 = 基本權重（`eventWeights`，預設每個事件都是 1）× 新鮮度。
  - 新鮮度：今天還沒發生過的事件 ×`eventUnseenBonus`（2 倍）；每發生一次就 ×`eventRepeatFactor`（0.55），這個懲罰每 `eventForgetTime` 120 秒忘掉一次，所以剛來過的會少一陣子，久沒來的又會回來。
  - 發生過的事件至少要等自己間隔（`kidGap`、`foamGap`⋯）的 `eventCooldownShare` 60% 才會再被抽到；當天沒開的事件、尖峰時（負載超過 `eventMaxLoad`）的壞事件不會被抽；抽到但當下做不到的（例如沒有洗衣機在跑）就換下一個。
- 用數字鍵手動觸發的事件也會算進「發生過」。所有數字都在 Balance 裡調；每次事件發生 Console 會印出 `[EVENT]`，包含當下是一天的幾成、被抽中的機率和今天第幾次。

每個事件的名稱、圖示、顏色和「進行中要做什麼」集中在 `Scripts/UI/EventInfo.cs`：主選單的 12 張事件小卡和遊戲中左上角的事件卡都從這裡讀。左上角的卡片一個事件一張，跟訂單卡同步收合：新事件跳出 4 秒後收起，按 Tab（P2 按 Enter）打開訂單清單時才全部顯示。最多同時 3 張，最急的（停電、泡泡、小孩）排最上面，有時限的事件會顯示剩餘秒數。

以 `-eventtest` 啟動輸出的遊戲，可執行奈米洗劑、雙層籃、泡泡預警和停電燈光的測試，結果記在 Player.log 的 `[EVENTTEST]` 行。

### 11/25 回饋 → 對應改動

| 回饋 | 改了什麼 | 程式 |
|---|---|---|
| A 助教：Iron 成功的提示更明確 | 成功時 PERFECT! 大字、蒸氣、彈跳、音效、提示下一步；燙太久冒煙 BURNT!；集氣時即時提示 RELEASE NOW! / TOO HOT! | `IronStation` |
| A 助教：手上的衣服跟 table 上的互換 | 拿著東西對滿的桌子／櫃台／完成的機器／還沒開始的工作台按 Space 會直接交換 | `Station.TrySwap`、`MachineStation` |
| A 助教：流程更細緻，洗壞不要直接丟 | ★★★ 品質 + 瑕疵 + Fix Bench，修好從同一步繼續；遲到客人多等一下但付 50% | `ClothBase`、`HoldWorkStation`(Fix)、`OrderManager` |
| 物件貼圖更有立體感 | 所有物件／角色加陰影，桌子、櫃台、機器有正面與側面明暗 | `PixelArt`、`Fx.AddShadow` |
| 訂單用右上角 pop-up + 快捷鍵叫出訂單管理 | 新訂單只在右上角跳出精簡通知約 4 秒後滑走；按 Tab 展開／收合完整訂單列表（每張單的步驟、在哪、耐心、星等、金額），不再固定佔用右側 | `HUD` |
| 教學 | 每種衣服一頁，事件用循環小動畫呈現 | `TutorialPanel`、`ClothDemo`、`EventDemo` |
| 地圖分內外場，穿過門畫面轉換 | 外場有櫃台、紅龍柱、客人 NPC，通往內場的是雙向彈簧門（有人走過就往行進方向擺開、再彈回來），下牆有玻璃拉門的入口；內場只有機器；走過門鏡頭上下滑過去；上方一行顯示「另一個房間」發生的事 | `RoomManager`、`DoorPortal`、`Customer` |
| 隨機事件補足 | 新增 VIP 客人；事件由事件導演依時段和新鮮度加權抽，rush 時延後（原本的機器卡住、肥皂水滑倒後來拿掉了，改成機器放太久會發霉／起火） | `RandomEventManager` |
| UI 按鈕風格 | 圓角像素面板、按鈕有立體底邊、滑鼠移上去放大、按下去下沉 | `UIFactory`、`HoverGrow` |
| 金錢使用方式（雇用員工…） | B 商店：雇用 Runner（搬機器、把洗壞的衣服搬到包裝台、送件到 Pickup 櫃台）、Folder（幫忙在包裝台摺衣、幫洗壞的衣服裝袋／去漬），每 30 秒付薪水（員工頭上跳 -$15）；多一台洗衣機、咖啡角（客人耐心 +25%）。商店是圖示卡片；在商店和薪水花的錢不扣星星（星星看「收入 + 小費 − 退款 − 袋子」），一天結束時的結算畫面列出衣服、客人和每一類收支 | `ShopManager`、`Assistant` |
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

### 團隊美術（joy 畫的，在 git 裡）

`Assets/Resources/Art/Overwashed/` 是 joy 畫的像素素材表（每張 4 格、每格 128×128），會自動取代程式產生的圖：洗衣機、烘衣機、手洗盆、燙衣板、4 種污漬、**晾衣架**（`drying_rack_frame`，joy 的長晾衣架，4 個掛位、每格兩個夾子，掛位照她 slots.json 的座標；夾子會切出來疊在衣服上面。沒有這張圖時才退回晾衣繩 `clothesline_long`；站名也從 Drying Rack 改成 Clothesline，訂單卡上原本寫 Line，原本的 Bag Rack 改叫 Bag Hooks，避免和 Pack 搞混）、**洗衣籃**（`basket_*`，雙層洗衣籃事件時拿在手上，空／少／半滿／滿對應籃子裡 0～3 件，走路時衣服會跳），以及 **衣服四款 × 四色**（`garments/`，joy 的 garment-four-styles）：T 恤 紅／寶藍／黃／翠綠、襯衫（素材叫 `button_down`）淺藍／白／淺粉／海軍藍、毛衣 森林綠／莓紅／燕麥／麻灰、西裝 深海軍藍／黑／酒紅／白。每件衣服下單時隨機一個顏色（`ClothBase.ColorIndex`），櫃台、機台、訂單卡、摺衣和打包都是同一色；摺好的衣服還是程式畫的，顏色取自那張衣服圖的主色。舊的單色圖（`t_shirt_red`、`button_down_blue`、`sweater_green`、`suit_navy`）已經沒在用。

**joy 重畫的遊戲物件**（`Art/Overwashed/custom/<美術 key>.png`，來自 Laundromat 素材包的 Custom）：檔名就是 `PixelArt` 的 key，大多是原本程式圖的 4 倍解析度重畫。`PixelArt.Get` 找得到同名檔就用 joy 的圖，世界尺寸和定位點照原本的程式圖，所以位置、碰撞都不變；形狀差太多（長寬比差 20% 以上）會保留程式圖並在 Console 警告。目前換上的有：前台和工作區地板、牆、走廊、送洗／取件櫃台、Bag Hooks、袋子補給（滿／空）、斷路器、刷子、咖啡角、時鐘、公告、海報、價目表、壁架、窗戶、門墊、自動門和雙開門的每一格動畫、滅火器和架子、修補台、排水孔、包裝台、升級套件、盆栽、紅龍柱和繩子、桌子。沒放進來的：備用的復古地板牆面、另一版長櫃台、機台滾筒、熨斗（已經用 joy 之前的燙衣板動畫）、吊燈（形狀對不上）。前台另外用 long-counters 的 front_of_house：盆栽、掛鐘、壁架換成那組較細緻的版本（盆栽照原本高度、壁架照原本寬度，另一邊跟著圖的比例）；送件櫃台左端多了一個**服務鈴**（`Art/Overwashed/front/service_bell_*`，`ServiceBell`），客人按鈴時會換成響鈴那格並跳一下。長櫃台（480×144）沒有換：圖案和現在的櫃台一樣，但比例較扁，換上去要改前台排版。選單 Overwashed > Custom Art Report 會在 `Temp/` 輸出每張圖和程式圖的尺寸對照表和並排圖。原始檔（含 6 色衣服、帽 T、短褲、長褲、洗衣籃、晾衣繩）在 DC／「組員提供的素材」資料夾。

- 要換哪件衣服用哪張圖：`Scripts/Visual/ThirdPartyArt.cs` 的 `ClothMap`；機器、污漬：同檔的 `AnimMap`。
- 新增的圖放進這個資料夾就會用像素風設定匯入（`Editor/ThirdPartyArtImporter.cs`）。

### 第三方美術素材（不在 git 裡，從 DC 拿）

以下兩包像素素材的授權都**禁止再散佈原檔**，所以放在 git-ignore 的資料夾；**沒有這些檔案遊戲照樣能玩**，會自動改用程式產生的替代圖。

| 素材 | 放在哪裡 | 用在哪 |
|---|---|---|
| Pixel Townsfolk（by Anemon Creative） | `Assets/ThirdParty/Resources/Art/Townsfolk/`（保留原本的 `sheets/` 子資料夾） | 玩家（預設 Mailman）、搗亂小孩（Kid），四方向走路／待機動畫 |
| Pixel Bathroom & Laundry Icons（by reodesuxz） | `Assets/ThirdParty/Resources/Art/Icons/`（保留原本的 `PNG/32x32/...` 子資料夾） | 洗衣機、烘乾機、燙衣板、垃圾桶 |

- 拿到 DC 上的兩個資料夾後，改名成 `Townsfolk`、`Icons` 放到上表位置即可，Unity 會自動用像素風設定匯入（`Editor/ThirdPartyArtImporter.cs`）。
- 想換玩家角色：MainGame 場景的 `GameBootstrap` → `Player Character` 填 Townsfolk 的角色名（Waiter、Woman、Teen…）。
- 想關掉第三方美術：取消勾選 `GameBootstrap` → `Use Third Party Art`。
- 要換哪些物件用哪張圖示：`Scripts/Visual/ThirdPartyArt.cs` 的 `IconMap`。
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

8. **11/25 之後**：`ClothBase` 加了星等／瑕疵（`AddDefect`、`Repair`），`Deliver(int cash, int score)` 改由 OrderManager 算金額；`GameManager` 新增 `Elapsed`、`Repairs`、`LateDeliveries`、`MoneySpent`，回合長度與起始金額改讀 `Balance.asset`（起始金額 $500，之後改成 $250：開場只買得起一樣商店物品）。

**還沒做／之後可以做：** 正式美術、更多衣物種類、多關卡（不同 load curve）、員工 AI 更聰明（目前 Runner 只做固定兩件事）。
