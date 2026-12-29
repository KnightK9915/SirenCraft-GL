"""从 Artisan 源码截出不依赖游戏的模拟规则，供对拍编译。用法: python -I extract_artisan.py <Artisan 仓库> <输出目录>"""
import os, re, sys
src, out = sys.argv[1:3]
root = os.path.join(src, "Artisan")
rd = lambda p: open(os.path.join(root, p), encoding="utf-8-sig").read()
os.makedirs(out, exist_ok=True)
def save(n, s): open(os.path.join(out, n), "w", encoding="utf-8", newline="\n").write("#nullable disable\n#pragma warning disable\n" + s)

s = rd("CraftingLogic/Simulator.cs")
a = s.index("    /// <summary>What a recipe's simulated result depends on"); b = s.index("    public static (ExecuteResult, StepState) Execute(")
s = s[:a] + s[b:]
a = s.index("    public static bool CannotUseAction("); b = s.index("    public static bool SkipUpdates(")
s = s[:a] + s[b:]
a = s.index("    public static string ToOutputString("); b = s.index("    public enum ExecuteResult")
s = s[:a] + s[b:]
s = "\n".join(l for l in s.split("\n") if not re.match(r"using (Artisan\.(GameInterop|UI|GameData;)|ECommons|Dalamud|Lumina)", l))
save("Simulator.cs", s)
s = rd("CraftingLogic/State.cs")
save("State.cs", "\n".join(l for l in s.split("\n") if "Lumina" not in l))
save("Condition.cs", rd("CraftingLogic/CraftData/Condition.cs"))
s = rd("GameData/Character/Skills.cs")
e = re.search(r"public enum Skills\s*\{.*?\n    \}", s, re.S).group(0)
c = rd("CraftingLogic/Calculations.cs")
m = re.search(r"public static bool ActionIsLengthyAnimation.*?\n        \}", c, re.S).group(0)
save("Skills.cs", "using System;\nnamespace Artisan.GameData.Character {\n" + e +
     "\n public static class SkillStub {\n public static Func<Skills,int> LevelOf; public static int Level(this Skills s) => LevelOf(s);\n" + m + "\n }\n}")
