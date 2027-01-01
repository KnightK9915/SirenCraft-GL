# SirenCraft-GL

[简体中文](README.md) · **繁體中文** · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

[SirenCraft](https://github.com/extrant/SirenCraft) 的國際服分支，提供五種介面語言，沿用原版 IPC。下方評測數據來自上游。

## 遊戲內安裝與更新

輸入 `/xlsettings`，在「實驗性」分頁找到第三方外掛程式儲存庫。貼上下方網址，按 **+**，確認已啟用並儲存。

```text
https://raw.githubusercontent.com/KnightK9915/AetherPlaza/main/repo.json
```

已使用舊版獨立庫的使用者請移除舊網址，改用上方的 AetherPlaza 網址。已加入 AetherPlaza 的使用者無需重複加入。

輸入 `/xlplugins`，搜尋 **SirenCraft-GL** 並安裝。日後可在已安裝的外掛程式中檢查更新。

> 若曾手動載入 `SirenCraft.dll`，請先停用對應的開發版外掛。原版和 GL 版共用內部名稱 `SirenCraft`，請勿同時載入。

## 外掛程式語言

輸入 `/sirencraft`，在設定第一列切換語言，變更會立即儲存。也可以輸入 `/sirencraft lang zh-tw`。支援 zh-cn、zh-tw、en、ja、ko。只有遊戲內視窗與指令說明會切換語言，安裝程式簡介、日誌、離線命令列及 IPC 仍使用原文。

- 簡中沿用上游名稱。英文與日文透過 Lumina 依 ID 從本機用戶端讀取技能與成品名稱。
- 繁中與韓文取自[繁中資料表](https://github.com/thewakingsands/ffxiv-datamining-tc)和[韓文資料表](https://github.com/Ra-Workspace/ffxiv-datamining-ko/tree/refactor/csv)的 Item、Action、CraftAction、Addon 及 Status。遊戲資料與名稱歸 SQUARE ENIX 所有。
- 繁中表缺少 488 個成品名稱、Action 46843 和 Addon 14218，暫時由簡中轉換，待新版資料補齊。缺少譯名的新物品會顯示英文。
- 譯文位於 `plugin/SirenCraft.Plugin/Locale`。`UI.txt` 以直線分隔鍵值、簡中、繁中、英文、日文、韓文。`Regional.tsv` 依序為資料表名稱、列 ID、繁中、韓文。兩者都內嵌於 DLL，修改後須重新編譯。
- 執行 `python -X utf8 -I tools/check_locale.py` 檢查預留位置、鍵值與詞條涵蓋率。建置 LocalExport 後可附加本機 sqpack 路徑，核對日英文製作狀態名稱。

## 本機建置與更新

安裝 .NET 10 SDK、Python 3.10 以上版本和國際服 Dalamud API 15，在專案根目錄用 PowerShell 執行下列指令。

內建資料與同版本國際服用戶端匯出結果一致，可直接使用。若開發套件不在預設位置，請在目前的終端機將 `DALAMUD_HOME` 設為包含 `Lumina.dll` 的目錄。

```powershell
python -B -X utf8 -I tools/update_gl.py --keep-net
```

程式會讀取 XIVLauncher 的遊戲路徑。也可加上 `--game "D:\Games\FFXIV"` 指定安裝目錄或 game 目錄。`--check` 只匯出並比對，`--dry-run --keep-net` 會再執行自我測試。一般更新通過測試後才會替換資料並建置外掛，舊資料保存在 `backup`。

程式會依等級解析本機英文技能說明，產生 `action_effects.tsv`。技能有變動時會暫停更新。逐項核對差異並修正相關規則後，再加上 `--skills-checked` 重跑。仍須通過自我測試。技能數值和等級上限會編入程式，修改資料表後請重新編譯。

- 使用 Dalamud 附帶的 Lumina 讀取本機 sqpack 英文表，不會改變遊戲語言。結構與 `tools/LocalExport/layout.json` 不符時會停止，請先核對欄位再更新結構簽章。
- 配方、裝備、食物、藥品和魔晶石依物品 ID，技能依技能 ID 沿用中文名稱，缺少時顯示英文。請保留 `data` 內的名稱來源、狀態機率、配裝、測試集與模型。
- 載入 `plugin/SirenCraft.Plugin/bin/Release/SirenCraft.dll`，保留同目錄的相依檔案與 data 子目錄。內部名稱仍為 SirenCraft，請勿同時載入原版。
- 先執行 `/sirencraft demo`，再用練習製作確認進展、品質、耐久、狀態、技能提示與回顧。自動使用技能預設關閉。

## 工坊手記

可在設定中切換日間與夜間外觀。用 `/sirencraft records` 瀏覽本機製作紀錄。再次確認清空後，會刪除所有月份的紀錄並重設統計。

宇宙探索任務會顯示目前製作件數，並為後續製作預留宇宙穩手、奇蹟之材等共用技能次數。件數不固定的超難任務不會預留。任務收藏品達到最高門檻只有 700 分，品質全滿才有 1,000 分。多數任務要每件滿分才能拿到金星，因此求解器會繼續提升品質，並顯示目前分數與金星門檻。

## 專案簡介

這是《FINAL FANTASY XIV》的製作求解器。每次使用技能後，會根據目前狀態與剩餘資源重新計算下一步。一般、收藏品、練等與高難度配方都使用同一套算法。

儲存庫包含求解器、國際服 Dalamud 外掛、離線模擬器，以及訓練和評測的完整程式碼。

![21 組求解器 × 56 道配方](results/全景.png)

## 評測結果

使用 icexiv 的 [craft-solver-bench](https://github.com/icexiv/craft-solver-bench) 題庫和模擬器。共 56 道 2.0 至 7.55 的配方，其中 19 道為高難度。所有求解器使用相同的製作狀態和亂數序列。

| | 全部 56 道 | 高難度 19 道 | 高難度每步耗時 |
|---|---|---|---|
| **SirenCraft** | **98.3%** | **97.9%** | 1 ms |
| SirenCraft，多搜尋一層 | 98.3% | 97.7% | 12 ms |
| icexiv 最強設定，作者公布 | 98.0% | 95.8% | |
| icexiv 最強設定，上游重測 | 97.8% | 95.4% | 43 ms |

![依版本比較](results/分区.png)

高難度領先 icexiv 約 2 個百分點，主要來自 6.x 的莫雯水城配方。整體差距在誤差範圍內，7.x 一般配方則稍微落後。

原評測每題只有 30 至 50 次。上游將每題增至 200 次後，整體與高難度分別為 98.1% 和 97.7%，加深一層為 98.2% 和 97.8%。後者耗時約十倍，因此預設搜尋兩層。

達標率只計算最高等級。下圖改依遊戲實際獎勵計分。

![依遊戲規則計分](results/规则得分.png)

記憶體用量為 91 MB，Rust 實作的 icexiv 約十多 MB。下圖比較運算開銷。

![運算開銷](results/开销.png)

裝備不足時會評估達標機率，必要時改以較低等級為目標。裝備低 10 或 20 級時，滿分率低於 icexiv，製作失敗的次數也少很多。

![裝備不足時的表現](results/低装.png)

`results/` 收錄每道配方的原始成績、步數與耗時。

## 求解原理

製作是帶有隨機轉移的單人決策問題。技能成敗與下一個狀態的機率已知。求解器結合學習得到的估值函數與有限深度期望搜尋（expectimax），精確加權每種結果。相同局面會得到相同建議。

**估值函數** 評估技能結算後、下一個狀態揭曉前的局面。MLP 使用 347 維稀疏輸入，隱藏層為 256 → 32 → 32，約 9.8 萬個參數，分別預測時間折扣後的達標機率與剩餘時間。固定特徵如同 NNUE 累加器，只在開局累加一次。手寫 256 位元 SIMD 前向運算約需 1 微秒。

**特徵** 將剩餘進展與品質除以基礎作業和加工值，再做分段線性編碼。輸入也包含狀態分布、最大耐久與已解鎖技能。模型不讀取配方編號，可跨裝備、配方與等級共用。

**搜尋** 預設兩層。先將可用技能排序，展開前六個，剪去估值低於目前最佳值 80% 的分支。逐一計算成敗和各狀態，在下一層評估全部候選並回傳最高值。最終以「價值 − 用時 × 時間單價」選擇，勝算相近時優先較快的路線。

**多級目標** 收藏品與 HQ 的最高級達標機率低於 80% 時，根節點改以各級獎勵的加權和評估。設有必要品質的配方只追求達標機率。

**訓練** 使用自我對弈與近似價值迭代。以 ε-貪婪策略選擇技能，對所有技能和狀態做一步 Bellman 更新，再用 TD(λ) 回傳結果。回放緩衝區容量為 300 萬筆，Adam 分別以交叉熵和平方誤差優化達標率與用時。逾 1.3 萬道配方依參數歸為 772 組。隨機選取等級、三項屬性、專家資格與掌握習得狀態，調整難度、耐久和狀態機率，部分訓練從隨機中盤開始。全程只用 CPU。

求解器以純 C# 撰寫，不依賴第三方套件，也不連網。

## 外掛程式

更新資料後，可單獨編譯外掛程式。

```powershell
dotnet build plugin/SirenCraft.Plugin -c Release
```

在 Dalamud 的開發外掛程式路徑中加入 `plugin/SirenCraft.Plugin/bin/Release/SirenCraft.dll`。

製作開始後，旁邊的視窗會顯示建議技能、達標機率與預計剩餘時間，並標示快捷列上的技能。引擎面板列出候選技能、後續步驟與機率走勢，可在設定中關閉。

- `/sirencraft` 開啟設定
- `/sirencraft demo` 執行離線模擬，不影響遊戲
- `/sirencraft review` 回顧上一次製作

「自動使用技能」**預設關閉**，間隔預設為 500 毫秒。此功能違反遊戲規章，有帳號遭停權的風險。

製作紀錄只儲存在本機，不含角色名稱與伺服器。可關閉紀錄功能。

### 供其他外掛使用

透過 Dalamud IPC 傳送基本型別與 JSON，無須參照 DLL。

```csharp
var solve = pi.GetIpcSubscriber<string, string>("SirenCraft.Solve");
var reply = solve.InvokeFunc("""{ "recipe": 38253, "craftsmanship": 5700, "control": 5600, "cp": 650, "level": 100 }""");
// { "ok": true, "name": "闲静", "actionId": 100394, "chance": 0.8, "seconds": 170.4, ... }
```

製作時 `SirenCraft.GetNextAction` 傳回下一個技能 ID，`SirenCraft.AdviceChanged` 在建議變更時發出通知。可參考[呼叫範例](plugin/示例/调用示例.cs)。其他外掛無法開啟自動使用技能。

## 目前限制

- 90 級以上一般配方的高品質狀態機率有 12% 與 25% 兩種說法。資料仍不足，暫以 18% 計算。
- 尚未支援需要製作設施狀態的配方。
- 遊戲更新後須重新匯出本機資料，確認製作介面與技能規則。

## 離線模擬

```powershell
dotnet build src/SirenCraft.Cli -c Release
dotnet src/SirenCraft.Cli/bin/Release/net10.0/sirencraft.dll selftest
dotnet src/SirenCraft.Cli/bin/Release/net10.0/sirencraft.dll play 38253 --preset high --specialist
```

不帶參數執行即可列出所有指令。

## 重現評測

下載 craft-solver-bench，為 `runner` 套用 `tools/bench/runner-windows.patch`，再用 Cargo 編譯。原版只支援 Linux，修補程式只調整程序啟動與記憶體測量，模擬器和亂數保持不變。接著執行下列指令。

```powershell
dotnet build tools/bench -c Release
python -X utf8 -I tools/bench/run.py --bench <benchmark-dir> --runner <bench-runner.exe> --cmd "dotnet tools/bench/bin/Release/net10.0/sirencraft-bench.dll" --out results/bench/sirencraft.json
python -X utf8 -I tools/chart/charts.py --bench <benchmark-dir>
```

`tools/train` 只使用 CPU 訓練模型。遊戲更新後執行 `tools/update_gl.py`，即可從本機匯出資料並視需要追加訓練。新舊模型對戰後，表現沒有退步才會替換。

## 致謝

[icexiv-craft](https://github.com/icexiv/icexiv-craft) 是主要評測對手，作者也提供了評測集。[Artisan](https://github.com/PunishXIV/Artisan)、[Craftimizer](https://github.com/WorkingRobot/Craftimizer)、[raphael-rs](https://github.com/KonaeAkira/raphael-rs)、[Teamcraft](https://github.com/ffxiv-teamcraft/simulator) 協助核對遊戲規則。上游中文名稱來自 [ffxiv-datamining-cn](https://github.com/thewakingsands/ffxiv-datamining-cn)。詳見 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

程式碼採用 MIT 授權。遊戲資料與名稱歸 SQUARE ENIX 所有，本專案與該公司無關。
