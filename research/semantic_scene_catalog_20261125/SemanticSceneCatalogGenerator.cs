using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

// Offline, read-only catalog generator. Link this file with the original
// SourceXnb.cs; do not substitute XML locator guesses or derived geometry.
internal static class SemanticSceneCatalogGenerator
{
    private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
    private static readonly Regex GameplayLocator = new Regex(
        "^(start[0-9]+|move[0-9]+|exit)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private sealed class Options
    {
        public string ContentRoot;
        public string ScannerSource;
        public string UpstreamScannerSource;
        public string OutputSource;
        public string Validation;
    }

    private sealed class Issue
    {
        public string Level;
        public string Scene;
        public string Stage;
        public string Source;
        public string Message;
    }

    private sealed class SceneRecord
    {
        public string LevelName;
        public string DeclaredScene;
        public string SceneXml;
        public string SceneXmlSha256;
        public string ModelName;
        public string SceneName;
        public string Xnb;
        public string XnbSha256;
        public string ExpandedSha256;
        public bool Loaded;
        public bool IdentityValid;
        public int DeclarationIndex;
        public readonly List<string> ScannerLocatorNames = new List<string>();
        public readonly List<string> Areas = new List<string>();
        public string[] EffectiveAreas = new string[0];
        public readonly List<Issue> Issues = new List<Issue>();
    }

    private sealed class LevelRecord
    {
        public string LevelName;
        public string LevelFile;
        public string LevelSha256;
        public readonly List<SceneRecord> Scenes = new List<SceneRecord>();
        public readonly List<Issue> Issues = new List<Issue>();
    }

    private sealed class CatalogEntry
    {
        public string SceneName;
        public readonly List<SceneRecord> Sources = new List<SceneRecord>();
        public string[] Areas = new string[0];
    }

    private sealed class CatalogLevel
    {
        public string LevelName;
        public readonly List<LevelRecord> Sources = new List<LevelRecord>();
        public readonly SortedDictionary<string, CatalogEntry> Scenes =
            new SortedDictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
    }

    private static int Main(string[] args)
    {
        try
        {
            Options options = ParseOptions(args);
            string scannerSha = SourceXnb.FileSHA(options.ScannerSource);
            string upstreamScannerSha = SourceXnb.FileSHA(options.UpstreamScannerSource);
            List<LevelRecord> levels = DiscoverLevels(options.ContentRoot);
            SortedDictionary<string, CatalogLevel> catalog = BuildCatalog(levels);

            string source = RenderSource(catalog);
            Directory.CreateDirectory(Path.GetDirectoryName(options.OutputSource));
            File.WriteAllText(options.OutputSource, source, Utf8NoBom);
            string sourceSha = SourceXnb.FileSHA(options.OutputSource);

            List<Issue> issues = CollectIssues(levels);
            Counts counts = Count(levels, catalog, issues);
            string validation = RenderValidation(options, scannerSha, upstreamScannerSha, levels, catalog, counts, issues, sourceSha);
            Directory.CreateDirectory(Path.GetDirectoryName(options.Validation));
            File.WriteAllText(options.Validation, validation, Utf8NoBom);

            Console.WriteLine("SEMANTIC_SCENE_CATALOG_GENERATED level_files={0} levels={1} scene_declarations={2} scenes={3} locators={4} allowed_area_names={5} empty_scenes={6} errors={7}",
                counts.LevelFiles.ToString(CultureInfo.InvariantCulture),
                counts.Levels.ToString(CultureInfo.InvariantCulture),
                counts.SceneDeclarations.ToString(CultureInfo.InvariantCulture),
                counts.Scenes.ToString(CultureInfo.InvariantCulture),
                counts.LocatorInstances.ToString(CultureInfo.InvariantCulture),
                counts.AllowedAreaNames.ToString(CultureInfo.InvariantCulture),
                counts.EmptyScenes.ToString(CultureInfo.InvariantCulture),
                counts.Errors.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("generated_source=" + DisplayPath(options.OutputSource));
            Console.WriteLine("generated_source_sha256=" + sourceSha);
            Console.WriteLine("validation=" + DisplayPath(options.Validation));
            foreach (Issue issue in issues)
                Console.Error.WriteLine("ERROR " + issue.Level + "/" + (issue.Scene ?? "<unknown>") +
                    " [" + issue.Stage + "] " + issue.Source + ": " + issue.Message);
            return issues.Count == 0 ? 0 : 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("SEMANTIC_SCENE_CATALOG_GENERATOR_FAILED " + ex.GetType().FullName + ": " + ex.Message);
            return 1;
        }
    }

    private static Options ParseOptions(string[] args)
    {
        if (args.Length == 0 || (args.Length == 1 && (args[0] == "-?" || args[0] == "--help")))
            throw new ArgumentException(
                "Usage: SemanticSceneCatalogGenerator.exe --content-root <Content/Levels> " +
                "--scanner-source <SourceXnb.Clr2.cs> --upstream-scanner-source <SourceXnb.cs> " +
                "--output <SemanticSceneCatalog.cs> --validation <catalog_validation.json>");
        Options result = new Options();
        for (int i = 0; i < args.Length; i += 2)
        {
            if (i + 1 >= args.Length) throw new ArgumentException("Missing value for " + args[i]);
            string key = args[i];
            string value = Path.GetFullPath(args[i + 1]);
            RequireDDrive(value, key);
            if (key == "--content-root")
            {
                if (result.ContentRoot != null) throw new ArgumentException("Duplicate " + key);
                result.ContentRoot = value;
            }
            else if (key == "--scanner-source")
            {
                if (result.ScannerSource != null) throw new ArgumentException("Duplicate " + key);
                result.ScannerSource = value;
            }
            else if (key == "--upstream-scanner-source")
            {
                if (result.UpstreamScannerSource != null) throw new ArgumentException("Duplicate " + key);
                result.UpstreamScannerSource = value;
            }
            else if (key == "--output")
            {
                if (result.OutputSource != null) throw new ArgumentException("Duplicate " + key);
                result.OutputSource = value;
            }
            else if (key == "--validation")
            {
                if (result.Validation != null) throw new ArgumentException("Duplicate " + key);
                result.Validation = value;
            }
            else throw new ArgumentException("Unknown option " + key);
        }
        if (result.ContentRoot == null || result.ScannerSource == null || result.UpstreamScannerSource == null ||
            result.OutputSource == null || result.Validation == null)
            throw new ArgumentException("All five options are required");
        if (!Directory.Exists(result.ContentRoot)) throw new DirectoryNotFoundException(result.ContentRoot);
        if (!File.Exists(result.ScannerSource)) throw new FileNotFoundException(result.ScannerSource);
        if (!File.Exists(result.UpstreamScannerSource)) throw new FileNotFoundException(result.UpstreamScannerSource);
        if (!String.Equals(Path.GetFileName(result.OutputSource), "SemanticSceneCatalog.cs", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Output filename must be SemanticSceneCatalog.cs");
        if (!String.Equals(Path.GetFileName(result.Validation), "catalog_validation.json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Validation filename must be catalog_validation.json");
        if (IsInside(result.ContentRoot, result.OutputSource) || IsInside(result.ContentRoot, result.Validation))
            throw new ArgumentException("Refusing to write generated evidence inside original Content");
        if (String.Equals(result.OutputSource, result.Validation, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Source and validation outputs must differ");
        return result;
    }

    private static void RequireDDrive(string path, string option)
    {
        if (!(path.StartsWith("D:\\", StringComparison.OrdinalIgnoreCase) ||
              path.StartsWith("D:/", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException(option + " must be on D:");
    }

    private static bool IsInside(string root, string path)
    {
        string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
            Path.DirectorySeparatorChar;
        string fullPath = Path.GetFullPath(path);
        return fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
    }

    private static List<LevelRecord> DiscoverLevels(string contentRoot)
    {
        string[] files = Directory.GetFiles(contentRoot, "*.lvl", SearchOption.AllDirectories);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        List<LevelRecord> result = new List<LevelRecord>();
        foreach (string file in files)
        {
            LevelRecord level = new LevelRecord();
            level.LevelFile = Path.GetFullPath(file);
            level.LevelName = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
            try { level.LevelSha256 = SourceXnb.FileSHA(level.LevelFile); }
            catch (Exception ex)
            {
                AddIssue(level, null, "level_file", level.LevelFile, ex);
                result.Add(level);
                continue;
            }
            ProcessLevel(contentRoot, level);
            result.Add(level);
        }
        return result;
    }

    private static void ProcessLevel(string contentRoot, LevelRecord level)
    {
        XmlDocument document;
        try { document = LoadXml(level.LevelFile); }
        catch (Exception ex)
        {
            AddIssue(level, null, "level_xml", level.LevelFile, ex);
            return;
        }
        if (document.DocumentElement == null ||
            !String.Equals(document.DocumentElement.Name, "Level", StringComparison.OrdinalIgnoreCase))
        {
            AddIssue(level, null, "level_xml", level.LevelFile,
                new InvalidDataException("Level XML root is not <Level>"));
            return;
        }

        int containers = 0;
        int declarations = 0;
        foreach (XmlNode child in document.DocumentElement.ChildNodes)
        {
            if (!String.Equals(child.Name, "Scenes", StringComparison.OrdinalIgnoreCase)) continue;
            ++containers;
            foreach (XmlNode sceneNode in child.ChildNodes)
            {
                if (sceneNode.NodeType == XmlNodeType.Comment ||
                    sceneNode.NodeType == XmlNodeType.Whitespace ||
                    sceneNode.NodeType == XmlNodeType.SignificantWhitespace) continue;
                if (sceneNode.NodeType != XmlNodeType.Element ||
                    !String.Equals(sceneNode.Name, "Scene", StringComparison.OrdinalIgnoreCase))
                {
                    AddIssue(level, null, "level_xml", level.LevelFile,
                        new InvalidDataException("Invalid child inside <Scenes>: " + sceneNode.Name));
                    continue;
                }
                SceneRecord scene = new SceneRecord();
                scene.LevelName = level.LevelName;
                scene.DeclarationIndex = ++declarations;
                level.Scenes.Add(scene);
                ProcessScene(contentRoot, Path.GetDirectoryName(level.LevelFile), level, sceneNode, scene);
            }
        }
        if (containers == 0)
            AddIssue(level, null, "level_xml", level.LevelFile,
                new InvalidDataException("Level XML has no <Scenes> container"));
        else if (declarations == 0)
            AddIssue(level, null, "level_xml", level.LevelFile,
                new InvalidDataException("Level XML declares no scenes"));
    }

    private static void ProcessScene(string contentRoot, string levelDirectory, LevelRecord level,
        XmlNode sceneNode, SceneRecord scene)
    {
        string declared = sceneNode.InnerText.Trim().Replace('\\', '/');
        scene.DeclaredScene = declared;
        string sceneXml;
        if (!TryResolveRelativeXml(levelDirectory, declared, out sceneXml))
        {
            AddIssue(scene, "scene_reference", declared,
                new InvalidDataException("Scene reference must be a safe relative .xml path inside Content/Levels"));
            return;
        }
        scene.SceneXml = sceneXml;
        scene.SceneName = Path.GetFileNameWithoutExtension(sceneXml).ToLowerInvariant();
        scene.IdentityValid = true;
        if (!File.Exists(sceneXml))
        {
            AddIssue(scene, "scene_xml", sceneXml, new FileNotFoundException("Declared scene XML is missing"));
            return;
        }
        try { scene.SceneXmlSha256 = SourceXnb.FileSHA(sceneXml); }
        catch (Exception ex)
        {
            AddIssue(scene, "scene_xml", sceneXml, ex);
            return;
        }

        XmlDocument document;
        string model;
        try
        {
            document = LoadXml(sceneXml);
            if (document.DocumentElement == null ||
                !String.Equals(document.DocumentElement.Name, "Scene", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Scene XML root is not <Scene>");
            List<XmlNode> models = new List<XmlNode>();
            foreach (XmlNode child in document.DocumentElement.ChildNodes)
                if (String.Equals(child.Name, "model", StringComparison.OrdinalIgnoreCase))
                    models.Add(child);
            if (models.Count != 1)
                throw new InvalidDataException("Scene XML must contain exactly one direct <model>; found " + models.Count);
            model = models[0].InnerText.Trim();
        }
        catch (Exception ex)
        {
            AddIssue(scene, "scene_xml", sceneXml, ex);
            return;
        }

        scene.ModelName = model;
        if (model.Length == 0)
        {
            scene.IdentityValid = false;
            AddIssue(scene, "scene_identity", sceneXml, new InvalidDataException("Scene model name is empty"));
            return;
        }

        string xnb;
        if (!TryResolveModelXnb(contentRoot, Path.GetDirectoryName(sceneXml), model, out xnb))
        {
            scene.IdentityValid = false;
            AddIssue(scene, "source_xnb", sceneXml,
                new InvalidDataException("Scene model must resolve to an XNB inside Content/Levels"));
            return;
        }
        scene.Xnb = xnb;
        if (!File.Exists(scene.Xnb))
        {
            AddIssue(scene, "source_xnb", scene.Xnb, new FileNotFoundException("Original scene XNB is missing"));
            return;
        }
        try { scene.XnbSha256 = SourceXnb.FileSHA(scene.Xnb); }
        catch (Exception ex)
        {
            AddIssue(scene, "source_xnb", scene.Xnb, ex);
            return;
        }

        try
        {
            OriginalLevel original = SourceXnb.Load(scene.Xnb, scene.XnbSha256);
            scene.Loaded = true;
            scene.ExpandedSha256 = original.expanded_sha256;
            List<NativeLocator> locators = SourceXnb.DiscoverAllSourceAffineLocators(original);
            foreach (NativeLocator locator in locators)
            {
                if (locator == null || locator.name == null || !GameplayLocator.IsMatch(locator.name))
                    throw new InvalidDataException("Scanner returned a non-gameplay locator name");
                scene.ScannerLocatorNames.Add(locator.name.ToLowerInvariant());
            }
            scene.Areas.AddRange(UniqueSortedAreas(scene.ScannerLocatorNames));
            if (!scene.IdentityValid) scene.Areas.Clear();
            original = null;
        }
        catch (Exception ex)
        {
            scene.Loaded = false;
            scene.ExpandedSha256 = null;
            scene.ScannerLocatorNames.Clear();
            scene.Areas.Clear();
            AddIssue(scene, "source_xnb", scene.Xnb,
                new InvalidDataException("SourceXnb scanner rejected this XNB: " + ex.GetType().FullName + ": " + ex.Message));
        }
    }

    private static bool TryResolveRelativeXml(string root, string relative, out string fullPath)
    {
        fullPath = null;
        if (relative.Length == 0 || relative.StartsWith("/", StringComparison.Ordinal) ||
            Path.IsPathRooted(relative) || !relative.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            return false;
        string[] parts = relative.Split('/');
        foreach (string part in parts)
            if (part.Length == 0 || part == "." || part == ".." || part.IndexOf(':') >= 0)
                return false;
        string candidate = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
        if (!IsInside(root, candidate)) return false;
        fullPath = candidate;
        return true;
    }

    private static bool TryResolveModelXnb(string contentRoot, string sceneDirectory,
        string model, out string xnbPath)
    {
        xnbPath = null;
        string normalized = model.Replace('\\', '/');
        if (normalized.Length == 0 || normalized.StartsWith("/", StringComparison.Ordinal) ||
            Path.IsPathRooted(normalized) || normalized.IndexOf(':') >= 0) return false;
        string[] parts = normalized.Split('/');
        foreach (string part in parts)
            if (part.Length == 0) return false;
        string candidate = Path.GetFullPath(Path.Combine(sceneDirectory,
            normalized.Replace('/', Path.DirectorySeparatorChar) + ".xnb"));
        if (!IsInside(contentRoot, candidate)) return false;
        xnbPath = candidate;
        return true;
    }

    private static XmlDocument LoadXml(string path)
    {
        XmlReaderSettings settings = new XmlReaderSettings();
        settings.ProhibitDtd = true;
        settings.XmlResolver = null;
        using (XmlReader reader = XmlReader.Create(path, settings))
        {
            XmlDocument document = new XmlDocument();
            document.XmlResolver = null;
            document.PreserveWhitespace = false;
            document.Load(reader);
            return document;
        }
    }

    private static SortedDictionary<string, CatalogLevel> BuildCatalog(List<LevelRecord> levels)
    {
        SortedDictionary<string, CatalogLevel> catalog =
            new SortedDictionary<string, CatalogLevel>(StringComparer.OrdinalIgnoreCase);
        foreach (LevelRecord level in levels)
        {
            CatalogLevel catalogLevel;
            if (!catalog.TryGetValue(level.LevelName, out catalogLevel))
            {
                catalogLevel = new CatalogLevel();
                catalogLevel.LevelName = level.LevelName;
                catalog.Add(level.LevelName, catalogLevel);
            }
            else
            {
                string message = "Duplicate native Level.Name across .lvl files; all areas for this Level.Name are denied";
                foreach (LevelRecord previous in catalogLevel.Sources)
                    AddIssue(previous, null, "level_identity", previous.LevelFile, new InvalidDataException(message));
                AddIssue(level, null, "level_identity", level.LevelFile, new InvalidDataException(message));
            }
            catalogLevel.Sources.Add(level);

            SortedDictionary<string, List<SceneRecord>> groups =
                new SortedDictionary<string, List<SceneRecord>>(StringComparer.OrdinalIgnoreCase);
            foreach (SceneRecord scene in level.Scenes)
            {
                if (String.IsNullOrEmpty(scene.SceneName)) continue;
                List<SceneRecord> group;
                if (!groups.TryGetValue(scene.SceneName, out group))
                {
                    group = new List<SceneRecord>();
                    groups.Add(scene.SceneName, group);
                }
                group.Add(scene);
            }
            foreach (KeyValuePair<string, List<SceneRecord>> pair in groups)
            {
                CatalogEntry entry;
                if (!catalogLevel.Scenes.TryGetValue(pair.Key, out entry))
                {
                    entry = new CatalogEntry();
                    entry.SceneName = pair.Key.ToLowerInvariant();
                    catalogLevel.Scenes.Add(entry.SceneName, entry);
                }
                if (entry.Sources.Count != 0)
                {
                    string message = "Duplicate native scene key across declarations; all areas for this scene are denied";
                    foreach (SceneRecord previous in entry.Sources)
                        AddIssue(previous, "scene_identity", previous.SceneXml ?? previous.DeclaredScene,
                            new InvalidDataException(message));
                    foreach (SceneRecord duplicate in pair.Value)
                        AddIssue(duplicate, "scene_identity", duplicate.SceneXml ?? duplicate.DeclaredScene,
                            new InvalidDataException(message));
                }
                entry.Sources.AddRange(pair.Value);
            }
        }

        foreach (CatalogLevel level in catalog.Values)
        {
            bool levelDenied = false;
            foreach (LevelRecord source in level.Sources)
                if (source.Issues.Count != 0) levelDenied = true;
            foreach (CatalogEntry entry in level.Scenes.Values)
            {
                if (levelDenied)
                {
                    entry.Areas = new string[0];
                }
                else
                {
                    bool denied = false;
                    foreach (SceneRecord source in entry.Sources)
                        if (source.Issues.Count != 0 || !source.Loaded || !source.IdentityValid)
                            denied = true;
                    if (denied)
                    {
                        entry.Areas = new string[0];
                    }
                    else
                    {
                        List<string> intersection = new List<string>(entry.Sources[0].Areas);
                        for (int i = 1; i < entry.Sources.Count; ++i)
                        {
                            List<string> current = entry.Sources[i].Areas;
                            for (int j = intersection.Count - 1; j >= 0; --j)
                                if (!ContainsName(current, intersection[j])) intersection.RemoveAt(j);
                        }
                        entry.Areas = intersection.ToArray();
                    }
                }
                foreach (SceneRecord source in entry.Sources) source.EffectiveAreas = entry.Areas;
            }
        }
        return catalog;
    }

    private static bool ContainsName(List<string> names, string value)
    {
        foreach (string name in names)
            if (String.Equals(name, value, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static List<string> UniqueSortedAreas(List<string> names)
    {
        List<string> unique = new List<string>();
        foreach (string name in names)
        {
            if (!GameplayLocator.IsMatch(name)) throw new InvalidDataException("Invalid scanner locator " + name);
            if (!ContainsName(unique, name)) unique.Add(name);
        }
        unique.Sort(CompareAreas);
        return unique;
    }

    private static int CompareAreas(string left, string right)
    {
        int leftRank = AreaRank(left);
        int rightRank = AreaRank(right);
        if (leftRank != rightRank) return leftRank.CompareTo(rightRank);
        if (leftRank == 2) return String.CompareOrdinal(left, right);
        string leftDigits = left.Substring(leftRank == 0 ? 5 : 4);
        string rightDigits = right.Substring(rightRank == 0 ? 5 : 4);
        string leftSignificant = leftDigits.TrimStart('0');
        string rightSignificant = rightDigits.TrimStart('0');
        if (leftSignificant.Length == 0) leftSignificant = "0";
        if (rightSignificant.Length == 0) rightSignificant = "0";
        int byLength = leftSignificant.Length.CompareTo(rightSignificant.Length);
        if (byLength != 0) return byLength;
        int byValue = String.CompareOrdinal(leftSignificant, rightSignificant);
        if (byValue != 0) return byValue;
        return String.CompareOrdinal(left, right);
    }

    private static int AreaRank(string name)
    {
        if (name.StartsWith("start", StringComparison.Ordinal)) return 0;
        if (name.StartsWith("move", StringComparison.Ordinal)) return 1;
        if (name == "exit") return 2;
        throw new InvalidDataException("Invalid area name " + name);
    }

    private static string RenderSource(SortedDictionary<string, CatalogLevel> catalog)
    {
        StringBuilder sb = new StringBuilder(16 * 1024);
        sb.Append("// Generated by SemanticSceneCatalogGenerator from original XNB4 affine locators.\n");
        sb.Append("// Do not edit. Names are canonical lower-invariant; lookups are OrdinalIgnoreCase.\n");
        sb.Append("using System;\n");
        sb.Append("using System.Collections.Generic;\n\n");
        sb.Append("namespace MagickaFirstPerson\n");
        sb.Append("{\n");
        sb.Append("    internal static class SemanticSceneCatalog\n");
        sb.Append("    {\n");
        sb.Append("        private static readonly string[] NoAreas = new string[0];\n");
        sb.Append("        private static readonly Dictionary<string, Dictionary<string, string[]>> Levels;\n\n");
        sb.Append("        static SemanticSceneCatalog()\n");
        sb.Append("        {\n");
        sb.Append("            Levels = new Dictionary<string, Dictionary<string, string[]>>(StringComparer.OrdinalIgnoreCase);\n");
        sb.Append("            Dictionary<string, string[]> scenes;\n");
        foreach (CatalogLevel level in catalog.Values)
        {
            sb.Append("\n");
            sb.Append("            scenes = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);\n");
            foreach (CatalogEntry entry in level.Scenes.Values)
            {
                sb.Append("            scenes.Add(").Append(Quote(entry.SceneName)).Append(", ");
                if (entry.Areas.Length == 0)
                {
                    sb.Append("NoAreas");
                }
                else
                {
                    sb.Append("new string[] { ");
                    for (int i = 0; i < entry.Areas.Length; ++i)
                    {
                        if (i != 0) sb.Append(", ");
                        sb.Append(Quote(entry.Areas[i]));
                    }
                    sb.Append(" }");
                }
                sb.Append(");\n");
            }
            sb.Append("            Levels.Add(").Append(Quote(level.LevelName)).Append(", scenes);\n");
        }
        sb.Append("        }\n\n");
        sb.Append("        internal static bool Contains(string levelName, string sceneName, string areaName)\n");
        sb.Append("        {\n");
        sb.Append("            if (String.IsNullOrEmpty(levelName) || String.IsNullOrEmpty(sceneName) ||\n");
        sb.Append("                String.IsNullOrEmpty(areaName)) return false;\n");
        sb.Append("            Dictionary<string, string[]> scenes;\n");
        sb.Append("            if (!Levels.TryGetValue(levelName, out scenes)) return false;\n");
        sb.Append("            string[] areas;\n");
        sb.Append("            if (!scenes.TryGetValue(sceneName, out areas) || areas.Length == 0) return false;\n");
        sb.Append("            for (int i = 0; i < areas.Length; ++i)\n");
        sb.Append("                if (String.Equals(areas[i], areaName, StringComparison.OrdinalIgnoreCase)) return true;\n");
        sb.Append("            return false;\n");
        sb.Append("        }\n\n");
        sb.Append("        internal static string[] GetAreas(string levelName, string sceneName)\n");
        sb.Append("        {\n");
        sb.Append("            if (String.IsNullOrEmpty(levelName) || String.IsNullOrEmpty(sceneName)) return NoAreas;\n");
        sb.Append("            Dictionary<string, string[]> scenes;\n");
        sb.Append("            if (!Levels.TryGetValue(levelName, out scenes)) return NoAreas;\n");
        sb.Append("            string[] areas;\n");
        sb.Append("            if (!scenes.TryGetValue(sceneName, out areas)) return NoAreas;\n");
        sb.Append("            string[] copy = new string[areas.Length];\n");
        sb.Append("            Array.Copy(areas, copy, areas.Length);\n");
        sb.Append("            return copy;\n");
        sb.Append("        }\n");
        sb.Append("    }\n");
        sb.Append("}\n");
        return sb.ToString();
    }

    private static string Quote(string value)
    {
        StringBuilder sb = new StringBuilder(value.Length + 2);
        sb.Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20 || (c >= 0xd800 && c <= 0xdfff))
                        sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    private static void AddIssue(LevelRecord level, string scene, string stage, string source, Exception ex)
    {
        level.Issues.Add(new Issue {
            Level = level.LevelName, Scene = scene, Stage = stage, Source = source,
            Message = ex.GetType().FullName + ": " + ex.Message
        });
    }

    private static void AddIssue(SceneRecord scene, string stage, string source, Exception ex)
    {
        scene.Issues.Add(new Issue {
            Level = scene.LevelName, Scene = scene.SceneName, Stage = stage, Source = source,
            Message = ex.GetType().FullName + ": " + ex.Message
        });
    }

    private static List<Issue> CollectIssues(List<LevelRecord> levels)
    {
        List<Issue> result = new List<Issue>();
        foreach (LevelRecord level in levels)
        {
            result.AddRange(level.Issues);
            foreach (SceneRecord scene in level.Scenes) result.AddRange(scene.Issues);
        }
        return result;
    }

    private sealed class Counts
    {
        public int LevelFiles;
        public int Levels;
        public int SceneDeclarations;
        public int Scenes;
        public int LocatorInstances;
        public int AllowedAreaNames;
        public int EmptyScenes;
        public int UniqueSourceXnbs;
        public int LoadedSourceXnbs;
        public int ScenesWithErrors;
        public int Errors;
    }

    private static Counts Count(List<LevelRecord> levels,
        SortedDictionary<string, CatalogLevel> catalog, List<Issue> issues)
    {
        Counts result = new Counts();
        result.LevelFiles = levels.Count;
        result.Levels = catalog.Count;
        result.Errors = issues.Count;
        List<string> sourceXnbs = new List<string>();
        List<string> loadedXnbs = new List<string>();
        foreach (LevelRecord level in levels)
        {
            result.SceneDeclarations += level.Scenes.Count;
            foreach (SceneRecord scene in level.Scenes)
            {
                result.LocatorInstances += scene.ScannerLocatorNames.Count;
                if (scene.Issues.Count != 0) ++result.ScenesWithErrors;
                if (!String.IsNullOrEmpty(scene.Xnb) && !ContainsName(sourceXnbs, scene.Xnb))
                    sourceXnbs.Add(scene.Xnb);
                if (scene.Loaded && !String.IsNullOrEmpty(scene.Xnb) && !ContainsName(loadedXnbs, scene.Xnb))
                    loadedXnbs.Add(scene.Xnb);
            }
        }
        result.UniqueSourceXnbs = sourceXnbs.Count;
        result.LoadedSourceXnbs = loadedXnbs.Count;
        foreach (CatalogLevel level in catalog.Values)
        {
            result.Scenes += level.Scenes.Count;
            foreach (CatalogEntry entry in level.Scenes.Values)
            {
                result.AllowedAreaNames += entry.Areas.Length;
                if (entry.Areas.Length == 0) ++result.EmptyScenes;
            }
        }
        return result;
    }

    private static string RenderValidation(Options options, string scannerSha, string upstreamScannerSha,
        List<LevelRecord> levels, SortedDictionary<string, CatalogLevel> catalog, Counts counts,
        List<Issue> issues, string sourceSha)
    {
        StringBuilder sb = new StringBuilder(64 * 1024);
        sb.Append("{\n");
        sb.Append("  \"schema\": \"semantic_scene_catalog.validation.v1\",\n");
        sb.Append("  \"ok\": ").Append(issues.Count == 0 ? "true" : "false").Append(",\n");
        sb.Append("  \"generator\": {\n");
        sb.Append("    \"executable\": ").Append(J(DisplayPath(Assembly.GetExecutingAssembly().Location))).Append(",\n");
        sb.Append("    \"executable_sha256\": ").Append(J(SourceXnb.FileSHA(Assembly.GetExecutingAssembly().Location))).Append(",\n");
        sb.Append("    \"scanner_source\": ").Append(J(DisplayPath(options.ScannerSource))).Append(",\n");
        sb.Append("    \"scanner_source_sha256\": ").Append(J(scannerSha)).Append(",\n");
        sb.Append("    \"upstream_scanner_source\": ").Append(J(DisplayPath(options.UpstreamScannerSource))).Append(",\n");
        sb.Append("    \"upstream_scanner_source_sha256\": ").Append(J(upstreamScannerSha)).Append(",\n");
        sb.Append("    \"clr2_compatibility_patch\": \"Stream.CopyTo replaced only by equivalent 81920-byte read/write loop\",\n");
        sb.Append("    \"content_root\": ").Append(J(DisplayPath(options.ContentRoot))).Append(",\n");
        sb.Append("    \"generated_source\": ").Append(J(DisplayPath(options.OutputSource))).Append(",\n");
        sb.Append("    \"generated_source_sha256\": ").Append(J(sourceSha)).Append("\n");
        sb.Append("  },\n");
        sb.Append("  \"policy\": {\n");
        sb.Append("    \"lookup\": \"ordinal-ignore-case\",\n");
        sb.Append("    \"canonical_names\": \"lower-invariant\",\n");
        sb.Append("    \"scene_identity_source\": \"declared scene XML filename stem (native GameScene.Name/ID); model resolves XNB only\",\n");
        sb.Append("    \"area_order\": [\"startN numeric\", \"moveN numeric\", \"exit\"],\n");
        sb.Append("    \"area_membership\": \"exact scanner locator name only; no base-name expansion\",\n");
        sb.Append("    \"locator_source\": \"SourceXnb.DiscoverAllSourceAffineLocators after SourceXnb.Load(XNB, actual_SHA256)\",\n");
        sb.Append("    \"error_policy\": \"retain scene with empty allowlist\",\n");
        sb.Append("    \"generated_source_contains_coordinates\": false\n");
        sb.Append("  },\n");
        sb.Append("  \"counts\": {\n");
        sb.Append("    \"level_files\": ").Append(N(counts.LevelFiles)).Append(",\n");
        sb.Append("    \"levels\": ").Append(N(counts.Levels)).Append(",\n");
        sb.Append("    \"scene_declarations\": ").Append(N(counts.SceneDeclarations)).Append(",\n");
        sb.Append("    \"scenes\": ").Append(N(counts.Scenes)).Append(",\n");
        sb.Append("    \"locators\": ").Append(N(counts.LocatorInstances)).Append(",\n");
        sb.Append("    \"allowed_area_names\": ").Append(N(counts.AllowedAreaNames)).Append(",\n");
        sb.Append("    \"empty_scenes\": ").Append(N(counts.EmptyScenes)).Append(",\n");
        sb.Append("    \"unique_source_xnbs\": ").Append(N(counts.UniqueSourceXnbs)).Append(",\n");
        sb.Append("    \"loaded_source_xnbs\": ").Append(N(counts.LoadedSourceXnbs)).Append(",\n");
        sb.Append("    \"scenes_with_errors\": ").Append(N(counts.ScenesWithErrors)).Append(",\n");
        sb.Append("    \"errors\": ").Append(N(counts.Errors)).Append("\n");
        sb.Append("  },\n");
        sb.Append("  \"errors\": ").Append(RenderIssues(issues, 2)).Append(",\n");
        sb.Append("  \"levels\": [\n");
        for (int i = 0; i < levels.Count; ++i)
        {
            LevelRecord level = levels[i];
            sb.Append("    {\n");
            sb.Append("      \"level_name\": ").Append(J(level.LevelName)).Append(",\n");
            sb.Append("      \"level_file\": ").Append(J(DisplayPath(level.LevelFile))).Append(",\n");
            sb.Append("      \"level_xml_sha256\": ").Append(J(level.LevelSha256)).Append(",\n");
            sb.Append("      \"scene_declaration_count\": ").Append(N(level.Scenes.Count)).Append(",\n");
            sb.Append("      \"errors\": ").Append(JsonArray(IssueMessages(level.Issues))).Append(",\n");
            sb.Append("      \"scenes\": [\n");
            for (int j = 0; j < level.Scenes.Count; ++j)
            {
                SceneRecord scene = level.Scenes[j];
                sb.Append("        {\n");
                sb.Append("          \"declaration_index\": ").Append(N(scene.DeclarationIndex)).Append(",\n");
                sb.Append("          \"scene_name\": ").Append(J(scene.SceneName)).Append(",\n");
                sb.Append("          \"model_name\": ").Append(J(scene.ModelName)).Append(",\n");
                sb.Append("          \"declared_scene\": ").Append(J(scene.DeclaredScene)).Append(",\n");
                sb.Append("          \"scene_xml\": ").Append(J(DisplayPath(scene.SceneXml))).Append(",\n");
                sb.Append("          \"scene_xml_sha256\": ").Append(J(scene.SceneXmlSha256)).Append(",\n");
                sb.Append("          \"source_xnb\": ").Append(J(DisplayPath(scene.Xnb))).Append(",\n");
                sb.Append("          \"source_xnb_sha256\": ").Append(J(scene.XnbSha256)).Append(",\n");
                sb.Append("          \"expanded_xnb_sha256\": ").Append(J(scene.ExpandedSha256)).Append(",\n");
                sb.Append("          \"scanner_locator_instances\": ").Append(N(scene.ScannerLocatorNames.Count)).Append(",\n");
                sb.Append("          \"scanner_locator_names\": ").Append(JsonArray(scene.ScannerLocatorNames)).Append(",\n");
                sb.Append("          \"allowlist\": ").Append(JsonArray(ToList(scene.EffectiveAreas))).Append(",\n");
                sb.Append("          \"status\": ").Append(J(scene.Issues.Count != 0 ? "error" :
                    (scene.EffectiveAreas.Length == 0 ? "empty" : "ok"))).Append(",\n");
                sb.Append("          \"errors\": ").Append(JsonArray(IssueMessages(scene.Issues))).Append("\n");
                sb.Append("        }").Append(j + 1 < level.Scenes.Count ? "," : "").Append('\n');
            }
            sb.Append("      ]\n");
            sb.Append("    }").Append(i + 1 < levels.Count ? "," : "").Append('\n');
        }
        sb.Append("  ]\n");
        sb.Append("}\n");
        return sb.ToString();
    }

    private static string RenderIssues(List<Issue> issues, int indent)
    {
        if (issues.Count == 0) return "[]";
        StringBuilder sb = new StringBuilder();
        string pad = new string(' ', indent);
        sb.Append("[\n");
        for (int i = 0; i < issues.Count; ++i)
        {
            Issue issue = issues[i];
            sb.Append(pad).Append("  {\n");
            sb.Append(pad).Append("    \"level\": ").Append(J(issue.Level)).Append(",\n");
            sb.Append(pad).Append("    \"scene\": ").Append(J(issue.Scene)).Append(",\n");
            sb.Append(pad).Append("    \"stage\": ").Append(J(issue.Stage)).Append(",\n");
            sb.Append(pad).Append("    \"source\": ").Append(J(DisplayPath(issue.Source))).Append(",\n");
            sb.Append(pad).Append("    \"message\": ").Append(J(issue.Message)).Append("\n");
            sb.Append(pad).Append("  }").Append(i + 1 < issues.Count ? "," : "").Append('\n');
        }
        sb.Append(pad).Append("]");
        return sb.ToString();
    }

    private static List<string> IssueMessages(List<Issue> issues)
    {
        List<string> result = new List<string>();
        foreach (Issue issue in issues) result.Add(issue.Message);
        return result;
    }

    private static List<string> ToList(string[] values)
    {
        List<string> result = new List<string>();
        if (values != null) result.AddRange(values);
        return result;
    }

    private static string JsonArray(List<string> values)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        for (int i = 0; i < values.Count; ++i)
        {
            if (i != 0) sb.Append(", ");
            sb.Append(J(values[i]));
        }
        sb.Append(']');
        return sb.ToString();
    }

    private static string J(string value)
    {
        if (value == null) return "null";
        StringBuilder sb = new StringBuilder(value.Length + 2);
        sb.Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20 || (c >= 0xd800 && c <= 0xdfff))
                        sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    private static string N(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static string DisplayPath(string path)
    {
        return path == null ? null : Path.GetFullPath(path).Replace('\\', '/');
    }
}
