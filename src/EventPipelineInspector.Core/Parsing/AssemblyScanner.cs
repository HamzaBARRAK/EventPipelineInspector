using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace EventPipelineInspector.Core.Parsing
{
    /// <summary>Heuristic result for one plugin type.</summary>
    public class TypeScanResult
    {
        public string TypeName { get; set; }

        /// <summary>String literals used by the type (and its nested / compiler-generated types).</summary>
        public HashSet<string> Literals { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Literals assigned through Entity[...] = / SetAttributeValue / Attributes.Add, per target table (null = unknown table).</summary>
        public Dictionary<string, HashSet<string>> WrittenColumns { get; } = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Columns written through early-bound property setters ([AttributeLogicalName]).</summary>
        public Dictionary<string, HashSet<string>> EarlyBoundWrites { get; } = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Methods of IOrganizationService called (Update, Create, Delete, Execute...).</summary>
        public HashSet<string> ServiceCalls { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The code reads IExecutionContext.Depth (usual guard against loops).</summary>
        public bool UsesDepth { get; set; }

        /// <summary>The code reads PreEntityImages (compares old and new values).</summary>
        public bool UsesPreImage { get; set; }

        internal void AddWrite(Dictionary<string, HashSet<string>> target, string entity, string column)
        {
            var key = entity ?? string.Empty;
            if (!target.TryGetValue(key, out var set)) target[key] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            set.Add(column);
        }
    }

    /// <summary>
    /// Reads plugin assemblies without loading them: IL of each type is walked with System.Reflection.Metadata
    /// to find string literals and the columns assigned on Entity objects. This is a heuristic (V2 "assembly reading").
    /// </summary>
    public static class AssemblyScanner
    {
        private static readonly HashSet<string> WriteMethods = new HashSet<string>(StringComparer.Ordinal) { "set_Item", "SetAttributeValue", "Add", "set_Attributes" };
        private static readonly HashSet<string> ReadMethods = new HashSet<string>(StringComparer.Ordinal) { "get_Item", "GetAttributeValue", "Contains", "TryGetValue", "ContainsKey", "Remove" };
        private static readonly HashSet<string> ServiceMethods = new HashSet<string>(StringComparer.Ordinal) { "Create", "Update", "Delete", "Execute", "Associate", "Disassociate", "Retrieve", "RetrieveMultiple" };

        /// <summary>Extracts the .dll files of a NuGet plugin package (pluginpackage.content).</summary>
        public static IEnumerable<(string Name, byte[] Content)> ExtractFromPackage(byte[] nupkg)
        {
            using (var zip = new ZipArchive(new MemoryStream(nupkg), ZipArchiveMode.Read))
            {
                foreach (var entry in zip.Entries.Where(e => e.FullName.StartsWith("lib/", StringComparison.OrdinalIgnoreCase)
                                                             && e.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
                {
                    using (var s = entry.Open())
                    using (var ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        yield return (Path.GetFileNameWithoutExtension(entry.Name), ms.ToArray());
                    }
                }
            }
        }

        /// <summary>Scans every type of an assembly.</summary>
        /// <param name="isEntity">Returns true when a literal is a table logical name (used to follow new Entity("contact")).</param>
        /// <param name="isColumn">Returns true when a literal is a column of the given table (null table = any table).</param>
        public static Dictionary<string, TypeScanResult> Scan(byte[] assembly, Func<string, bool> isEntity = null, Func<string, string, bool> isColumn = null)
        {
            isEntity = isEntity ?? (_ => false);
            isColumn = isColumn ?? ((_, c) => LooksLikeColumn(c));
            var result = new Dictionary<string, TypeScanResult>(StringComparer.Ordinal);

            using (var pe = new PEReader(new MemoryStream(assembly)))
            {
                if (!pe.HasMetadata) return result;
                var md = pe.GetMetadataReader();
                var setters = EarlyBoundSetters(md);

                foreach (var typeHandle in md.TypeDefinitions)
                {
                    var type = md.GetTypeDefinition(typeHandle);
                    if (!type.GetDeclaringType().IsNil) continue; // nested types are scanned with their declaring type
                    var name = FullName(md, type);
                    var scan = new TypeScanResult { TypeName = name };
                    foreach (var t in WithNested(md, typeHandle))
                        foreach (var methodHandle in md.GetTypeDefinition(t).GetMethods())
                            ScanMethod(pe, md, md.GetMethodDefinition(methodHandle), scan, setters, isEntity, isColumn);
                    result[name] = scan;
                }
            }
            return result;
        }

        private static void ScanMethod(PEReader pe, MetadataReader md, MethodDefinition method, TypeScanResult scan,
            Dictionary<int, (string Entity, string Column)> setters, Func<string, bool> isEntity, Func<string, string, bool> isColumn)
        {
            if (method.RelativeVirtualAddress == 0) return;
            byte[] il;
            try { il = pe.GetMethodBody(method.RelativeVirtualAddress).GetILBytes(); }
            catch (BadImageFormatException) { return; }
            if (il == null) return;

            var pending = new List<string>();
            string currentEntity = null;
            var i = 0;
            while (i < il.Length)
            {
                int opcode = il[i++];
                var twoByte = opcode == 0xFE;
                if (twoByte)
                {
                    if (i >= il.Length) break;
                    opcode = il[i++];
                }

                if (!twoByte && opcode == 0x72 && i + 4 <= il.Length) // ldstr
                {
                    var token = BitConverter.ToInt32(il, i);
                    var literal = md.GetUserString(MetadataTokens.UserStringHandle(token & 0x00FFFFFF));
                    scan.Literals.Add(literal);
                    pending.Add(literal);
                    if (pending.Count > 8) pending.RemoveAt(0);
                }
                else if (!twoByte && (opcode == 0x28 || opcode == 0x6F || opcode == 0x73) && i + 4 <= il.Length) // call, callvirt, newobj
                {
                    var token = BitConverter.ToInt32(il, i);
                    var (owner, member) = ResolveMember(md, token);
                    if (member == "get_Depth") scan.UsesDepth = true;
                    else if (member == "get_PreEntityImages") scan.UsesPreImage = true;
                    if (opcode == 0x73 && owner == "Entity" && member == ".ctor")
                    {
                        var entity = pending.LastOrDefault(isEntity);
                        if (entity != null) { currentEntity = entity; pending.Clear(); }
                    }
                    else if (WriteMethods.Contains(member) && (owner == "Entity" || owner == "AttributeCollection" || owner == "DataCollection`2"))
                    {
                        var column = pending.LastOrDefault(c => isColumn(currentEntity, c));
                        if (column != null) scan.AddWrite(scan.WrittenColumns, currentEntity, column);
                        pending.Clear();
                    }
                    else if (ReadMethods.Contains(member))
                    {
                        pending.Clear();
                    }
                    else if (ServiceMethods.Contains(member) && (owner == "IOrganizationService" || owner.EndsWith("ServiceClient", StringComparison.Ordinal)))
                    {
                        scan.ServiceCalls.Add(member);
                    }
                    if ((token >> 24) == 0x06 && setters.TryGetValue(token, out var setter))
                        scan.AddWrite(scan.EarlyBoundWrites, setter.Entity, setter.Column);
                }

                i += OperandSize(il, i, opcode, twoByte);
            }
        }

        /// <summary>Setters of early-bound properties decorated with [AttributeLogicalName("x")] in an [EntityLogicalName("y")] class.</summary>
        private static Dictionary<int, (string Entity, string Column)> EarlyBoundSetters(MetadataReader md)
        {
            var map = new Dictionary<int, (string, string)>();
            foreach (var typeHandle in md.TypeDefinitions)
            {
                var type = md.GetTypeDefinition(typeHandle);
                var entity = AttributeString(md, type.GetCustomAttributes(), "EntityLogicalNameAttribute");
                if (entity == null) continue;
                foreach (var propHandle in type.GetProperties())
                {
                    var prop = md.GetPropertyDefinition(propHandle);
                    var column = AttributeString(md, prop.GetCustomAttributes(), "AttributeLogicalNameAttribute");
                    var setter = prop.GetAccessors().Setter;
                    if (column != null && !setter.IsNil)
                        map[MetadataTokens.GetToken(setter)] = (entity, column);
                }
            }
            return map;
        }

        private static string AttributeString(MetadataReader md, CustomAttributeHandleCollection attributes, string attributeName)
        {
            foreach (var h in attributes)
            {
                var ca = md.GetCustomAttribute(h);
                string name = null;
                if (ca.Constructor.Kind == HandleKind.MemberReference)
                {
                    var parent = md.GetMemberReference((MemberReferenceHandle)ca.Constructor).Parent;
                    if (parent.Kind == HandleKind.TypeReference) name = md.GetString(md.GetTypeReference((TypeReferenceHandle)parent).Name);
                }
                else if (ca.Constructor.Kind == HandleKind.MethodDefinition)
                {
                    var declaring = md.GetMethodDefinition((MethodDefinitionHandle)ca.Constructor).GetDeclaringType();
                    name = md.GetString(md.GetTypeDefinition(declaring).Name);
                }
                if (name != attributeName) continue;

                // Blob: prolog 0x0001, then a SerString (compressed length + UTF8).
                var blob = md.GetBlobReader(ca.Value);
                if (blob.Length < 3 || blob.ReadUInt16() != 1) continue;
                return blob.ReadSerializedString();
            }
            return null;
        }

        private static (string Owner, string Member) ResolveMember(MetadataReader md, int token)
        {
            try
            {
                var handle = MetadataTokens.EntityHandle(token);
                switch (handle.Kind)
                {
                    case HandleKind.MemberReference:
                    {
                        var mr = md.GetMemberReference((MemberReferenceHandle)handle);
                        return (TypeName(md, mr.Parent), md.GetString(mr.Name));
                    }
                    case HandleKind.MethodDefinition:
                    {
                        var m = md.GetMethodDefinition((MethodDefinitionHandle)handle);
                        return (md.GetString(md.GetTypeDefinition(m.GetDeclaringType()).Name), md.GetString(m.Name));
                    }
                    case HandleKind.MethodSpecification:
                    {
                        var ms = md.GetMethodSpecification((MethodSpecificationHandle)handle);
                        return ResolveMember(md, MetadataTokens.GetToken(ms.Method));
                    }
                }
            }
            catch (BadImageFormatException) { }
            return (string.Empty, string.Empty);
        }

        private static string TypeName(MetadataReader md, EntityHandle parent)
        {
            switch (parent.Kind)
            {
                case HandleKind.TypeReference: return md.GetString(md.GetTypeReference((TypeReferenceHandle)parent).Name);
                case HandleKind.TypeDefinition: return md.GetString(md.GetTypeDefinition((TypeDefinitionHandle)parent).Name);
                case HandleKind.TypeSpecification:
                {
                    // Generic instantiation (DataCollection<string, object>): read the generic type from the signature.
                    var spec = md.GetTypeSpecification((TypeSpecificationHandle)parent);
                    var blob = md.GetBlobReader(spec.Signature);
                    if (blob.ReadSignatureTypeCode() == SignatureTypeCode.GenericTypeInstance)
                    {
                        blob.ReadSignatureTypeCode();
                        var generic = blob.ReadTypeHandle();
                        return TypeName(md, generic);
                    }
                    return string.Empty;
                }
                default: return string.Empty;
            }
        }

        private static IEnumerable<TypeDefinitionHandle> WithNested(MetadataReader md, TypeDefinitionHandle handle)
        {
            yield return handle;
            foreach (var nested in md.GetTypeDefinition(handle).GetNestedTypes())
                foreach (var n in WithNested(md, nested))
                    yield return n;
        }

        private static string FullName(MetadataReader md, TypeDefinition type)
        {
            var ns = md.GetString(type.Namespace);
            var name = md.GetString(type.Name);
            return string.IsNullOrEmpty(ns) ? name : ns + "." + name;
        }

        public static bool LooksLikeColumn(string s)
            => s.Length > 1 && s.Length <= 64 && char.IsLower(s[0]) && s.All(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_');

        /// <summary>Operand size of an IL instruction (ECMA-335 III).</summary>
        private static int OperandSize(byte[] il, int position, int opcode, bool twoByte)
        {
            if (twoByte)
            {
                switch (opcode)
                {
                    case 0x06: case 0x07: case 0x15: case 0x16: case 0x1C: return 4; // ldftn, ldvirtftn, initobj, constrained., sizeof
                    case 0x09: case 0x0A: case 0x0B: case 0x0C: case 0x0D: case 0x0E: return 2; // ldarg, ldarga, starg, ldloc, ldloca, stloc
                    case 0x12: case 0x19: return 1; // unaligned., no.
                    default: return 0;
                }
            }

            if (opcode >= 0x0E && opcode <= 0x13) return 1;           // ldarg.s … stloc.s
            if (opcode == 0x1F) return 1;                             // ldc.i4.s
            if (opcode == 0x20 || opcode == 0x22) return 4;           // ldc.i4, ldc.r4
            if (opcode == 0x21 || opcode == 0x23) return 8;           // ldc.i8, ldc.r8
            if (opcode >= 0x27 && opcode <= 0x29) return 4;           // jmp, call, calli
            if (opcode >= 0x2B && opcode <= 0x37) return 1;           // short branches
            if (opcode >= 0x38 && opcode <= 0x44) return 4;           // long branches
            if (opcode == 0x45)                                       // switch
            {
                if (position + 4 > il.Length) return il.Length - position;
                var n = BitConverter.ToInt32(il, position);
                return 4 + n * 4;
            }
            if (opcode >= 0x6F && opcode <= 0x75) return 4;           // callvirt … isinst
            if (opcode == 0x79) return 4;                             // unbox
            if (opcode >= 0x7B && opcode <= 0x81) return 4;           // ldfld … stobj
            if (opcode == 0x8C || opcode == 0x8D || opcode == 0x8F) return 4; // box, newarr, ldelema
            if (opcode >= 0xA3 && opcode <= 0xA5) return 4;           // ldelem, stelem, unbox.any
            if (opcode == 0xC2 || opcode == 0xC6 || opcode == 0xD0) return 4; // refanyval, mkrefany, ldtoken
            if (opcode == 0xDD) return 4;                             // leave
            if (opcode == 0xDE) return 1;                             // leave.s
            return 0;
        }
    }
}
