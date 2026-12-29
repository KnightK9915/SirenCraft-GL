using System.Reflection;
using System.Runtime.InteropServices;
using SirenCraft.Memory;

namespace SirenCraft.Signatures;

/// <summary>从 FFXIVClientStructs.dll 读它标注的特征码和偏移，只在生成线索时用。</summary>
public sealed class Structs : IDisposable
{
    private readonly MetadataLoadContext _context;
    private readonly Type[] _types;

    public Structs(string directory)
    {
        var files = Directory.GetFiles(directory, "*.dll").Concat(Directory.GetFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll")).GroupBy(Path.GetFileName).Select(g => g.First());
        _context = new(new PathAssemblyResolver(files));
        try { _types = _context.LoadFromAssemblyPath(Path.Combine(directory, "FFXIVClientStructs.dll")).GetTypes(); }
        catch (ReflectionTypeLoadException e) { _types = [.. e.Types.OfType<Type>()]; }
    }

    private Type Of(string name) => _types.First(t => t.FullName == "FFXIVClientStructs.FFXIV." + name);

    public int Offset(string type, string field)
    {
        var f = Of(type).GetField(field, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) ?? throw new MissingFieldException(type, field);
        return (int)f.GetCustomAttributesData().First(a => a.AttributeType.Name == "FieldOffsetAttribute").ConstructorArguments[0].Value!;
    }

    private static short[] Bytes(string sig) => [.. sig.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(b => b.StartsWith('?') ? (short)-1 : Convert.ToInt16(b, 16))];

    /// <summary>静态实例的地址</summary>
    public int Instance(ClientImage image, string type, string method = "Instance")
    {
        var a = Of(type).GetMethods().First(m => m.Name == method).GetCustomAttributesData().First(x => x.AttributeType.Name == "StaticAddressAttribute").ConstructorArguments;
        var hit = Scanner.Find(image.Code, Bytes((string)a[0].Value!), 2).Single();
        var at = hit + (a[1].Value is IEnumerable<CustomAttributeTypedArgument> l ? Convert.ToInt32(l.First().Value) : Convert.ToInt32(a[1].Value));
        return image.CodeAddress + at + 4 + BitConverter.ToInt32(image.Code[at..]);
    }

    /// <summary>某个类型的成员函数的起点</summary>
    public IEnumerable<int> Members(ClientImage image, string type)
    {
        foreach (var m in Of(type).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            var a = m.GetCustomAttributesData().FirstOrDefault(x => x.AttributeType.Name == "MemberFunctionAttribute");
            if (a?.ConstructorArguments[0].Value is not string sig) continue;
            var hits = Scanner.Find(image.Code, Bytes(sig), 2);
            if (hits.Count != 1) continue;
            var at = hits[0];
            yield return image.CodeAddress + (sig.StartsWith("E8") || sig.StartsWith("E9") ? at + 5 + BitConverter.ToInt32(image.Code[(at + 1)..]) : at);
        }
    }

    /// <summary>某个有特征码的函数的起点</summary>
    public int Function(ClientImage image, string type, string method)
    {
        var sig = (string)Of(type).GetMethods().First(m => m.Name == method).GetCustomAttributesData().First(x => x.AttributeType.Name == "MemberFunctionAttribute").ConstructorArguments[0].Value!;
        var at = Scanner.Find(image.Code, Bytes(sig), 2).Single();
        return image.CodeAddress + (sig.StartsWith("E8") ? at + 5 + BitConverter.ToInt32(image.Code[(at + 1)..]) : at);
    }

    /// <summary>某个类型的虚函数</summary>
    public IEnumerable<int> Virtuals(ClientImage image, string type)
    {
        var a = Of(type).GetCustomAttributesData().FirstOrDefault(x => x.AttributeType.Name == "VirtualTableAttribute")?.ConstructorArguments;
        if (a?[0].Value is not string sig) yield break;
        var hits = Scanner.Find(image.Code, Bytes(sig), 2);
        if (hits.Count != 1) yield break;
        var at = hits[0] + Convert.ToInt32(a[1].Value is IEnumerable<CustomAttributeTypedArgument> l ? l.First().Value : a[1].Value);
        var table = image.CodeAddress + at + 4 + BitConverter.ToInt32(image.Code[at..]);
        for (var i = 0; i < 130; i++)
        {
            var f = image.Pointer(table + i * 8);
            if (f < image.CodeAddress || f >= image.CodeAddress + image.Code.Length) yield break;
            yield return f;
        }
    }

    public void Dispose() => _context.Dispose();
}
