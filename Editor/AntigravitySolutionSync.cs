using System;
using System.IO;
using System.Text;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;

namespace Melozing.Editor
{
    public static class AntigravitySolutionSync
    {
        private static string ProjectPath  => Directory.GetParent(Application.dataPath).FullName;
        private static string SolutionName => Path.GetFileName(ProjectPath);
        private static string SolutionPath => Path.Combine(ProjectPath, $"{SolutionName}.sln");

        public static void RegenerateSolution()
        {
            GenerateCompleteSolution();
            EditorUtility.DisplayDialog("Antigravity",
                $"Solution generated with {CountCsprojFiles()} projects!\n\nReopen the project in Antigravity to see the changes.", "OK");
        }

        public static void GenerateSolutionSilent() => GenerateCompleteSolution();

        private static int CountCsprojFiles() =>
            Directory.GetFiles(ProjectPath, "*.csproj", SearchOption.TopDirectoryOnly).Length;

        private static void GenerateCompleteSolution()
        {
            try
            {
                string[] all = Directory.GetFiles(ProjectPath, "*.csproj", SearchOption.TopDirectoryOnly);
                if (all.Length == 0) { Debug.LogWarning("[Antigravity] No .csproj files found."); return; }

                var settings = AntigravitySettings.Instance;
                var list = new System.Collections.Generic.List<string>();
                foreach (var f in all)
                    if (ShouldInclude(DeterminePackageType(Path.GetFileNameWithoutExtension(f)), settings))
                        list.Add(f);

                if (list.Count == 0) { Debug.LogWarning("[Antigravity] No projects match filter. Check External Tools settings."); return; }

                var sb = new StringBuilder();
                sb.AppendLine(); sb.AppendLine("Microsoft Visual Studio Solution File, Format Version 12.00");
                sb.AppendLine("# Visual Studio Version 17"); sb.AppendLine("VisualStudioVersion = 17.0.31903.59");
                sb.AppendLine("MinimumVisualStudioVersion = 10.0.40219.1");

                foreach (var f in list)
                {
                    string n = Path.GetFileNameWithoutExtension(f), guid = GetProjectGuid(f);
                    sb.AppendLine($"Project(\"{{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}}\") = \"{n}\", \"{Path.GetFileName(f)}\", \"{{{guid}}}\"");
                    sb.AppendLine("EndProject");
                }

                sb.AppendLine("Global");
                sb.AppendLine("\tGlobalSection(SolutionConfigurationPlatforms) = preSolution");
                sb.AppendLine("\t\tDebug|Any CPU = Debug|Any CPU"); sb.AppendLine("\t\tRelease|Any CPU = Release|Any CPU");
                sb.AppendLine("\tEndGlobalSection");
                sb.AppendLine("\tGlobalSection(ProjectConfigurationPlatforms) = postSolution");
                foreach (var f in list)
                {
                    string g = GetProjectGuid(f);
                    sb.AppendLine($"\t\t{{{g}}}.Debug|Any CPU.ActiveCfg = Debug|Any CPU");
                    sb.AppendLine($"\t\t{{{g}}}.Debug|Any CPU.Build.0 = Debug|Any CPU");
                    sb.AppendLine($"\t\t{{{g}}}.Release|Any CPU.ActiveCfg = Release|Any CPU");
                    sb.AppendLine($"\t\t{{{g}}}.Release|Any CPU.Build.0 = Release|Any CPU");
                }
                sb.AppendLine("\tEndGlobalSection");
                sb.AppendLine("\tGlobalSection(SolutionProperties) = preSolution");
                sb.AppendLine("\t\tHideSolutionNode = FALSE"); sb.AppendLine("\tEndGlobalSection");
                sb.AppendLine("EndGlobal");

                File.WriteAllText(SolutionPath, sb.ToString());
                Debug.Log($"[Antigravity] Solution generated: {SolutionPath}");
            }
            catch (Exception ex) { Debug.LogError($"[Antigravity] Failed: {ex.Message}"); }
        }

        private static string GetProjectGuid(string path)
        {
            try
            {
                var doc = XDocument.Load(path);
                XNamespace ns = doc.Root?.Name.Namespace ?? XNamespace.None;
                var el = doc.Root?.Element(ns + "PropertyGroup")?.Element(ns + "ProjectGuid");
                if (el != null) return el.Value.Trim('{', '}').ToUpperInvariant();
            }
            catch { }
            return GenerateDeterministicGuid(Path.GetFileNameWithoutExtension(path));
        }

        private static string GenerateDeterministicGuid(string name)
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(name))).ToString().ToUpperInvariant();
        }

        private enum PackageType { Player, Embedded, Local, Registry, Git, Builtin, Tarball, Unknown }

        private static PackageType DeterminePackageType(string name)
        {
            if (name.StartsWith("Assembly-CSharp") || !name.Contains(".")) return PackageType.Player;
            if (name == "MelozingAntigravityEditor") return PackageType.Local;
            if (name.StartsWith("com.unity.")) return PackageType.Builtin;

            string lockPath = Path.Combine(ProjectPath, "Packages", "packages-lock.json");
            if (File.Exists(lockPath))
            {
                try
                {
                    var t = TryDetectFromLock(name, File.ReadAllText(lockPath));
                    if (t.HasValue) return t.Value;
                }
                catch { }
            }

            string pkgDir = Path.Combine(ProjectPath, "Packages");
            if (Directory.Exists(pkgDir))
                foreach (var d in Directory.GetDirectories(pkgDir))
                    if (name.StartsWith(Path.GetFileName(d), StringComparison.OrdinalIgnoreCase))
                        return PackageType.Embedded;

            return PackageType.Player;
        }

        private static PackageType? TryDetectFromLock(string name, string content)
        {
            string search = name.ToLowerInvariant().Replace(".", "").Replace("-", "");
            int idx = content.IndexOf("\"dependencies\"");
            if (idx < 0) return null;
            while (true)
            {
                int s = content.IndexOf("\"com.", idx); if (s < 0) break;
                int e = content.IndexOf("\"", s + 1);  if (e < 0) break;
                string pkg = content.Substring(s + 1, e - s - 1).ToLowerInvariant().Replace(".", "").Replace("-", "");
                if (pkg.Contains(search) || search.Contains(pkg))
                {
                    int si = content.IndexOf("\"source\"", s);
                    if (si >= 0 && si < s + 500)
                    {
                        int v1 = content.IndexOf("\"", si + 8) + 1, v2 = content.IndexOf("\"", v1);
                        if (v1 > 0 && v2 > 0)
                            switch (content.Substring(v1, v2 - v1).ToLowerInvariant())
                            {
                                case "git":      return PackageType.Git;
                                case "local":    return PackageType.Local;
                                case "embedded": return PackageType.Embedded;
                                case "registry": return PackageType.Registry;
                                case "builtin":  return PackageType.Builtin;
                            }
                    }
                }
                idx = e;
            }
            return null;
        }

        private static bool ShouldInclude(PackageType t, AntigravitySettings s) => t switch
        {
            PackageType.Player   => s.includePlayerProjects,
            PackageType.Embedded => s.includeEmbeddedPackages,
            PackageType.Local    => s.includeLocalPackages,
            PackageType.Registry => s.includeRegistryPackages,
            PackageType.Git      => s.includeGitPackages,
            PackageType.Builtin  => s.includeBuiltinPackages,
            PackageType.Tarball  => s.includeLocalTarball,
            PackageType.Unknown  => s.includeUnknownPackages,
            _                    => true
        };
    }
}
