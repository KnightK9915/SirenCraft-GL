// 用 Teamcraft 模拟器重放 Parity 写出的整局过程，逐步比较进展、品质、耐久、制作力。
// 用法: node teamcraft.js <simulator.umd.js 路径> <trace.jsonl>
const [, , lib, trace] = process.argv;
const tc = require(require('path').resolve(lib));
const fs = require('fs');
Math.random = () => 0; // 成败由 fails 指定，制作状态由 stepStates 指定
const states = ['NORMAL', 'GOOD', 'EXCELLENT', 'POOR', 'CENTERED', 'STURDY', 'PLIANT', 'MALLEABLE', 'PRIMED', 'GOOD_OMEN', 'ROBUST'].map((n) => tc.StepState[n]);
const diffs = new Map(); let crafts = 0, steps = 0, missing = 0, outside = 0, unexplained = 0;
const note = (k, s) => { const v = diffs.get(k) || { n: 0, s }; v.n++; diffs.set(k, v); };
for (const line of fs.readFileSync(trace, 'utf8').split('\n').filter(Boolean)) {
  const c = JSON.parse(line);
  if (c.level < 51 || c.steps.some((s) => s[0] === 41269)) { outside++; continue; } // 它没有 50 级以下的等级表，也不模拟奇迹之材
  const recipe = { id: '1', job: 8, rlvl: c.rlvl, durability: c.dur, quality: c.q, progress: c.p, lvl: c.lvl, ingredients: [], expert: c.expert, conditionsFlag: c.flags, progressDivider: c.pd, qualityDivider: c.qd, progressModifier: c.pm, qualityModifier: c.qm };
  const stats = new tc.CrafterStats(8, c.cms, c.ctl, c.cp, c.spec, c.relic, c.level, Array(8).fill(c.level));
  let actions;
  try { actions = c.steps.map((s) => tc.CraftingActionsRegistry.createFromIds([s[0]])[0]); } catch (e) { missing++; if (missing < 3) console.log(String(e)); continue; }
  const sim = new tc.Simulation(recipe, actions, stats, [], Object.fromEntries(c.steps.map((s, i) => [i, states[s[1]]])), c.steps.flatMap((s, i) => (s[2] ? [] : [i])));
  const r = sim.run(false);
  let p = 0, q = 0, d = c.dur, cp = c.cp; crafts++;
  for (let i = 0; i < c.steps.length; i++) {
    const s = c.steps[i], t = r.steps[i], name = actions[i].constructor.name + '#' + s[0]; steps++;
    if (t.skipped) {
      const free = [100395, 19012, 100419, 100459], prior = c.steps.slice(0, i).map((x) => x[0]);
      let why = `跳过 ${name} 原因${t.failCause}`;
      if (t.failCause === tc.SimulationFailCause.NOT_ENOUGH_CP && s[1] === 6) why = '已知 高效状态下仍按原价判断制作力够不够';
      else if (s[0] === 100371 && prior.includes(100419)) why = '已知 秘诀不接受专心致志';
      else if ([100387, 100379, 100283].includes(s[0]) && prior.every((x) => free.includes(x))) why = '已知 不消耗作业次数的技能也算首次作业';
      else if (s[0] === 100339 && prior.includes(100283)) why = '已知 工匠的神速技巧不给内静';
      note(why, `第${i + 1}步 ${line.slice(0, 200)}`); break;
    }
    p += t.addedProgression + t.afterBuffTick.addedProgression; q += t.addedQuality + t.afterBuffTick.addedQuality;
    d += t.solidityDifference + t.afterBuffTick.solidityDifference; cp += t.cpDifference + t.afterBuffTick.cpDifference;
    const mine = [s[3], s[4], s[5], s[6]], their = [Math.min(p, c.p), Math.min(q, c.q), Math.max(0, d), cp];
    const bad = ['进展', '品质', '耐久', '制作力'].filter((_, k) => mine[k] !== their[k]);
    if (bad.length) {
      const k = ['进展', '品质', '耐久', '制作力'].indexOf(bad[0]), gap = Math.abs(mine[k] - their[k]);
      note(gap === 1 && k === 1 ? '已知 品质取整方式不同' : s[0] === 100379 && bad[0] === '耐久' && s[1] !== 0 ? '已知 坚信的耐久消耗写死为 10，不受结实影响' : `${bad[0]} ${name}`, `第${i + 1}步 前一步 ${i ? c.steps[i - 1] : '-'} 本步 ${s} 对方 ${their}`);
      break; // 之后的差异都是累积出来的
    }
  }
}
for (const [k, v] of diffs) if (!k.startsWith('已知')) unexplained += v.n;
console.log(`重放 ${crafts} 局 ${steps} 步，范围外 ${outside}，缺技能 ${missing}，未归因 ${unexplained}`);
for (const [k, v] of [...diffs].sort((a, b) => b[1].n - a[1].n)) console.log(String(v.n).padStart(8), k, ' 例:', v.s);
