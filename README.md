# SirenCraft-GL

**简体中文** · [繁體中文](README.zh-TW.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

[上游 SirenCraft](https://github.com/extrant/SirenCraft) 的国际服分支，提供五种界面语言，保留原版 IPC。下方评测成绩来自上游。

## 游戏内安装与更新

输入 `/xlsettings`，在「实验性」选项卡找到第三方插件仓库。粘贴下方地址，点击 **+**，确认启用并保存。

```text
https://raw.githubusercontent.com/KnightK9915/AetherPlaza/main/repo.json
```

已使用旧版独立库的用户请移除旧地址，改用上方的 AetherPlaza 地址。已添加 AetherPlaza 的用户无需重复添加。

输入 `/xlplugins`，搜索 **SirenCraft-GL** 并安装。以后在「已安装插件」中检查更新。

> 如果之前手动加载过 `SirenCraft.dll`，先禁用对应的开发插件。原版和 GL 版共用内部名称 `SirenCraft`，请勿同时加载。

## 插件语言

输入 `/sirencraft` 在首行切换语言，设置立即保存。也可使用 `/sirencraft lang zh-cn`、`zh-tw`、`en`、`ja`、`ko`。语言只影响游戏内插件窗口和命令帮助，安装器简介、日志、离线命令行和 IPC 仍沿用原文。

- 简体中文沿用上游名称。英文和日文通过 Lumina 按 ID 从本机客户端读取技能及配方成品名。
- 繁中和韩文词表来自 [繁体中文客户端表](https://github.com/thewakingsands/ffxiv-datamining-tc) 和 [韩国客户端表](https://github.com/Ra-Workspace/ffxiv-datamining-ko/tree/refactor/csv)，使用 Item、Action、CraftAction、Addon 和 Status。游戏数据及名称归 SQUARE ENIX 所有。
- 繁中原始表缺少 488 个成品名、Action 46843 和 Addon 14218，暂用对应简中名称转繁体。后续更新时优先用新版表覆盖。未收录的新物品在缺少区域译名时显示英文。
- 在 `plugin/SirenCraft.Plugin/Locale` 维护译文。UI.txt 每行依次为键、简中、繁中、英文、日文、韩文，以竖线分隔。Regional.tsv 的列依次为表名、行 ID、繁中、韩文。两份资源随 DLL 内嵌，修改后需重新编译。
- 运行 `python -X utf8 -I tools/check_locale.py` 检查占位符、键和词条覆盖率。构建 LocalExport 后可追加本地 sqpack 路径，核对日英制作状态名称。

## 本机构建与更新

安装 .NET 10 SDK、Python 3.10+ 与国际服 Dalamud API 15。使用 PowerShell 在项目根目录运行以下命令。

内置数据与同版本国际服客户端导出结果一致，可直接使用。若开发库不在默认目录，请在当前终端将 `DALAMUD_HOME` 设为包含 `Lumina.dll` 的目录。

```powershell
python -B -X utf8 -I tools/update_gl.py --keep-net
```

脚本从 XIVLauncher 配置读取游戏目录。也可以追加 `--game "D:\Games\FFXIV"`，指向含 game 的安装目录或 game 目录本身。`--check` 仅导出并比较差异，`--dry-run --keep-net` 还会运行自检。正常更新通过自检后才替换数据并构建插件，旧数据保存在 backup 目录。

脚本按等级解析本机英文技能说明，生成 `action_effects.tsv`。若技能有变化，更新会暂停。逐项核对差异、修正相关规则后，再加 `--skills-checked` 重跑。自检仍须通过。技能数值和满级会编入程序，改表后请重新编译。

- 使用当前 Dalamud 的 Lumina 读取本机 sqpack 中的英文表，不改变客户端语言。表结构与 `tools/LocalExport/layout.json` 不匹配时停止，先核对字段再更新结构签名。
- 配方、装备、食药、魔晶石按物品 ID 复用已有中文名，技能按技能 ID 复用中文名。缺少翻译时显示英文。请保留 data 中的名称来源、球色概率、配装、测试集和模型。
- 从发行目录加载 `plugin/SirenCraft.Plugin/bin/Release/SirenCraft.dll`，保留同目录依赖及 data 子目录。内部名称沿用 SirenCraft，请勿与原版同时加载。
- 先运行 `/sirencraft demo`，再用练习制作核对进展、品质、耐久、球色、技能高亮及复盘。自动按技能默认关闭。

## 工坊手记

在设置中切换日间和夜间外观。输入 `/sirencraft records` 浏览本地制作记录。清空操作会在二次确认后删除所有月份的制作记录并重置统计。

做宇宙探索任务时，它会认出当前任务做到第几件，宇宙稳手和奇迹之材这类整个任务共用的次数会给后面的留着（【超难】任务件数不固定，就不留）。任务收藏品过了最高档只有 700 分，满品质才是 1000 分；绝大多数任务的金星线正好等于每件都做满，所以会一直冲到满。提示里也会写金星要几分、已经有几分。

## 项目介绍

最终幻想14 的生产求解器。每按一下技能，它看着当前的球色和剩余资源重新算下一步，普通、收藏品、练级和高难配方用的是同一套东西。

仓库里有求解器本体、国际服 Dalamud 插件、一个能离线跑的模拟器，还有训练和评测用的全部代码。

![21 组求解器 × 56 道配方](results/全景.png)

## 成绩

题目和裁判都用 icexiv 的模拟评测 [craft-solver-bench](https://github.com/icexiv/craft-solver-bench)：56 道配方，从 2.0 到 7.55，19 道是高难。每家遇到的球色和随机数完全一样。

| | 全部 56 题 | 高难 19 题 | 高难每步思考 |
|---|---|---|---|
| **SirenCraft** | **98.3%** | **97.9%** | 1 毫秒 |
| SirenCraft，多看一层 | 98.3% | 97.7% | 12 毫秒 |
| icexiv 最强档，作者公布 | 98.0% | 95.8% | |
| icexiv 最强档，在我们机器上重跑 | 97.8% | 95.4% | 43 毫秒 |

![按版本分区](results/分区.png)

高难比 icexiv 高 2 个百分点左右，主要赢在 6.x 莫雯水城那几道。全部 56 题只差零点几，在误差里，算打平；7.x 的常规配方我们还落后一点。

这套题一题只打 30 到 50 局，运气成分不小，所以我们自己又每题打了 200 局：98.1% / 97.7%，多看一层是 98.2% / 97.8%。差别小到可以不管，速度却差十倍，所以默认看 2 层。

达标率只看有没有到最高档。按游戏实际给的东西算分是这样：

![规则得分](results/规则得分.png)

内存是短板，91 MB，icexiv 是 Rust 写的，只要十来 MB。算得倒是不慢：

![开销](results/开销.png)

装备跟不上的时候，它会先估一下把握，够不到满分就改冲低一档。代价是装备低 10 级、20 级时满分率不如 icexiv，换来的是做坏的少得多：

![装备跟不上时](results/低装.png)

原始数据都在 `results/`，每道题的成绩、步数、耗时都能查到。

## 它是怎么算的

生产是一个带随机转移的单人博弈：技能可能失败，下一个球色是抽出来的，但两者的概率都已知。所以这里没有用蒙特卡洛，而是一个学出来的估值函数加有限深度的期望搜索（expectimax），概率全部精确加权，同一个局面永远给出同一个答案。

**估值函数。** 估的是后状态（afterstate），也就是技能已经结算、下一个球色还没揭晓的那一刻。网络是 347 维稀疏输入的小型 MLP，256 → 32 → 32，约 9.8 万个参数，两个输出头：一个是带时间折扣的达标概率，一个是剩余用时。球色分布、耐久上限、已解锁技能这些整局不变的特征只在开局累加一次，思路和 NNUE 的累加器相近。前向用 256 位 SIMD 手写，一次大约 1 微秒。

**特征。** 剩余进展和剩余品质都除以人物的基础作业、基础加工值，换成“还差几倍”，再做分段线性编码。球色分布、最大耐久、已解锁的技能也是输入。网络看不到配方编号，换装备、换配方、换等级都只是换一组输入，不用为每个配方单独训练。

**搜索。** 默认 2 层。根节点先用网络给所有合法技能粗排，取前 6 个往下展开，粗估不到当前最优 80% 的直接剪掉；每种成败、每种球色各走一支，到了下一层再用网络给全部候选技能估值，取最好的往回传。最后按“价值 − 用时 × 时间单价”选，胜率接近时走快的那条。

**多档目标。** 收藏品和 HQ 不是非成即败。最高档的把握低于 80% 时，根节点改用各档收益的加权和做估值，由搜索自己决定是继续冲还是稳稳拿下一档。必要品质的配方没有退路，只优化达标概率。

**训练。** 自我对弈加近似值迭代。ε-贪心走子，路过的每个后状态都对全部技能和球色做一次完整的一步 Bellman 备份，再用 TD(λ) 把后面的结果往回传；样本进 300 万条的回放池，Adam 优化，达标概率用交叉熵，用时用平方误差。1.3 万多个配方按参数归并成 772 道题，每局随机抽等级、三维、专家身份和掌握是否习得，并扰动难度、耐久和球色概率，免得网络背题。还有一部分局从随机的中盘局面开始，补上正常对局很少走到的状态。整个过程只用 CPU。

求解器是纯 C#，没有第三方依赖，不联网。

## 插件

已更新过数据时，可单独编译插件。

```powershell
dotnet build plugin/SirenCraft.Plugin -c Release
```

然后在“开发插件位置”里填上 `plugin/SirenCraft.Plugin/bin/Release/SirenCraft.dll`。

开始制作后，窗口会贴在制作界面旁边，告诉你下一步按什么、有几成把握、大概还要多久，热键栏上对应的技能也会框出来。下面还有一块引擎面板，列出候选走法、后续变化和把握的走势，嫌占地方可以在设置里关掉。

- `/sirencraft` 打开设置
- `/sirencraft 演示` 用模拟器演一局，不碰游戏
- `/sirencraft 复盘` 看上一局哪步是运气，哪步按错了

有个“自动按技能”的开关，**默认关着**。两个技能之间的间隔默认 500 毫秒。它违反游戏条款，有封号风险，开不开自己决定。

制作记录只存在本机，里面没有角色名和服务器，也可以关掉。

### 给其他插件用

走 Dalamud 的 IPC，只传基本类型和 JSON，不用引用 DLL：

```csharp
var solve = pi.GetIpcSubscriber<string, string>("SirenCraft.Solve");
var reply = solve.InvokeFunc("""{ "recipe": 38253, "craftsmanship": 5700, "control": 5600, "cp": 650, "level": 100 }""");
// { "ok": true, "name": "闲静", "actionId": 100394, "chance": 0.8, "seconds": 170.4, ... }
```

正在制作时，`SirenCraft.GetNextAction` 直接返回下一步的技能编号，`SirenCraft.AdviceChanged` 在建议变化时通知你。能直接抄的封装在[调用示例.cs](plugin/示例/调用示例.cs)。其他插件打不开自动按技能。

## 还不行的地方

- 90 级以上普通配方出高品质的概率，有人说 12%，有人说 25%，我们还没攒够数据，求解时先按 18% 算。
- 必须有制作设施状态才能做的配方还不支持。
- 游戏更新后需要重新导出本地数据，并核对制作界面和技能规则。

## 不进游戏也能玩

```powershell
dotnet build src/SirenCraft.Cli -c Release
dotnet src/SirenCraft.Cli/bin/Release/net10.0/sirencraft.dll selftest
dotnet src/SirenCraft.Cli/bin/Release/net10.0/sirencraft.dll play 38253 --preset high --specialist
```

不带参数运行会列出所有命令。

## 自己复现

先下载 craft-solver-bench，给它的 `runner` 打上 `tools/bench/runner-windows.patch`（原版只能在 Linux 上跑，补丁只改了启动进程和量内存的部分，模拟器和随机数没动），用 cargo 编译。然后：

```powershell
dotnet build tools/bench -c Release
python -X utf8 -I tools/bench/run.py --bench <评测集目录> --runner <bench-runner.exe> --cmd "dotnet tools/bench/bin/Release/net10.0/sirencraft-bench.dll" --out results/bench/sirencraft.json
python -X utf8 -I tools/chart/charts.py --bench <评测集目录>
```

想换成自己的网，`tools/train` 是训练程序，只用 CPU。游戏更新以后跑 `tools/update_gl.py`，它会从本地游戏导出数据、补练，再让新旧两张网对打，没退步才换。

## 感谢

[icexiv-craft](https://github.com/icexiv/icexiv-craft) 是我们一路追着打的对手，评测集也是它的作者做的。[Artisan](https://github.com/PunishXIV/Artisan)、[Craftimizer](https://github.com/WorkingRobot/Craftimizer)、[raphael-rs](https://github.com/KonaeAkira/raphael-rs) 和 [Teamcraft](https://github.com/ffxiv-teamcraft/simulator) 帮我们核对了规则，上游中文名称来自 [ffxiv-datamining-cn](https://github.com/thewakingsands/ffxiv-datamining-cn)。具体用了什么见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

代码用 MIT 许可。游戏数据和名称归 SQUARE ENIX 所有，本项目和它没有关系。
