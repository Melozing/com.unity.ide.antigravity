using System.IO;
using UnityEditor;
using UnityEngine;

namespace Melozing.Editor
{
    [InitializeOnLoad]
    public static class AntigravityWorkspaceSetup
    {
        static AntigravityWorkspaceSetup()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        private static void AutoSetup()
        {
            if (!IsWorkspaceSetup) SetupWorkspaceSilent();
            if (!IsOmnisharpSetup) SetupOmnisharpSilent();
            if (!IsLaunchSetup)    SetupLaunchSilent();
        }

        private static string ProjectPath      => Directory.GetParent(Application.dataPath).FullName;
        private static string VscodeDir        => Path.Combine(ProjectPath, ".vscode");
        private static string SettingsPath     => Path.Combine(VscodeDir, "settings.json");
        private static string LaunchPath       => Path.Combine(VscodeDir, "launch.json");
        private static string OmnisharpPath    => Path.Combine(ProjectPath, "omnisharp.json");

        public static bool IsWorkspaceSetup => File.Exists(SettingsPath);
        public static bool IsLaunchSetup    => File.Exists(LaunchPath);
        public static bool IsOmnisharpSetup => File.Exists(OmnisharpPath);

        private static void SetupWorkspaceSilent()
        {
            try { Directory.CreateDirectory(VscodeDir); File.WriteAllText(SettingsPath, SETTINGS); }
            catch { }
        }

        private static void SetupOmnisharpSilent()
        {
            try { File.WriteAllText(OmnisharpPath, OMNISHARP); }
            catch { }
        }

        private static void SetupLaunchSilent()
        {
            try
            {
                Directory.CreateDirectory(VscodeDir);
                if (!File.Exists(LaunchPath)) File.WriteAllText(LaunchPath, LAUNCH);
                else PatchLaunch();
            }
            catch { }
        }

        private static void PatchLaunch()
        {
            try
            {
                string c = File.ReadAllText(LaunchPath);
                if (c.Contains("unity-debug") || c.Contains("Attach to Unity")) return;
                int i = c.LastIndexOf(']'); if (i < 0) return;
                File.WriteAllText(LaunchPath, c.Insert(i,
                    ",\n        {\n            \"name\": \"Attach to Unity\",\n            \"type\": \"unity-debug\",\n            \"request\": \"attach\"\n        }"));
            }
            catch { }
        }

        public static void SetupWorkspace()
        {
            Directory.CreateDirectory(VscodeDir);
            if (!File.Exists(SettingsPath) || EditorUtility.DisplayDialog("Antigravity",
                "settings.json exists. Overwrite?", "Yes", "No"))
                File.WriteAllText(SettingsPath, SETTINGS);

            SetupLaunchSilent();
            if (!File.Exists(OmnisharpPath)) File.WriteAllText(OmnisharpPath, OMNISHARP);
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("Antigravity", "Workspace configured!\n• settings.json\n• launch.json\n• omnisharp.json\n\nReopen in Antigravity to apply.", "OK");
        }

        private const string LAUNCH = "{\n    \"version\": \"0.2.0\",\n    \"configurations\": [\n        {\n            \"name\": \"Attach to Unity\",\n            \"type\": \"unity-debug\",\n            \"request\": \"attach\"\n        }\n    ]\n}";

        private const string SETTINGS = @"{
    ""files.exclude"": {
        ""**/.git"": true, ""**/.vscode"": true, ""Library/"": true,
        ""Logs/"": true, ""obj/"": true, ""Temp/"": true,
        ""UserSettings/"": true, ""ProjectSettings/"": true,
        ""*.csproj"": true, ""*.sln"": true, ""**/*.meta"": true
    },
    ""files.watcherExclude"": {
        ""**/Library/**"": true, ""**/Logs/**"": true,
        ""**/obj/**"": true, ""**/Temp/**"": true
    },
    ""search.exclude"": {
        ""**/Library"": true, ""**/Temp"": true, ""**/*.meta"": true
    }
}";

        private const string OMNISHARP = @"{
    ""RoslynExtensionsOptions"": { ""enableAnalyzersSupport"": true, ""enableImportCompletion"": true },
    ""MsBuild"": { ""LoadProjectsOnDemand"": false },
    ""FormattingOptions"": { ""enableEditorConfigSupport"": true, ""organizeImports"": true },
    ""FileOptions"": {
        ""SystemExcludeSearchPatterns"": [
            ""**/node_modules/**/*"", ""**/bin/**/*"", ""**/obj/**/*"",
            ""**/.git/**/*"", ""**/Library/**/*"", ""**/Temp/**/*""
        ]
    }
}";
    }
}
