// READ-ONLY original Magicka.exe + PolygonHead.dll IL proof tool.
// Uses Cecil metadata parser; never loads game runtime classes or starts game.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class NativeIndoorIL
{
    const string MagickaSha = "d745d9e7a0f6e316f76ef64d611dc323cc189a64b8c07e2caeb7bdb42b7373b3";
    const string PolygonSha = "aa564d61585b413ce4ab3eda2585f61568a07377f013274b3b790d3ed0a0d4b8";
    static JavaScriptSerializer J = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 60 };

    static string Sha(string path)
    {
        using (SHA256 hasher = SHA256.Create())
        using (FileStream stream = File.OpenRead(path))
            return BitConverter.ToString(hasher.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    static IEnumerable<TypeDefinition> Types(IEnumerable<TypeDefinition> source)
    {
        foreach (TypeDefinition t in source)
        {
            yield return t;
            foreach (TypeDefinition n in Types(t.NestedTypes)) yield return n;
        }
    }

    static string Format(Instruction i)
    {
        string operand = i.Operand == null ? "" : Convert.ToString(i.Operand, CultureInfo.InvariantCulture);
        return "IL_" + i.Offset.ToString("X4") + " " + i.OpCode + (operand == "" ? "" : " " + operand);
    }

    static string[] Window(IList<Instruction> source, int i, int before, int after)
    {
        var result = new List<string>();
        for (int n = Math.Max(0, i - before); n <= Math.Min(source.Count - 1, i + after); n++)
            result.Add(Format(source[n]));
        return result.ToArray();
    }

    static bool FieldMatch(Instruction inst, string name)
    {
        var f = inst.Operand as FieldReference;
        return f != null && f.DeclaringType.FullName == "Magicka.Levels.GameScene" && f.Name == name;
    }

    static bool GetterMatch(Instruction inst)
    {
        var m = inst.Operand as MethodReference;
        return m != null && m.DeclaringType.FullName == "Magicka.Levels.GameScene" && m.Name == "get_Indoors";
    }

    static Dictionary<string, object> Occurrence(string assembly, MethodDefinition method, Instruction inst, IList<Instruction> il, int index)
    {
        return new Dictionary<string, object> {
            { "assembly", assembly }, { "method", method.FullName }, { "method_token", method.MetadataToken.ToInt32().ToString("X8") },
            { "il_offset", "IL_" + inst.Offset.ToString("X4") }, { "opcode", inst.OpCode.Name },
            { "operand", inst.Operand == null ? null : inst.Operand.ToString() },
            { "window", Window(il, index, 5, 5) }
        };
    }

    static int Main(string[] args)
    {
        if (args.Length != 3) { Console.Error.WriteLine("Usage NativeIndoorIL.exe original-magicka.exe original-PolygonHead.dll report.json"); return 2; }
        string magicka = Path.GetFullPath(args[0]), polygon = Path.GetFullPath(args[1]);
        if (Sha(magicka) != MagickaSha || Sha(polygon) != PolygonSha)
        {
            Console.Error.WriteLine("FAIL_CLOSED ORIGINAL_ASSEMBLY_SHA_CHANGED"); return 3;
        }
        var assemblies = new[] { magicka, polygon };
        var writes = new List<Dictionary<string, object>>();
        var reads = new List<Dictionary<string, object>>();
        var indoorGetterSites = new List<Dictionary<string, object>>();
        var originalSceneConstructorCallSites = new List<Dictionary<string, object>>();
        var indoorStringSites = new List<Dictionary<string, object>>();
        var relatedFlagSites = new List<Dictionary<string, object>>();
        var relevantMethods = new List<Dictionary<string, object>>();
        var assemblyScan = new List<Dictionary<string, object>>();
        int methodsTotal = 0;
        string ctor = null, getter = null;
        using (AssemblyDefinition a = AssemblyDefinition.ReadAssembly(magicka, new ReaderParameters { ReadSymbols = false }))
        {
            TypeDefinition scene = Types(a.MainModule.Types).FirstOrDefault(t => t.FullName == "Magicka.Levels.GameScene");
            if (scene == null) { Console.Error.WriteLine("FAIL_CLOSED ORIGINAL_GAME_SCENE_TYPE_NOT_FOUND"); return 4; }
            FieldDefinition field = scene.Fields.FirstOrDefault(f => f.Name == "mIndoor");
            PropertyDefinition prop = scene.Properties.FirstOrDefault(p => p.Name == "Indoors");
            if (field == null || field.FieldType.FullName != "System.Boolean" || field.IsStatic || field.IsLiteral || field.HasConstant || prop == null || prop.GetMethod == null || prop.SetMethod != null)
            {
                Console.Error.WriteLine("FAIL_CLOSED EXPECTED_NATIVE_FIELD_OR_GETTER_CHANGED"); return 5;
            }
            MethodDefinition c = scene.Methods.Single(m => m.Name == ".ctor" && m.Parameters.Any(p => p.ParameterType.FullName == "System.Xml.XmlDocument"));
            ctor = c.FullName;
            getter = prop.GetMethod.FullName;
            var getterInstructions = prop.GetMethod.Body.Instructions;
            if (getterInstructions.Count != 3 || getterInstructions[0].OpCode.Code != Code.Ldarg_0 || !FieldMatch(getterInstructions[1], "mIndoor") || getterInstructions[2].OpCode.Code != Code.Ret)
            {
                Console.Error.WriteLine("FAIL_CLOSED PROPERTY_NOT_DIRECT_FIELD_GETTER"); return 6;
            }
            var ctorInstr = c.Body.Instructions;
            int parseCallIndex = -1;
            int storeIndex = -1;
            int indoorStringIndex = -1;
            var booleanParseIndices = new List<int>();
            for (int i = 0; i < ctorInstr.Count; i++)
            {
                Instruction it = ctorInstr[i];
                if (it.OpCode.Code == Code.Ldstr && (it.Operand as string) == "Indoor") indoorStringIndex = i;
                MethodReference called = it.Operand as MethodReference;
                if (called != null && called.DeclaringType.FullName == "System.Boolean" && called.Name == "Parse") booleanParseIndices.Add(i);
                if (it.OpCode.Code == Code.Stfld && FieldMatch(it, "mIndoor")) storeIndex = i;
            }
            parseCallIndex = booleanParseIndices.Where(i => i < storeIndex).DefaultIfEmpty(-1).Max();
            if (indoorStringIndex < 0 || parseCallIndex < 0 || storeIndex <= parseCallIndex || storeIndex - parseCallIndex > 2 || storeIndex < indoorStringIndex)
            {
                Console.Error.WriteLine("FAIL_CLOSED ORIGINAL_XML_INDOOR_PARSE_BRANCH_NOT_FOUND"); return 7;
            }
            MethodReference tagComparator = ctorInstr[indoorStringIndex + 2].Operand as MethodReference;
            if (ctorInstr[indoorStringIndex + 1].OpCode.Code != Code.Ldc_I4_5 ||
                ctorInstr[indoorStringIndex + 2].OpCode.Code != Code.Callvirt ||
                tagComparator == null || tagComparator.DeclaringType.FullName != "System.String" ||
                tagComparator.Name != "Equals" || tagComparator.Parameters.Count != 2 ||
                tagComparator.Parameters[1].ParameterType.FullName != "System.StringComparison" ||
                (ctorInstr[indoorStringIndex + 3].OpCode.FlowControl != FlowControl.Cond_Branch) ||
                parseCallIndex != indoorStringIndex + 7 || storeIndex != parseCallIndex + 1)
            {
                Console.Error.WriteLine("FAIL_CLOSED ORIGINAL_INDOOR_CASE_INSENSITIVE_BRANCH_OR_PARSE_NOT_PROVEN"); return 10;
            }
            if (c.Body.Instructions.Count(x => x.OpCode.Code == Code.Stfld && FieldMatch(x, "mIndoor")) != 1)
            {
                Console.Error.WriteLine("FAIL_CLOSED NATIVE_INDOOR_FIELD_OTHER_ASSIGNMENT"); return 8;
            }
            relevantMethods.Add(new Dictionary<string, object> {
                { "method", c.FullName }, { "method_token", c.MetadataToken.ToInt32().ToString("X8") },
                { "xml_tag_match", Window(ctorInstr, indoorStringIndex, 5, 8) },
                { "bool_parse_and_field_store", Window(ctorInstr, parseCallIndex, 6, 4) },
                { "constructor_entry", Window(ctorInstr, 0, 0, 16) },
                { "il_instruction_count", ctorInstr.Count },
                { "constructor_initializes_indoor_explicitly_to_false_before_xml", false }
            });
            relevantMethods.Add(new Dictionary<string, object> {
                { "method", prop.GetMethod.FullName }, { "method_token", prop.GetMethod.MetadataToken.ToInt32().ToString("X8") },
                { "instructions", getterInstructions.Select(Format).ToArray() },
                { "property_has_setter", false }, { "field_type", field.FieldType.FullName },
                { "instance_field_default_under_CLI_zero_init", false },
                { "reason", "CLR/CLI zero-initializes managed instance Boolean field to false when no write path executes" }
            });
        }
        foreach (string dll in assemblies)
        {
            using (AssemblyDefinition a = AssemblyDefinition.ReadAssembly(dll, new ReaderParameters { ReadSymbols = false }))
            {
                int methods = 0, fieldReads = 0, fieldWrites = 0, getterSites = 0;
                foreach (TypeDefinition t in Types(a.MainModule.Types)) foreach (MethodDefinition method in t.Methods)
                {
                    if (!method.HasBody) continue;
                    methods++; methodsTotal++;
                    var il = method.Body.Instructions;
                    for (int i = 0; i < il.Count; i++)
                    {
                        Instruction inst = il[i];
                        if (FieldMatch(inst, "mIndoor"))
                        {
                            if (inst.OpCode.Code == Code.Stfld) { fieldWrites++; writes.Add(Occurrence(Path.GetFileName(dll), method, inst, il, i)); }
                            if (inst.OpCode.Code == Code.Ldfld) { fieldReads++; reads.Add(Occurrence(Path.GetFileName(dll), method, inst, il, i)); }
                        }
                        if (GetterMatch(inst))
                        {
                            getterSites++; indoorGetterSites.Add(Occurrence(Path.GetFileName(dll), method, inst, il, i));
                        }
                        MethodReference ctorCall = inst.Operand as MethodReference;
                        if (inst.OpCode.Code == Code.Newobj && ctorCall != null &&
                            ctorCall.DeclaringType.FullName == "Magicka.Levels.GameScene" && ctorCall.Name == ".ctor")
                            originalSceneConstructorCallSites.Add(Occurrence(Path.GetFileName(dll), method, inst, il, i));
                        if (inst.OpCode.Code == Code.Ldstr)
                        {
                            string literal = inst.Operand as string;
                            if (literal == "Indoor" || literal == "Indoors") indoorStringSites.Add(Occurrence(Path.GetFileName(dll), method, inst, il, i));
                            if (literal != null && new[] { "forcenavmesh", "forcecamera", "Magnify", "Fog", "SkyMap", "Clouds", "KillPlanePosition", "Ruleset" }.Contains(literal, StringComparer.OrdinalIgnoreCase) && t.FullName == "Magicka.Levels.GameScene")
                                relatedFlagSites.Add(Occurrence(Path.GetFileName(dll), method, inst, il, i));
                        }
                    }
                }
                assemblyScan.Add(new Dictionary<string, object> {
                    { "file", Path.GetFileName(dll) }, { "sha256", Sha(dll) }, { "methods_with_IL_scanned", methods },
                    { "mIndoor_instance_writes", fieldWrites }, { "mIndoor_instance_reads", fieldReads }, { "GameScene_Indoors_getter_call_sites", getterSites }
                });
            }
        }
        if (writes.Count != 1 || reads.Count != 1 || indoorStringSites.Count != 1 || originalSceneConstructorCallSites.Count < 1)
        {
            Console.Error.WriteLine("FAIL_CLOSED UNEXPECTED_INDOOR_XML_OR_FIELD_ACCESS_COUNT writes=" + writes.Count + ",reads=" + reads.Count + ",indoor_literals=" + indoorStringSites.Count); return 9;
        }
        Dictionary<string, object> result = new Dictionary<string, object> {
            { "schema", "magicka.r8_indoor_semantics.native_il.v1" },
            { "status", "PASS_ORIGINAL_CLI_BOOL_DEFAULT_FALSE_IF_XML_TAG_ABSENT" },
            { "original_magicka_sha256", MagickaSha }, { "original_polygonhead_sha256", PolygonSha },
            { "il_reader_metadata_only_game_not_launched", true },
            { "native_GameScene_ctor", ctor }, { "native_GameScene_Indoors_getter", getter },
            { "field", "Magicka.Levels.GameScene.mIndoor" }, { "field_type", "System.Boolean" },
            { "xml_tag_parsed_if_present", "Indoor" }, { "xml_tag_comparison", "System.String.Equals(OrdinalIgnoreCase)" },
            { "xml_content_parser", "System.Boolean.Parse(System.String)" },
            { "absence_effective_value_under_original_ctor", false },
            { "absence_is_equivalent_to_explicit_xml_false_at_boolean_property_level", true },
            { "exact_original_Indoor_tag_compare_is_OrdinalIgnoreCase", true },
            { "direct_original_native_renderer_or_camera_getter_call_sites", indoorGetterSites.Count(s =>
                Convert.ToString(s["method"]).IndexOf("Camera", StringComparison.OrdinalIgnoreCase) >= 0 ||
                Convert.ToString(s["method"]).IndexOf("Render", StringComparison.OrdinalIgnoreCase) >= 0) },
            { "ctor_source_native_bool_omission_proven", true },
            { "assembly_method_il_scanned", methodsTotal },
            { "assemblies", assemblyScan }, { "reads", reads }, { "writes", writes }, { "all_original_get_Indoors_call_sites", indoorGetterSites },
            { "original_Level_to_GameScene_constructor_call_sites", originalSceneConstructorCallSites },
            { "all_original_Indoor_or_Indoors_string_sites", indoorStringSites },
            { "other_independent_GameScene_XML_flags", relatedFlagSites },
            { "constructor_and_getter_excerpt", relevantMethods },
            { "limits", new[] { "Direct original Magicka.exe and PolygonHead.dll managed IL references are enumerated. Indirect reflection calls, third-party mods, native injected hooks and effects triggered by other XML tags are not covered.", "This is proof of a managed bool and default in GameScene. It is not proof of how environments physically look or of full FPS render/camera behavior.", "Do not auto-generate missing roofs, cut planes or indoor scene geometry from this boolean." } }
        };
        File.WriteAllText(Path.GetFullPath(args[2]), J.Serialize(result), new UTF8Encoding(false));
        Console.WriteLine("NATIVE_INDOOR_IL_PASS methods=" + methodsTotal + " writes=" + writes.Count + " reads=" + reads.Count + " original_getter_sites=" + indoorGetterSites.Count + " default=false");
        foreach (var site in indoorGetterSites) Console.WriteLine("GETTER_USE " + site["assembly"] + " " + site["method"] + " " + site["il_offset"]);
        return 0;
    }
}
