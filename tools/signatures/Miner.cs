using Iced.Intel;
using SirenCraft.Memory;

namespace SirenCraft.Signatures;

/// <summary>反汇编客户端，找出所有用到某个地址或某个结构体字段的指令，做成线索。</summary>
public sealed class Miner(ClientImage image)
{
    /// <summary>上下文从指令前多少字节开始，到后面多少字节</summary>
    private const int Before = 32, After = 64;

    public ClientImage Image => image;
    private readonly Dictionary<int, int> _ends = image.Functions.GroupBy(f => f.Start).ToDictionary(g => g.Key, g => g.Max(f => f.End));
    private readonly List<int> _starts = [.. image.Functions.Select(f => f.Start).Distinct().Order()];

    /// <summary>函数的终点。很短的取值函数没有异常表记录，就读到 ret 为止。</summary>
    private int End(int start)
    {
        if (_ends.TryGetValue(start, out var end)) return end;
        if (start < image.CodeAddress || start >= image.CodeAddress + image.Code.Length) return 0;
        var next = _starts.BinarySearch(start);
        next = next < 0 ? ~next : next;
        if (next > 0 && _ends[_starts[next - 1]] > start) return 0; // 落在别的函数中间
        var limit = Math.Min(start + 0x100, next < _starts.Count ? _starts[next] : image.CodeAddress + image.Code.Length);
        foreach (var i in Decode(start, limit)) if (i.FlowControl is FlowControl.Return or FlowControl.UnconditionalBranch or FlowControl.IndirectBranch or FlowControl.Interrupt) return (int)i.NextIP;
        return 0;
    }

    private List<Instruction> Decode(int start, int end)
    {
        var code = image.Code[(start - image.CodeAddress)..(end - image.CodeAddress)].ToArray();
        var d = Decoder.Create(64, new ByteArrayCodeReader(code), (ulong)start);
        var list = new List<Instruction>(code.Length / 4);
        while (d.IP < (ulong)end) { d.Decode(out var i); if (i.IsInvalid) break; list.Add(i); }
        return list;
    }

    /// <summary>引用了这些地址的地方，以及紧接着以它为 this 调用的函数。</summary>
    public (Dictionary<int, List<(int Function, int Ip)>> Uses, Dictionary<int, HashSet<int>> Callees) Addresses(IReadOnlySet<int> targets)
    {
        var uses = targets.ToDictionary(t => t, _ => new List<(int, int)>());
        var callees = targets.ToDictionary(t => t, _ => new HashSet<int>());
        Parallel.ForEach(image.Functions, new ParallelOptions { MaxDegreeOfParallelism = 8 }, f =>
        {
            var self = 0;
            foreach (var i in Decode(f.Start, f.End))
            {
                if (i.IsIPRelativeMemoryOperand && targets.Contains((int)i.IPRelativeMemoryAddress))
                {
                    var t = (int)i.IPRelativeMemoryAddress;
                    lock (uses) uses[t].Add((f.Start, (int)i.IP));
                    if (i.Op0Kind == OpKind.Register && i.Op0Register == Register.RCX) self = t;
                }
                else if (i.FlowControl == FlowControl.Call)
                {
                    // 要找的是函数时，调用它的地方就是线索
                    if (i.Op0Kind == OpKind.NearBranch64 && targets.Contains((int)i.NearBranchTarget)) lock (uses) uses[(int)i.NearBranchTarget].Add((f.Start, (int)i.IP));
                    if (self != 0 && i.Op0Kind == OpKind.NearBranch64) lock (uses) callees[self].Add((int)i.NearBranchTarget);
                    self = 0;
                }
                else if (i.FlowControl != FlowControl.Next || i.Op0Kind == OpKind.Register && i.Op0Register.GetFullRegister() == Register.RCX) self = 0;
            }
        });
        return (uses, callees);
    }

    /// <summary>
    /// 找出通过对象指针访问某个偏移的指令。指针有两个来源：成员函数的 this（<paramref name="members"/>），
    /// 以及从全局变量里取出来的（<paramref name="holders"/> 是用到那个全局变量 <paramref name="global"/> 的函数）。this 原样传给别的函数时跟进去。
    /// </summary>
    public Dictionary<int, List<(int Function, int Ip)>> Fields(IEnumerable<int> members, IEnumerable<int> holders, int global, IReadOnlySet<int> offsets)
    {
        var uses = offsets.ToDictionary(o => o, _ => new List<(int, int)>());
        var seen = new HashSet<(int, bool)>();
        var next = members.Select(f => (f, true)).Concat(holders.Select(f => (f, false))).ToList();
        for (var depth = 0; depth < 4 && next.Count > 0; depth++)
        {
            var now = next;
            next = [];
            foreach (var (start, isMember) in now)
            {
                if (seen.Count > 4000 || !seen.Add((start, isMember)) || End(start) is not (> 0 and var end)) continue;
                var self = new HashSet<Register>();
                if (isMember) self.Add(Register.RCX);
                foreach (var i in Decode(start, end))
                {
                    if (i.MemoryBase != Register.None && self.Contains(i.MemoryBase) && offsets.Contains((int)i.MemoryDisplacement64)) uses[(int)i.MemoryDisplacement64].Add((start, (int)i.IP));
                    if (i.FlowControl is FlowControl.Call or FlowControl.UnconditionalBranch && self.Contains(Register.RCX) && i.Op0Kind == OpKind.NearBranch64 && ((int)i.NearBranchTarget < start || (int)i.NearBranchTarget >= end)) next.Add(((int)i.NearBranchTarget, true));
                    if (i.FlowControl is FlowControl.Call or FlowControl.IndirectCall) { self.ExceptWith(Volatile); continue; }
                    if (i.Mnemonic is Mnemonic.Cmp or Mnemonic.Test or Mnemonic.Push || i.Op0Kind != OpKind.Register) continue;
                    var to = i.Op0Register.GetFullRegister();
                    var copied = i.Mnemonic == Mnemonic.Mov && i.Op1Kind == OpKind.Register && self.Contains(i.Op1Register);
                    var loaded = global != 0 && i.Mnemonic == Mnemonic.Mov && i.IsIPRelativeMemoryOperand && (int)i.IPRelativeMemoryAddress == global;
                    if (copied || loaded) self.Add(to); else self.Remove(to);
                }
            }
        }
        return uses;
    }

    private static readonly Register[] Volatile = [Register.RAX, Register.RCX, Register.RDX, Register.R8, Register.R9, Register.R10, Register.R11];

    /// <summary>
    /// 任务技能的数据挂在“当前任务”下面。任务分两类：一类由事件框架直接指着，另一类（宇宙探索）在一个列表里。
    /// 从游戏取这份数据的函数里读出：指针和列表在事件框架的哪里，数据又在任务的多少字节处。
    /// </summary>
    public ((int At, int Data) One, (int At, int Data) Listed) MissionActions(int function)
    {
        var all = Decode(function, End(function));
        // 两次“取事件框架、取任务”：取任务的函数第一句是 mov rax,[rcx+偏移]
        var pointers = all.Where(i => i.FlowControl == FlowControl.Call && i.Op0Kind == OpKind.NearBranch64).Select(i => Decode((int)i.NearBranchTarget, End((int)i.NearBranchTarget)))
            .Where(f => f is [{ Mnemonic: Mnemonic.Mov, MemoryBase: Register.RCX }, ..]).Select(f => (int)f[0].MemoryDisplacement64).ToArray();
        var data = all.Where(i => i is { Mnemonic: Mnemonic.Lea, Op0Register: Register.RAX }).Select(i => (int)i.MemoryDisplacement64)
            .Concat(all.Where(i => i is { Mnemonic: Mnemonic.Add, Op0Register: Register.RAX }).Select(i => (int)i.GetImmediate(1))).ToArray();
        return pointers.Length == 2 && data.Length == 2 ? ((pointers[0], data[0]), (pointers[1], data[1])) : throw new InvalidDataException("取任务技能的函数变样了，要重新看");
    }

    /// <summary>把一条指令做成线索。唯一不了就返回 null。</summary>
    public Clue? Make(string target, ClueKind kind, int function, int ip)
    {
        var end = End(function);
        if (end == 0) return null;
        var all = Decode(function, end);
        var here = all.FindIndex(i => (int)i.IP == ip);
        if (here < 0) return null;
        var first = here;
        while (first > 0 && ip - (int)all[first - 1].IP <= Before) first--;
        var last = here;
        while (last + 1 < all.Count && (int)all[last + 1].NextIP - ip <= After) last++;
        var from = (int)all[first].IP;
        var context = new short[(int)all[last].NextIP - from];
        var (at, size, tail) = (-1, 0, 0);
        for (var k = first; k <= last; k++)
        {
            var i = all[k];
            var o = (int)i.IP - from;
            for (var b = 0; b < i.Length; b++) context[o + b] = image.Code[(int)i.IP - image.CodeAddress + b];
            var where = Offsets(i);
            if (k == here)
            {
                // 调用指令里的距离，反汇编库算作立即数
                (at, size) = i.IsCallNear ? (where.ImmediateOffset, where.ImmediateSize) : (where.DisplacementOffset, where.DisplacementSize);
                if (size is not (1 or 4)) return null;
                (at, tail) = (o + at, i.Length - at - size);
            }
            // 会随版本变的：地址、跳转距离、较大的偏移和立即数
            if (where.HasDisplacement && (where.DisplacementSize == 4 || k == here)) Blank(context, o + where.DisplacementOffset, where.DisplacementSize);
            if (where.HasImmediate && (where.ImmediateSize >= 4 || i.IsJccShortOrNear || i.IsJmpShortOrNear)) Blank(context, o + where.ImmediateOffset, where.ImmediateSize);
        }
        // 从目标指令开始往后加，直到唯一；还不行再往前加
        for (var back = here; back >= first; back -= Math.Max(1, (here - first) / 2))
        {
            var start = (int)all[back].IP - from;
            for (var k = here; k <= last; k++)
            {
                var length = (int)all[k].NextIP - from - start;
                if (length < 10) continue;
                if (Scanner.Find(image.Code, context.AsSpan(start, length), 2).Count == 1) return new(target, kind, at, size, tail, start, length, context);
            }
            if (back == first) break;
        }
        return null;
    }

    private ConstantOffsets Offsets(in Instruction i)
    {
        var d = Decoder.Create(64, new ByteArrayCodeReader(image.Code.Slice((int)i.IP - image.CodeAddress, i.Length).ToArray()), i.IP);
        d.Decode(out var again);
        return d.GetConstantOffsets(again);
    }

    private static void Blank(short[] a, int from, int n) => a.AsSpan(from, n).Fill(-1);
}
