"""国际服的版本更新流水线：从本机客户端导出 -> 列出变化 -> 自检 -> 补练 -> 新旧对局 -> 没退步才换网。

用法: python -X utf8 -I tools/update_gl.py [选项]
  --check            只看有没有新版本、有哪些变化，不补练、不改任何东西
  --minutes 20       补练多少分钟；--threads 用几个线程（默认留 4 个给别的程序）
  --force            数据没有变化也补练
  --net 文件         不补练，直接拿这张网来考
  --keep-net         只更新数据，不补练也不换网
  --game 目录        游戏根目录或 game 目录，默认读取 XIVLauncher 配置
  --work 目录        中间文件放哪，默认 .update（可以随时删）
  --dry-run          走完全部流程，但最后不替换

数据从哪来和国服不同，其余步骤直接用 tools/update.py 里的。只读本机游戏文件，不联网取数据。
需要国际服 Dalamud 的 Lumina.dll，默认在 XIVLauncher 的目录里找，放在别处就设 DALAMUD_HOME。
"""
import argparse
import datetime
import json
import os
from pathlib import Path
import shutil
import sys
import tempfile
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
from update import CLI, DATA, GENERATED, ROOT, TRAIN, Stop, build, estimate_odds, reminders, run, save_report, say, selftest, swap  # noqa: E402
import update as cn  # noqa: E402


def game_directory(path):
    if not path:
        config = Path(os.environ["APPDATA"]) / "XIVLauncher/launcherConfigV3.json"
        if config.exists():
            path = json.loads(config.read_text(encoding="utf-8-sig")).get("GamePath")
    if not path:
        raise Stop("请用 --game 指定国际服游戏目录")
    game = Path(path).resolve()
    if (game / "game/sqpack").is_dir():
        game /= "game"
    if not (game / "sqpack").is_dir() or not (game / "ffxivgame.ver").is_file():
        raise Stop("找不到 sqpack 或 ffxivgame.ver，请核对 --game")
    return game


def export(game, target):
    os.makedirs(os.path.join(target, "solver"))
    for name in os.listdir(DATA):
        if name not in GENERATED and os.path.isfile(os.path.join(DATA, name)):
            shutil.copy2(os.path.join(DATA, name), target)
    shutil.copy2(os.path.join(DATA, "solver/expert.net"), os.path.join(target, "solver"))
    code, out = run(sys.executable, "-B", "-X", "utf8", "-I", os.path.join(ROOT, "tools/build_data.py"), "--local", target, str(game))
    if code:
        raise Stop("导出失败，多半是表的列变了，要改 tools/local_data.py：\n" + "\n".join(out[-6:]))


def changes(old, new):
    changed, matters = cn.changes(old, new)
    for name, label in [("action_ids.tsv", "职业技能映射"), ("missions.tsv", "宇宙任务"), ("action_icons.tsv", "技能图标"), ("manipulation_quests.tsv", "掌握职业任务")]:
        if (Path(old) / name).read_text(encoding="utf-8") != (Path(new) / name).read_text(encoding="utf-8"):
            changed = True
            say(f"- {label}：有改动")
    return changed, matters


def main():
    a = argparse.ArgumentParser(add_help=False)
    a.add_argument("--check", action="store_true"); a.add_argument("--force", action="store_true"); a.add_argument("--dry-run", action="store_true"); a.add_argument("--keep-net", action="store_true")
    a.add_argument("--minutes", type=float, default=20); a.add_argument("--threads", type=int, default=max(1, (os.cpu_count() or 4) - 4))
    a.add_argument("--net"); a.add_argument("--game"); a.add_argument("--work", default=os.path.join(ROOT, ".update")); a.add_argument("--scale", default="1")
    a.add_argument("-h", "--help", action="store_true")
    o = a.parse_args()
    if o.help:
        print(__doc__)
        return 0
    started = time.time()
    with open(os.path.join(DATA, "version.json"), encoding="utf-8") as f:
        current = json.load(f)
    say(f"# 国际服版本更新 {datetime.date.today()}\n")
    o.work = os.path.abspath(o.work)
    game = game_directory(o.game)
    version = (game / "ffxivgame.ver").read_text().strip()
    say(f"现在用的数据：{current['game_version']}；本机国际服：{version}")
    build("tools/LocalExport")
    os.makedirs(o.work, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=o.work) as data:
        return update(o, started, current, game, version, data)


def update(o, started, current, game, version, data):
    say("\n## 数据")
    export(game, data)
    with open(os.path.join(data, "version.json"), encoding="utf-8") as f:
        fresh = json.load(f) == current
    guessed = estimate_odds(data)
    if guessed:
        say(f"- **{len(guessed)} 种新的球色组合没有实测概率**，先用平均值估计：{guessed}。请多做几局，用实机记录修正 `condition_odds.tsv`")
    changed, matters = changes(DATA, data)
    if not changed:
        say("- 和求解有关的内容没有变化")
    reminders(data)
    if o.check:
        return 0

    build("src/SirenCraft.Cli")
    ok, out = selftest(data)
    say(f"- 新数据自检：{out[-1] if out else '没有输出'}")
    if not ok:
        raise Stop("自检没通过，规则或技能可能改了，要先改代码：\n" + "\n".join(x for x in out if x.startswith("失败"))[:2000])

    renew = changed or not fresh or bool(guessed)
    replace = GENERATED + ["condition_odds.tsv"] if renew else []
    passed = False
    if not o.keep_net and (o.net or o.force or matters):
        build("tools/train")
        candidate = o.net
        if not candidate:
            say(f"\n## 补练\n从现在的网接着练 {o.minutes:g} 分钟，{o.threads} 个线程")
            code, out = run("dotnet", TRAIN, "run", os.path.join(o.work, "net"), "--data", data, "--from", os.path.join(DATA, "solver/expert.net"), "--minutes", str(o.minutes), "--threads", str(o.threads), show=True)
            progress = [x for x in out if "分 样本" in x]
            if code or not progress:
                raise Stop("补练失败：\n" + "\n".join(out[-6:]))
            say("```\n" + "\n".join([progress[0], progress[-1]]) + "\n```")
            candidate = os.path.join(o.work, "net", "expert.net")
        say("\n## 新旧对局")
        code, out = run("dotnet", TRAIN, "match", os.path.join(DATA, "solver/expert.net"), candidate, "--data", data, "--old-data", DATA, "--threads", str(o.threads), "--scale", o.scale, "--out", os.path.join(o.work, "match.tsv"))
        say("```\n" + "\n".join(out) + "\n```")
        if code not in (0, 3):
            raise Stop("对局程序出错")
        passed = code == 0
        if passed:
            shutil.copy2(candidate, os.path.join(data, "solver/expert.net"))
            replace.append("solver/expert.net")

    say("\n## 结果")
    say("- 数据：" + (f"更新到 {version}" if renew else "没有变化"))
    say("- 网络：" + ("没退步，换上新网" if passed else "保留旧网"))
    if o.dry_run:
        say("- 试运行，实际没有替换")
    elif replace:
        backup = os.path.join(ROOT, "backup", f"{current['game_version'][:10]}-{datetime.datetime.now():%Y%m%d-%H%M%S}")
        swap(data, replace, backup)
        ok, out = selftest(DATA)
        if not ok:
            swap(backup, replace, os.path.join(o.work, "rejected"))
            raise Stop("换上后自检没通过，已经还原：" + (out[-1] if out else ""))
        say(f"- 换上后自检：{out[-1]}；旧文件在 `{os.path.relpath(backup, ROOT)}`".replace("\\", "/"))
        build("src/SirenCraft.Cli", "plugin/SirenCraft.Plugin")
        say("- 插件已重新编译，在游戏里重新加载后生效")
    say(f"- 用时 {(time.time() - started) / 60:.0f} 分钟")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    try:
        result = main()
    except Stop as e:
        say(f"\n**停下，什么都没有替换。** {e}")
        result = 1
    save_report()
    sys.exit(result)
