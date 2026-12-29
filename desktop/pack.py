"""把单机版打成解压就能用的压缩包：python desktop/pack.py 输出目录。小模块要先编译好。"""
import pathlib, re, shutil, subprocess, sys, zipfile

GUIDE = r"""SirenCraft 单机版

最终幻想14 生产求解器，不需要卫月。目前支持国服。

怎么用
1. 解压整个文件夹，不要只拿 SirenCraft.exe 出来。
2. 开游戏，双击 SirenCraft.exe。提示没有权限时，右键选“以管理员身份运行”。
3. 开始制作，窗口会显示下一步。点大图标执行这一步；勾上“自动操作”会一直做到完成。

先用制作模拟试一次，不消耗材料。
卫月插件的“自动按技能”和这里的“自动操作”不要同时开，会抢着按。

风险
点图标执行和自动操作会让游戏加载 SirenCraft.Hook.Native.dll，由它调用游戏自己的“使用技能”函数。这违反游戏条款，有封号风险，用不用由你决定。
只看提示、不点图标也不开自动操作时，本程序只读取游戏内存，不会加载它。
程序没有数字签名，杀毒软件可能报警。

游戏更新后
程序会自己重新定位。找不到时会停用并说明，等新版本即可。

记录
每次制作的步骤会存在 %LOCALAPPDATA%\SirenCraft\records，用来查问题。不联网，里面没有角色名和服务器。
右键窗口可以关掉记录，也可以打开这个文件夹。觉得它哪一局不对劲，把当月的文件发来就能查。

删除
关掉程序，删掉这个文件夹。设置和记录存在 %LOCALAPPDATA%\SirenCraft，也可以一起删。
"""

root = pathlib.Path(__file__).resolve().parent.parent
project = root / "desktop/SirenCraft.Desktop/SirenCraft.Desktop.csproj"
if not (root / "src/SirenCraft.Hook/bin/native/SirenCraft.Hook.Native.dll").exists():
    sys.exit("先编译小模块：src\\SirenCraft.Hook\\native\\build.cmd")
version = re.search(r"<Version>(\d+\.\d+\.\d+)", project.read_text("utf8"))[1]
out = pathlib.Path(sys.argv[1]).resolve() / f"SirenCraft-Desktop-{version}"
if out.exists():
    sys.exit(f"{out} 已经存在")
# 自带运行库，合成一个 exe；不压缩、不自解压
subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "win-x64", "--self-contained", "-v", "q", "--nologo", "-o", out,
                "-p:UseAppHost=true", "-p:PublishSingleFile=true", "-p:DebugType=none"], check=True)
(out / "启动.cmd").unlink(missing_ok=True)
(out / "SirenCraft.Desktop.exe").rename(out / "SirenCraft.exe")
(out / "使用说明.txt").write_text(GUIDE, "utf8", newline="\r\n")
# 包里带了 .NET 运行库，附上它的许可
packs = subprocess.run(["dotnet", "nuget", "locals", "global-packages", "--list"], check=True, capture_output=True, text=True).stdout.split(": ", 1)[1].strip()
runtime = max(pathlib.Path(packs, "microsoft.netcore.app.runtime.win-x64").iterdir(), key=lambda p: [int(x) for x in re.findall(r"\d+", p.name)])
shutil.copy(runtime / "LICENSE.TXT", out / "licenses/dotnet-LICENSE.txt")
shutil.copy(runtime / "THIRD-PARTY-NOTICES.TXT", out / "licenses/dotnet-THIRD-PARTY-NOTICES.txt")
target = out.with_name(out.name + ".zip")
with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for f in sorted(out.rglob("*")):
        if f.is_file():
            z.write(f, pathlib.PurePosixPath("SirenCraft", *f.relative_to(out).parts))
print(target, f"{target.stat().st_size / 1e6:.1f} MB")
