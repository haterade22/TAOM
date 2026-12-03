// The IL filter of tools/map_warmup_list.py, run by tools/map_warmup_il_scan.ps1 (PowerShell 7, Add-Type).
// It reads method bodies from the assembly files without loading them, so it runs no static initialiser.
//
// Input: one tab-separated line per method: type name (nested types joined with '+'), method name, ms.
// Output: one line per input line: type, method, status, hits, ms, own cctor kind, assembly file.
//   status: NOTYPE (no scanned assembly has the type), NOMETHOD, GENERIC (the method or its type is generic),
//           OK<n> (n overloads found, none generic).
//   hits:   the types whose static initialiser preparing an overload can run, as "Type:kind": the method's own
//           type (precise static constructor everywhere, and any initialiser in TAOM.dll or TAOM.Client.dll),
//           plus any type whose static field an overload reads or writes directly or through a callee of at most
//           32 bytes of IL (one level deep). A constructed generic type is checked by its generic definition, or
//           recorded as UNRESOLVED:-1 when it cannot be resolved. kind 1 is beforefieldinit, 2 is precise, -1 is
//           unknown or unresolved. Compiler closure classes (<>c, <>O) and <PrivateImplementationDetails> are exempt.
// PrepareMethod runs the declaring type's static constructor (and beforefieldinit on unoptimised assemblies),
// and the .NET Framework JIT runs beforefieldinit initialisers of static fields read directly or through an
// inlined callee, so a method with a hit can run an initialiser before the game is ready for it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

public static class MapWarmupIlScan
{
    private const int MaxInlineCalleeIlBytes = 32;

    private static readonly Dictionary<int, OperandType> Operands = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null))
        .ToDictionary(o => (int)(ushort)o.Value, o => o.OperandType);

    private sealed class Asm
    {
        public MetadataReader Reader;
        public PEReader Image;
        public string File;
    }

    private static readonly Dictionary<string, (Asm Asm, TypeDefinitionHandle Handle)> Types = new Dictionary<string, (Asm, TypeDefinitionHandle)>();

    private static string TypeName(MetadataReader r, TypeDefinitionHandle h)
    {
        var t = r.GetTypeDefinition(h);
        var declaring = t.GetDeclaringType();
        var name = r.GetString(t.Name);
        if (!declaring.IsNil)
            return TypeName(r, declaring) + "+" + name;
        var ns = r.GetString(t.Namespace);
        return ns.Length > 0 ? ns + "." + name : name;
    }

    private static string RefName(MetadataReader r, TypeReferenceHandle h)
    {
        var t = r.GetTypeReference(h);
        var name = r.GetString(t.Name);
        if (t.ResolutionScope.Kind == HandleKind.TypeReference)
            return RefName(r, (TypeReferenceHandle)t.ResolutionScope) + "+" + name;
        var ns = r.GetString(t.Namespace);
        return ns.Length > 0 ? ns + "." + name : name;
    }

    // 0: no static constructor, or a System type no scanned assembly defines. 1: beforefieldinit. 2: precise. -1: unknown type.
    private static int CctorKind(string typeName)
    {
        if (!Types.TryGetValue(typeName, out var x))
            return typeName.StartsWith("System.") ? 0 : -1;
        var def = x.Asm.Reader.GetTypeDefinition(x.Handle);
        foreach (var m in def.GetMethods())
        {
            if (x.Asm.Reader.GetString(x.Asm.Reader.GetMethodDefinition(m).Name) == ".cctor")
                return (def.Attributes & TypeAttributes.BeforeFieldInit) != 0 ? 1 : 2;
        }
        return 0;
    }

    private static bool IsCompilerGenerated(string typeName) =>
        typeName.Contains("<>c") || typeName.Contains("<>O") || typeName.Contains("<PrivateImpl");

    private static bool IsTaomAssembly(string fileName) =>
        string.Equals(fileName, "TAOM.dll", StringComparison.OrdinalIgnoreCase)
        || string.Equals(fileName, "TAOM.Client.dll", StringComparison.OrdinalIgnoreCase);

    // ECMA-335 II.23.2.12: GENERICINST (0x15), CLASS (0x12) or VALUETYPE (0x11), TypeDefOrRef coded index.
    private static string SpecGenericDefName(MetadataReader r, TypeSpecificationHandle h)
    {
        try
        {
            var blob = r.GetBlobReader(r.GetTypeSpecification(h).Signature);
            if (blob.RemainingBytes < 3)
                return null;
            if (blob.ReadByte() != 0x15)
                return null;
            var kind = blob.ReadByte();
            if (kind != 0x11 && kind != 0x12)
                return null;
            var coded = blob.ReadCompressedInteger();
            var row = coded >> 2;
            var tag = coded & 3;
            if (row <= 0)
                return null;
            if (tag == 0)
                return TypeName(r, MetadataTokens.TypeDefinitionHandle(row));
            if (tag == 1)
                return RefName(r, MetadataTokens.TypeReferenceHandle(row));
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static string ParentTypeName(MetadataReader r, EntityHandle parent)
    {
        if (parent.Kind == HandleKind.TypeReference)
            return RefName(r, (TypeReferenceHandle)parent);
        if (parent.Kind == HandleKind.TypeDefinition)
            return TypeName(r, (TypeDefinitionHandle)parent);
        if (parent.Kind == HandleKind.TypeSpecification)
            return SpecGenericDefName(r, (TypeSpecificationHandle)parent);
        return null;
    }

    private static (bool HasThis, int ParamCount) MethodSigShape(MetadataReader r, BlobHandle sig)
    {
        var blob = r.GetBlobReader(sig);
        var header = blob.ReadByte();
        if ((header & 0x10) != 0)
            blob.ReadCompressedInteger();
        return ((header & 0x20) != 0, blob.ReadCompressedInteger());
    }

    private static void ScanCalleeMethod(Asm asm, MethodDefinition m, HashSet<string> hits)
    {
        if (m.RelativeVirtualAddress == 0 || (m.ImplAttributes & MethodImplAttributes.CodeTypeMask) != MethodImplAttributes.IL)
            return;
        var calleeIl = asm.Image.GetMethodBody(m.RelativeVirtualAddress).GetILBytes();
        if (calleeIl != null && calleeIl.Length <= MaxInlineCalleeIlBytes)
            ReadStaticFieldHits(asm, calleeIl, hits, followCallees: false);
    }

    private static void FollowCallee(Asm asm, EntityHandle handle, HashSet<string> hits)
    {
        var r = asm.Reader;
        if (handle.Kind == HandleKind.MethodSpecification)
            handle = r.GetMethodSpecification((MethodSpecificationHandle)handle).Method;

        if (handle.Kind == HandleKind.MethodDefinition)
        {
            ScanCalleeMethod(asm, r.GetMethodDefinition((MethodDefinitionHandle)handle), hits);
        }
        else if (handle.Kind == HandleKind.MemberReference)
        {
            var mr = r.GetMemberReference((MemberReferenceHandle)handle);
            var declaring = ParentTypeName(r, mr.Parent);
            if (declaring == null || !Types.TryGetValue(declaring, out var target))
                return;
            var calleeName = r.GetString(mr.Name);
            var shape = MethodSigShape(r, mr.Signature);
            var tr = target.Asm.Reader;
            foreach (var mh in tr.GetTypeDefinition(target.Handle).GetMethods())
            {
                var m = tr.GetMethodDefinition(mh);
                if (tr.GetString(m.Name) != calleeName)
                    continue;
                var mShape = MethodSigShape(tr, m.Signature);
                if (mShape.HasThis != shape.HasThis || mShape.ParamCount != shape.ParamCount)
                    continue;
                ScanCalleeMethod(target.Asm, m, hits);
            }
        }
    }

    private static void ReadStaticFieldHits(Asm asm, byte[] il, HashSet<string> hits, bool followCallees)
    {
        var r = asm.Reader;
        int p = 0;
        while (p < il.Length)
        {
            int op = il[p++];
            if (op == 0xFE)
                op = 0xFE00 | il[p++];
            var operand = Operands[op];
            // ldsfld, ldsflda, stsfld
            if (op == 0x7E || op == 0x7F || op == 0x80)
            {
                var handle = MetadataTokens.EntityHandle(BitConverter.ToInt32(il, p));
                string declaring = null;
                if (handle.Kind == HandleKind.FieldDefinition)
                {
                    declaring = TypeName(r, r.GetFieldDefinition((FieldDefinitionHandle)handle).GetDeclaringType());
                }
                else if (handle.Kind == HandleKind.MemberReference)
                {
                    declaring = ParentTypeName(r, r.GetMemberReference((MemberReferenceHandle)handle).Parent);
                }
                if (declaring == null)
                {
                    hits.Add("UNRESOLVED:-1");
                }
                else if (!IsCompilerGenerated(declaring))
                {
                    int kind = CctorKind(declaring);
                    if (kind != 0)
                        hits.Add(declaring + ":" + kind);
                }
            }
            else if (followCallees && (op == 0x28 || op == 0x6F || op == 0x73))
            {
                FollowCallee(asm, MetadataTokens.EntityHandle(BitConverter.ToInt32(il, p)), hits);
            }
            switch (operand)
            {
                case OperandType.InlineNone:
                    break;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    p += 1;
                    break;
                case OperandType.InlineVar:
                    p += 2;
                    break;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    p += 8;
                    break;
                case OperandType.InlineSwitch:
                    p += 4 + 4 * BitConverter.ToInt32(il, p);
                    break;
                default:
                    p += 4;
                    break;
            }
        }
    }

    public static void Run(string listPath, string outPath, string[] dlls)
    {
        Types.Clear();
        foreach (var dll in dlls)
        {
            try
            {
                var image = new PEReader(new MemoryStream(File.ReadAllBytes(dll)));
                if (!image.HasMetadata)
                    continue;
                var reader = image.GetMetadataReader();
                var asm = new Asm { Reader = reader, Image = image, File = Path.GetFileName(dll) };
                foreach (var h in reader.TypeDefinitions)
                {
                    var n = TypeName(reader, h);
                    if (!Types.ContainsKey(n))
                        Types[n] = (asm, h);
                }
            }
            catch (Exception e)
            {
                throw new InvalidOperationException("Failed to read assembly " + dll + ": " + e.Message, e);
            }
        }
        Console.WriteLine("types " + Types.Count);

        using (var w = new StreamWriter(outPath))
        {
            foreach (var line in File.ReadLines(listPath))
            {
                var c = line.Split('\t');
                string typeName = c[0], methodName = c[1], ms = c[2];
                if (!Types.TryGetValue(typeName, out var x))
                {
                    w.WriteLine(string.Join("\t", typeName, methodName, "NOTYPE", "", ms, "", ""));
                    continue;
                }
                var r = x.Asm.Reader;
                var def = r.GetTypeDefinition(x.Handle);
                var hits = new HashSet<string>();
                var ownKind = CctorKind(typeName);
                if (!IsCompilerGenerated(typeName) && (ownKind == 2 || (IsTaomAssembly(x.Asm.File) && ownKind == 1)))
                    hits.Add(typeName + ":" + ownKind);
                int found = 0, generic = 0;
                bool ownGeneric = def.GetGenericParameters().Count > 0;
                foreach (var mh in def.GetMethods())
                {
                    var m = r.GetMethodDefinition(mh);
                    if (r.GetString(m.Name) != methodName)
                        continue;
                    found++;
                    if (m.GetGenericParameters().Count > 0)
                        generic++;
                    if (m.RelativeVirtualAddress == 0 || (m.ImplAttributes & MethodImplAttributes.CodeTypeMask) != MethodImplAttributes.IL)
                        continue;
                    ReadStaticFieldHits(x.Asm, x.Asm.Image.GetMethodBody(m.RelativeVirtualAddress).GetILBytes(), hits, followCallees: true);
                }
                var status = found == 0 ? "NOMETHOD" : (generic > 0 || ownGeneric) ? "GENERIC" : "OK" + found;
                w.WriteLine(string.Join("\t", typeName, methodName, status, string.Join(",", hits), ms, ownKind.ToString(), x.Asm.File));
            }
        }
    }
}
