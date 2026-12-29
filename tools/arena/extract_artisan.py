"""从 Artisan 源码截出求解器，供评测场原样编译。用法: python -I extract_artisan.py <Artisan 仓库> <输出目录>

只做四类改动，求解逻辑不动：
1. 去掉界面文字、读取游戏内存的函数和对 Dalamud/Lumina 的引用；
2. 设置项连同默认值从 Configuration.cs 抄出，不手写；
3. 推演用的随机种子换成固定的散列（.NET 的 HashCode 每次启动都不同，结果无法复现）；
4. 推演改为单线程（评测场自己并行多局；线程数不影响推演结果）。
任何一处对不上就报错退出，避免 Artisan 更新后悄悄测错。
"""
import os, re, sys
src, out = sys.argv[1:3]
root = os.path.join(src, "Artisan")
rd = lambda p: open(os.path.join(root, p), encoding="utf-8-sig").read()
os.makedirs(out, exist_ok=True)

def need(cond, what):
    if not cond: sys.exit(f"Artisan 源码和预期不符: {what}")

def cut(s, start, end, what):
    need(s.count(start) == 1 and end in s[s.index(start):], what)
    a = s.index(start)
    return s[:a] + s[s.index(end, a):]

def sub(pattern, repl, s, count, what, flags=0):
    s, n = re.subn(pattern, repl, s, flags=flags)
    need(n == count, f"{what}（{n} 处，应为 {count} 处）")
    return s

GAME = re.compile(r"\s*(global )?using (static )?(Artisan\.(GameInterop|UI|GameData;|GameData\.AddonExtensions|RawInformation)|ECommons|Dalamud|Lumina)")
def save(n, s):
    s = "\n".join(l for l in s.replace("\r", "").split("\n") if not GAME.match(l))
    open(os.path.join(out, n), "w", encoding="utf-8", newline="\n").write("#nullable disable\n#pragma warning disable\n" + s)

# 模拟规则与数据结构
s = rd("CraftingLogic/Simulator.cs")
s = cut(s, "    /// <summary>What a recipe's simulated result depends on", "    public static (ExecuteResult, StepState) Execute(", "模拟结果缓存")
s = cut(s, "    public static bool CannotUseAction(", "    public static bool SkipUpdates(", "CannotUseAction")
s = cut(s, "    public static string ToOutputString(", "    public enum ExecuteResult", "ToOutputString")
save("Simulator.cs", s)
save("State.cs", sub(r"public Lumina\.Excel\.Sheets\.\w+ (Recipe|LevelTable);", r"public object \1;", rd("CraftingLogic/State.cs"), 2, "配方表引用"))
save("Condition.cs", rd("CraftingLogic/CraftData/Condition.cs"))
save("ISolver.cs", rd("CraftingLogic/ISolver.cs"))
save("SolverThreads.cs", rd("CraftingLogic/SolverThreads.cs"))

s = rd("GameData/Character/Skills.cs")
e = re.search(r"public enum Skills\s*\{.*?\n    \}", s, re.S).group(0)
c = rd("CraftingLogic/Calculations.cs")
length = re.search(r"public static bool ActionIsLengthyAnimation.*?\n        \}", c, re.S).group(0)
hq = re.search(r"public static readonly List<int> HQChance.*?\};", c, re.S).group(0)
get = re.search(r"public static int GetHQChance\(.*?;", c).group(0)
save("Skills.cs", f"""using System;
using System.Collections.Generic;
using Artisan.GameData.Character;
namespace Artisan.GameData.Character {{
{e}
}}
namespace Artisan.CraftingLogic {{
internal static class Calculations {{
{hq}
{get}
{length}
}}
}}""")

# 求解器
sv = "CraftingLogic/Solvers/"
for n in ("ExpertSolver", "ExpertSolverProfiles", "StandardSolver", "StandardSolverPlanner", "ProgressOnlySolver"):
    save(n + ".cs", rd(sv + n + ".cs"))

s = rd(sv + "ExpertSolverSettings.cs")
names = len(re.findall(r"public string Get\w+\(", s))
s = sub(r"    public string Get\w+\([^\n]*\n\s*=> value switch\s*\{.*?\n        \};\r?\n", "", s, names, "设置项的界面文字", re.S)
save("ExpertSolverSettings.cs", s)

single = (r"MaxDegreeOfParallelism = Math\.Clamp\(Environment\.ProcessorCount / 4, 1, 4\)", "MaxDegreeOfParallelism = 1")
s = rd(sv + "ExpertSolverLookahead.cs")
s = sub(r"HashCode\.Combine", "StableHash.Combine", s, 3, "高难推演的种子")
save("ExpertSolverLookahead.cs", sub(*single, s, 1, "高难推演的线程数"))
s = rd(sv + "StandardSolverLookahead.cs")
s = sub(r"HashCode\.Combine", "StableHash.Combine", s, 2, "普通推演的种子")
s = sub(r"action => action\.NameOfAction\(\)", "action => action.ToString()", s, 1, "技能名")
save("StandardSolverLookahead.cs", sub(*single, s, 1, "普通推演的线程数"))

# 设置及默认值
cfg = rd("Configuration.cs")
fields = ["MaxMaterialMiracles", "MinimumStepsBeforeMiracle", "TempMaxMaterialMiracles", "TempMinimumStepsBeforeMiracle", "StandardMMUses", "StandardMMSteps",
          "MaxPercentage", "StandardSolverLookahead", "StandardOpener", "ExpertSolverLookahead", "UseTricksGood", "MaxIQPrepTouch", "UseTricksExcellent",
          "UseSpecialist", "ExpertSolverConfig", "SolverCollectibleMode"]
lines = []
for f in fields:
    m = re.findall(rf"^\s*(public [\w?]+ {f} =.*?;)", cfg, re.M)
    need(len(m) == 1, f"设置项 {f}")
    lines.append("    " + m[0])
used = set(re.findall(r"P\.Config\.(\w+)", "".join(rd(sv + n + ".cs") for n in ("ExpertSolver", "ExpertSolverLookahead", "ExpertSolverProfiles", "StandardSolver", "StandardSolverLookahead", "StandardSolverPlanner", "ProgressOnlySolver"))))
need(used <= set(fields), f"求解器用到了新的设置项 {used - set(fields)}")
opener = re.search(r"public enum StandardOpener\s*\{.*?\n    \}", cfg, re.S).group(0)

# 没有单独设置过的配方，按这些默认值开工（CraftingProcessor.OnCraftStarted）
rc = rd("CraftingLogic/RecipeConfig.cs")
need("expertProfile.SetPerRecipeSettings(recipeConfig ?? new());" in rd("CraftingLogic/CraftingProcessor.cs"), "开工时套用单配方设置")
recipe = []
for f in ("expertMaxSteadyUses", "expertMaxMaterialMiracleUses", "expertMinimumStepsBeforeMiracle"):
    need(re.search(rf"public uint {f} = Default;", rc), f"单配方设置 {f}")
    recipe.append(f"    public uint {f[0].upper() + f[1:]} = 0;")
need("public const uint Default = 0;" in rc and "public MMSet expertUseMMWhen = MMSet.Steps;" in rc, "单配方设置的默认值")
recipe.append("    public MMSet expertUseMMWhen = MMSet.Steps;")

texts = "".join(rd(sv + n) for n in os.listdir(os.path.join(root, sv)) if n.endswith(".cs"))
strings = "".join("internal static class %s { %s }\n" % (k, " ".join(f'public const string {w} = "";' for w in sorted(set(re.findall(rf"\b{k}\.(\w+)", texts)))))
                  for k in ("SolversStrings", "SettingsStrings"))
NL = "\n"
save("Config.cs", f"""using System;
using Artisan.CraftingLogic.Solvers;
using static Artisan.CraftingLogic.Solvers.ExpertSolverSettings;
namespace Artisan;
public sealed class Configuration
{{
{NL.join(lines)}
    public ExpertSolverProfiles ExpertSolverProfiles = new();
}}
public sealed class RecipeConfig
{{
{NL.join(recipe)}
}}
{opener}
{strings}""")
print(f"已写入 {len(os.listdir(out))} 个文件，设置项 {len(fields)} 个")
