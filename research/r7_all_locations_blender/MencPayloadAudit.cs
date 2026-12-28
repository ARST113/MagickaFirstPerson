// Independent .NET4 offline audit. Does not load or start Magicka/Blender.
// Reads exact native source XNB provenance already captured in coverage_142;
// validates all 47 existing generated_v3 MENC *payloads* (not just header).
// No MENC is approved for gameplay by this geometric serialization audit.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

internal static class MencPayloadAudit
{
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 100 };
    private static string Str(IDictionary<string, object> row, string key)
    {
        object value;
        return row.TryGetValue(key, out value) && value != null ? Convert.ToString(value) : null;
    }
    private static int Num(IDictionary<string, object> row, string key)
    {
        object value;
        return row.TryGetValue(key, out value) && value != null ? Convert.ToInt32(value) : 0;
    }
    private static bool Flag(IDictionary<string, object> row, string key)
    {
        object value;
        return row.TryGetValue(key, out value) && value != null && Convert.ToBoolean(value);
    }
    private static string Sha(string path)
    {
        using (SHA256 sha = SHA256.Create())
        using (FileStream file = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
    }
    private static bool Finite(float f) { return !float.IsNaN(f) && !float.IsInfinity(f); }
    private static string FixPath(string baseDir, string relative)
    {
        string full = Path.GetFullPath(Path.Combine(baseDir, relative.Replace('/', Path.DirectorySeparatorChar)));
        if (!full.StartsWith(baseDir.TrimEnd('\u005c', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Outside original game root: " + relative);
        return full;
    }
    private static IDictionary<string, object> ReadMap(string file)
    {
        return (IDictionary<string, object>)Json.DeserializeObject(File.ReadAllText(file, Encoding.UTF8));
    }
    private static List<IDictionary<string, object>> GetRows(IDictionary<string, object> input, string name)
    {
        IEnumerable items = (IEnumerable)input[name];
        List<IDictionary<string, object>> output = new List<IDictionary<string, object>>();
        foreach (object row in items) output.Add((IDictionary<string, object>)row);
        return output;
    }
    private static IDictionary<string, object> Inspect(IDictionary<string, object> item, string game)
    {
        string file = Str(item, "r16_menc");
        string model = Str(item, "source_model_xnb");
        string expectedOriginalSha = Str(item, "source_model_xnb_sha256");
        string expectedMencSha = Str(item, "r16_menc_sha256");
        string full = FixPath(game, file);
        Dictionary<string, object> result = new Dictionary<string, object>();
        result["scene"] = Str(item, "scene_xml");
        result["original_xnb_sha256"] = expectedOriginalSha;
        result["menc"] = file;
        result["menc_sha256"] = expectedMencSha;
        result["expected_triangles"] = Num(item, "r16_menc_triangles");
        result["expected_groups"] = Num(item, "r16_menc_groups");
        result["status"] = "FAIL_CLOSED";
        long faceCount = 0, vertCount = 0, nonfinite = 0, degenerate = 0, donorErrors = 0;
        int groups = 0;
        List<int> groupFaces = new List<int>();
        try
        {
            if (!File.Exists(full)) throw new InvalidDataException("MENC missing");
            if (!string.Equals(Sha(full), expectedMencSha, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("MENC SHA mismatch");
            using (BinaryReader reader = new BinaryReader(File.OpenRead(full)))
            {
                string magic = Encoding.ASCII.GetString(reader.ReadBytes(4));
                int version = reader.ReadInt32();
                int nameLen = reader.ReadInt32();
                groups = reader.ReadInt32();
                if (magic != "MENC" || version != 1 || nameLen < 1 || nameLen > 1024 || groups <= 0 || groups > 10000) throw new InvalidDataException("Invalid MENC header");
                string embeddedName = Encoding.UTF8.GetString(reader.ReadBytes(nameLen)).Replace('\\', '/');
                string embeddedHash = BitConverter.ToString(reader.ReadBytes(32)).Replace("-", "").ToLowerInvariant();
                if (embeddedName != model || !string.Equals(embeddedHash, expectedOriginalSha, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Embedded native source path or SHA mismatch");
                for (int g = 0; g < groups; ++g)
                {
                    int donor = reader.ReadInt32();
                    int vertices = reader.ReadInt32();
                    if (donor < 0 || donor >= Num(item, "native_root_count")) ++donorErrors;
                    if (vertices <= 0 || vertices % 3 != 0 || vertices > 30000000) throw new InvalidDataException("Invalid vertex count");
                    long bytes = (long)vertices * 60;
                    if (reader.BaseStream.Position + bytes > reader.BaseStream.Length) throw new InvalidDataException("Truncated payload");
                    groupFaces.Add(vertices / 3);
                    faceCount += vertices / 3;
                    vertCount += vertices;
                    for (int t = 0; t < vertices / 3; ++t)
                    {
                        float[][] xyz = new float[3][];
                        for (int v = 0; v < 3; ++v)
                        {
                            xyz[v] = new float[3];
                            for (int j = 0; j < 15; ++j)
                            {
                                float x = reader.ReadSingle();
                                if (!Finite(x)) ++nonfinite;
                                if (j < 3) xyz[v][j] = x;
                            }
                        }
                        double ax = xyz[1][0] - xyz[0][0], ay = xyz[1][1] - xyz[0][1], az = xyz[1][2] - xyz[0][2];
                        double bx = xyz[2][0] - xyz[0][0], by = xyz[2][1] - xyz[0][1], bz = xyz[2][2] - xyz[0][2];
                        double cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx;
                        if (cx * cx + cy * cy + cz * cz < 1e-16) ++degenerate;
                    }
                }
                if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("Trailing bytes");
            }
            if (faceCount != Num(item, "r16_menc_triangles") || groups != Num(item, "r16_menc_groups")) throw new InvalidDataException("MENC triangle/group count mismatch");
            if (nonfinite > 0 || degenerate > 0 || donorErrors > 0) throw new InvalidDataException("Nonfinite/degenerate/donor invalid");
            result["status"] = "PASS_OFFLINE_SERIALIZATION_UNAPPROVED_FOR_RENDER_OR_COLLISION";
        }
        catch (Exception ex) { result["failure"] = ex.Message; }
        result["groups"] = groups;
        result["vertices"] = vertCount;
        result["triangles"] = faceCount;
        result["nonfinite_float_values"] = nonfinite;
        result["degenerate_xyz_triangles"] = degenerate;
        result["invalid_donor_root_indices"] = donorErrors;
        result["group_triangle_counts"] = groupFaces;
        result["last_group_12_triangles_possible_unsupported_outer_shell"] = groupFaces.Count > 0 && groupFaces[groupFaces.Count - 1] == 12;
        result["native_shader_depth_verified"] = false;
        result["collision_verified"] = false;
        result["approved_for_gameplay"] = false;
        return result;
    }
    private static int Main(string[] args)
    {
        if (args.Length != 3) { Console.Error.WriteLine("Usage: MencPayloadAudit.exe coverage.json gameRoot out.json"); return 5; }
        string source = Path.GetFullPath(args[0]), game = Path.GetFullPath(args[1]), output = Path.GetFullPath(args[2]);
        IDictionary<string, object> catalog = ReadMap(source);
        if (Str(catalog, "schema") != "magicka.r7_all_locations_blender.coverage.v1") throw new InvalidDataException("Unexpected input catalog schema");
        List<IDictionary<string, object>> scenes = GetRows(catalog, "scenes");
        if (scenes.Count != 142) throw new InvalidDataException("Expected 142 scenes");
        List<IDictionary<string, object>> reports = new List<IDictionary<string, object>>();
        int passed = 0, failed = 0;
        long totalTriangles = 0;
        foreach (IDictionary<string, object> scene in scenes)
        {
            if (Str(scene, "r16_menc") == null) continue;
            IDictionary<string, object> report = Inspect(scene, game);
            reports.Add(report);
            if (Str(report, "status") == "PASS_OFFLINE_SERIALIZATION_UNAPPROVED_FOR_RENDER_OR_COLLISION") ++passed;
            else ++failed;
            totalTriangles += Convert.ToInt64(report["triangles"]);
        }
        if (reports.Count != 47) throw new InvalidDataException("Expected 47 generated v3 enclosures");
        Dictionary<string, object> final = new Dictionary<string, object>();
        final["schema"] = "magicka.r7_all_locations_blender.menc_payload.v1";
        final["source_catalog_sha256"] = Sha(source);
        final["source_game_executable_not_launched"] = true;
        final["total_enclosures"] = reports.Count;
        final["payload_serialization_pass"] = passed;
        final["payload_serialization_fail"] = failed;
        final["total_triangles_checked"] = totalTriangles;
        final["gameplay_render_shader_depth_collision_approved"] = 0;
        final["reports"] = reports;
        File.WriteAllText(output, Json.Serialize(final), new UTF8Encoding(false));
        Console.WriteLine("MENC_PAYLOAD_AUDIT count=" + reports.Count + " pass=" + passed + " fail=" + failed + " triangles=" + totalTriangles);
        return failed == 0 ? 0 : 2;
    }
}
