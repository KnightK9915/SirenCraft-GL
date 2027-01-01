# SirenCraft-GL

[简体中文](README.md) · [繁體中文](README.zh-TW.md) · [English](README.en.md) · **日本語** · [한국어](README.ko.md)

[SirenCraft](https://github.com/extrant/SirenCraft) のグローバル版クライアント向けフォークです。5 言語の UI と従来の IPC に対応しています。ベンチマークは開発元の測定結果です。

## ゲーム内でのインストールと更新

`/xlsettings` の「実験的機能」タブでカスタムプラグインリポジトリに次の URL を貼り付けます。**+** を押し、有効になっていることを確認して保存します。

```text
https://raw.githubusercontent.com/KnightK9915/AetherPlaza/main/repo.json
```

旧 SirenCraft-GL 専用リポジトリの URL を削除し、上記の AetherPlaza に切り替えてください。すでに登録している場合は再登録不要です。

`/xlplugins` で **SirenCraft-GL** を検索してインストールします。以降はインストール済みプラグインの一覧から更新できます。

> `SirenCraft.dll` を手動で読み込んでいた場合は、先にその開発用プラグインを無効にしてください。元のプラグインと GL 版は内部名が同じ `SirenCraft` なので、同時に読み込まないでください。

## プラグインの表示言語

`/sirencraft` で設定を開き、先頭の行で言語を選ぶとすぐに保存されます。`/sirencraft lang ja` でも切り替えられます。指定できるコードは zh-cn、zh-tw、en、ja、ko です。対象はゲーム内のウィンドウとコマンドヘルプです。インストーラーの説明、ログ、オフライン CLI、IPC は原文のままです。

- 簡体字中国語は開発元の名称を使います。英語と日本語のアクション名と製作アイテム名は、Lumina でクライアントから ID ごとに取得します。
- 繁体字中国語と韓国語は[繁体字版](https://github.com/thewakingsands/ffxiv-datamining-tc)と[韓国語版](https://github.com/Ra-Workspace/ffxiv-datamining-ko/tree/refactor/csv)の Item、Action、CraftAction、Addon、Status を参照しています。ゲームデータと名称の権利は SQUARE ENIX に帰属します。
- 繁体字版で不足しているアイテム名 488 件、Action 46843、Addon 14218 は、データが揃うまで簡体字から変換した表記を使います。未翻訳の新規アイテムは英語で表示します。
- 翻訳は `plugin/SirenCraft.Plugin/Locale` にあります。`UI.txt` はキー、簡体字、繁体字、英語、日本語、韓国語の順に縦棒で区切ります。`Regional.tsv` はシート名、行 ID、繁体字、韓国語の順です。どちらも DLL に埋め込むため、編集後は再ビルドしてください。
- `python -X utf8 -I tools/check_locale.py` でプレースホルダー、キー、収録範囲を確認できます。LocalExport のビルド後に sqpack のパスを引数に追加すると、英語と日本語の製作状態名も照合できます。

## ローカルでのビルドと更新

.NET 10 SDK、Python 3.10 以上、グローバル版の Dalamud API 15 を用意し、リポジトリのルートで PowerShell から実行します。

同梱データは同じバージョンのグローバル版から抽出したものと一致し、そのまま使えます。開発用ライブラリの場所を変更した場合は、現在のシェルで `DALAMUD_HOME` に `Lumina.dll` のあるフォルダーを指定してください。

```powershell
python -B -X utf8 -I tools/update_gl.py --keep-net
```

ゲームの場所は XIVLauncher の設定から読み取ります。`--game "D:\Games\FFXIV"` でインストール先または game フォルダーを指定できます。`--check` は抽出と比較のみ、`--dry-run --keep-net` は自己テストまで実行します。通常の更新ではテスト合格後にデータを差し替えてビルドし、旧データは `backup` に保存します。

英語のアクション説明をレベル別に解析し、`action_effects.tsv` に出力します。アクションに変更があると更新が止まります。差分を確認し、必要に応じてシミュレーターを修正してから `--skills-checked` を付けて再実行してください。自己テストへの合格は引き続き必要です。アクションの数値とレベル上限はプログラムに組み込まれるため、表を編集したら再ビルドしてください。

- Dalamud 付属の Lumina でローカルの sqpack から英語のシートを読みます。ゲームの言語設定は変わりません。構造が `tools/LocalExport/layout.json` と異なる場合は処理が止まります。列を確認してからシグネチャを更新してください。
- レシピ、装備、食事、薬品、マテリアはアイテム ID、アクションはアクション ID を基に中国語名を引き継ぎ、不足分は英語で表示します。`data` 内の名称データ、状態の出現率、装備セット、テストデータ、モデルは残してください。
- `plugin/SirenCraft.Plugin/bin/Release/SirenCraft.dll` を読み込みます。依存ファイルと data フォルダーはそのまま残してください。内部名は SirenCraft のため、元のプラグインとの同時読み込みは避けてください。
- `/sirencraft demo` の後、製作練習で工数、品質、耐久、状態、ホットバーの強調表示、振り返りを確認してください。自動実行は初期設定でオフです。

## 工房日誌

設定で昼と夜のテーマを切り替えられます。`/sirencraft records` でローカルの製作記録を開きます。消去を再確認すると全月分の記録が消え、統計もリセットされます。

コスモエクスプローラーでは製作中の品が何個目かを判定し、ミッション共通のアクション使用回数を後の製作に残します。必要個数が変動する高難度ミッションは対象外です。収集品は最高ランクの基準で 700 点、品質最大で 1,000 点です。多くのミッションでは全品満点で金評価になるため、品質最大を目指します。現在の得点と金評価の基準も表示します。

## 概要

FINAL FANTASY XIV の製作支援ツールです。アクションごとに現在の状態と残りのリソースから次の一手を計算します。通常レシピ、収集品、レベル上げ、高難易度レシピに共通の計算エンジンを使います。

ソルバー、グローバル版 Dalamud プラグイン、オフラインシミュレーター、学習と評価用のコードを収録しています。

![ソルバー 21 構成とレシピ 56 件の比較](results/全景.png)

## ベンチマーク

icexiv の [craft-solver-bench](https://github.com/icexiv/craft-solver-bench) でパッチ 2.0～7.55 の 56 レシピ（うち高難易度 19 件）を評価しました。製作状態と乱数列は全ソルバー共通です。

| | 全 56 件 | 高難易度 19 件 | 高難易度の 1 手あたり |
|---|---|---|---|
| **SirenCraft** | **98.3%** | **97.9%** | 1 ms |
| SirenCraft、探索を 1 段深くした場合 | 98.3% | 97.7% | 12 ms |
| icexiv 最強設定（作者公表値） | 98.0% | 95.8% | |
| icexiv 最強設定（開発元で再測定） | 97.8% | 95.4% | 43 ms |

![パッチ別の結果](results/分区.png)

高難易度では主に 6.x のモーエンツール関連で差がつき、icexiv を約 2 ポイント上回りました。全体では誤差の範囲内で、7.x の通常レシピはやや下回りました。

元の試行回数は各 30～50 回です。開発元で各 200 回に増やすと全体 98.1%、高難易度 97.7% でした。1 段深くすると 98.2%、97.8% で、計算時間が約 10 倍になるため標準は 2 段です。

達成率は最高ランクのみを集計しています。次の図はゲーム内の報酬に基づく得点です。

![報酬に基づく得点](results/规则得分.png)

メモリ使用量は 91 MB で、Rust 製の icexiv は十数 MB です。処理負荷を以下に示します。

![処理負荷](results/开销.png)

装備が不足すると達成率を見積もり、必要なら目標を下げます。装備が 10 または 20 レベル低い場合、icexiv より満点率は低くなりますが、製作失敗も大幅に減ります。

![装備不足時の結果](results/低装.png)

レシピごとの得点、手数、所要時間は `results/` にあります。

## 計算の仕組み

製作はアクションの成否と次の状態の確率が既知の一人用の意思決定問題です。学習した評価関数と深さを限定した期待値探索（expectimax）を組み合わせ、各結果を確率で重み付けします。同じ局面なら同じ手を提案します。

**評価関数** はアクションの結果が確定し、次の状態が判明する直前を評価します。347 次元の疎な入力、256 → 32 → 32 の隠れ層、約 9.8 万パラメーターの MLP が、時間割引後の達成確率と残り時間を出力します。固定特徴は NNUE と同様に開始時に一度だけ加算します。256 ビット SIMD による推論は約 1 マイクロ秒です。

**特徴量** は残り工数と品質をそれぞれ基本の作業量と加工量で割り、区分線形に符号化します。状態の出現率、最大耐久、習得済みアクションも入力します。レシピ ID を使わず、装備やレベルが変わっても同じモデルを使えます。

**探索** は標準で 2 段です。使用可能な手の上位 6 件を展開し、現在の最良値の 80% 未満を枝刈りします。成否と状態ごとに分岐し、次の層で全候補を評価して最大値を返します。価値から所要時間と時間単価の積を引き、達成率が近い場合は速い手を選びます。

**段階別の目標** は収集品と HQ 製作に適用します。最高ランクの確率が 80% 未満なら、ルートで各段階の報酬を加重平均します。必要品質がある場合は達成確率のみを最適化します。

**学習** は自己対戦と近似価値反復を使います。ε-greedy 方策で手を選び、全アクションと状態について 1 ステップのベルマン更新を行い、TD(λ) で結果を伝えます。リプレイバッファは 300 万件で、Adam により達成確率は交差エントロピー、時間は二乗誤差で学習します。1 万 3 千件以上のレシピを 772 群に分類し、レベル、能力値、マイスター資格、マニピュレーションの習得有無を無作為に選びます。難易度、耐久、状態確率を変え、途中から始めるケースも設けます。学習は CPU のみで行います。

ソルバーは純粋な C# で実装され、外部ライブラリもネットワーク接続も不要です。

## プラグイン

データ更新後はプラグインだけをビルドできます。

```powershell
dotnet build plugin/SirenCraft.Plugin -c Release
```

Dalamud の開発用プラグインのパスに `plugin/SirenCraft.Plugin/bin/Release/SirenCraft.dll` を追加してください。

製作中は製作画面の横に次のアクション、達成確率、残り時間を表示し、ホットバーの該当アクションを強調します。候補や続く手順、確率の推移を示すパネルは設定から非表示にできます。

- `/sirencraft` 設定を開く
- `/sirencraft demo` ゲーム内で操作せず製作をシミュレートする
- `/sirencraft review` 直前の製作を振り返る

「自動でアクションを実行」は**初期設定でオフ**です。待機時間は標準で 500 ミリ秒です。この機能の使用はゲームの利用規約に違反し、アカウント停止の恐れがあります。

製作記録はローカルにのみ保存され、キャラクター名やワールド名を含みません。記録は無効にできます。

### 他のプラグインから利用する

Dalamud IPC で基本型と JSON を渡します。DLL 参照は不要です。

```csharp
var solve = pi.GetIpcSubscriber<string, string>("SirenCraft.Solve");
var reply = solve.InvokeFunc("""{ "recipe": 38253, "craftsmanship": 5700, "control": 5600, "cp": 650, "level": 100 }""");
// { "ok": true, "name": "闲静", "actionId": 100394, "chance": 0.8, "seconds": 170.4, ... }
```

製作中は `SirenCraft.GetNextAction` が次のアクション ID を返し、`SirenCraft.AdviceChanged` が提案の変更を通知します。[呼び出し例](plugin/示例/调用示例.cs)も参照してください。他のプラグインから自動実行を有効にはできません。

## 現在の制限

- レベル 90 以上の通常レシピで「高品質」になる確率には 12% と 25% の説があります。データが不足しているため、暫定的に 18% としています。
- 製作設備の効果が必須のレシピには未対応です。
- ゲーム更新後はローカルデータを再抽出し、製作画面とアクションの仕様を確認してください。

## オフラインシミュレーター

```powershell
dotnet build src/SirenCraft.Cli -c Release
dotnet src/SirenCraft.Cli/bin/Release/net10.0/sirencraft.dll selftest
dotnet src/SirenCraft.Cli/bin/Release/net10.0/sirencraft.dll play 38253 --preset high --specialist
```

引数なしで実行するとコマンド一覧が表示されます。

## ベンチマークの再現

craft-solver-bench をダウンロードし、`runner` に `tools/bench/runner-windows.patch` を適用して Cargo でビルドします。Linux 専用のランナーのプロセス起動とメモリ測定だけを Windows 向けに変更し、シミュレーターと乱数はそのまま使います。続いて次を実行します。

```powershell
dotnet build tools/bench -c Release
python -X utf8 -I tools/bench/run.py --bench <benchmark-dir> --runner <bench-runner.exe> --cmd "dotnet tools/bench/bin/Release/net10.0/sirencraft-bench.dll" --out results/bench/sirencraft.json
python -X utf8 -I tools/chart/charts.py --bench <benchmark-dir>
```

`tools/train` で CPU のみを使って学習できます。ゲーム更新後に `tools/update_gl.py` を実行すると、ローカルデータを抽出し、必要に応じて追加学習します。新旧モデルの対戦で性能が落ちていなければ更新します。

## 謝辞

比較対象の [icexiv-craft](https://github.com/icexiv/icexiv-craft) の作者がベンチマークも作成しました。製作ルールの確認には [Artisan](https://github.com/PunishXIV/Artisan)、[Craftimizer](https://github.com/WorkingRobot/Craftimizer)、[raphael-rs](https://github.com/KonaeAkira/raphael-rs)、[Teamcraft](https://github.com/ffxiv-teamcraft/simulator) を参考にしました。中国語名の出典は [ffxiv-datamining-cn](https://github.com/thewakingsands/ffxiv-datamining-cn) です。詳細は [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) をご覧ください。

コードは MIT ライセンスです。ゲームデータと名称の権利は SQUARE ENIX に帰属します。本プロジェクトは同社とは無関係です。
