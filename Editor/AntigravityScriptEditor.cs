using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Unity.CodeEditor;

namespace Melozing.Editor
{
    [InitializeOnLoad]
    public class AntigravityScriptEditor : IExternalCodeEditor
    {
        private static AntigravityScriptEditor _instance;
        private static CodeEditor.Installation[] _cachedInstallations;

        private static readonly string[] SupportedExtensions =
        {
            ".cs", ".txt", ".json", ".xml", ".shader", ".compute",
            ".cginc", ".hlsl", ".glsl", ".yaml", ".yml", ".md",
            ".asmdef", ".uxml", ".uss"
        };

        static AntigravityScriptEditor()
        {
            _instance = new AntigravityScriptEditor();
            CodeEditor.Register(_instance);
        }

        // ── Installation Discovery ───────────────────────────────────────────
        public CodeEditor.Installation[] Installations
        {
            get
            {
                if (_cachedInstallations == null)
                    _cachedInstallations = DiscoverInstallations();
                return _cachedInstallations;
            }
        }

        private static CodeEditor.Installation[] DiscoverInstallations()
        {
            var found = GetCandidatePaths()
                .Distinct()
                .Where(p => !string.IsNullOrEmpty(p) && (File.Exists(p) || IsCliCommand(p)))
                .Select(p => new CodeEditor.Installation { Name = "Antigravity IDE", Path = p })
                .ToList();

            string stored = AntigravitySettings.Instance.executablePath;
            if (!string.IsNullOrEmpty(stored) &&
                found.All(i => !string.Equals(i.Path, stored, StringComparison.OrdinalIgnoreCase)))
            {
                found.Insert(0, new CodeEditor.Installation { Name = "Antigravity IDE", Path = stored });
            }

            if (found.Count == 0)
            {
                found.Add(new CodeEditor.Installation
                {
                    Name = "Antigravity (not found – configure path in Preferences)",
                    Path = "antigravity"
                });
            }

            return found.ToArray();
        }

        private static string[] GetCandidatePaths()
        {
#if UNITY_EDITOR_WIN
            string local  = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string prog   = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string prog86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            return new[]
            {
                Path.Combine(local,  "Programs", "Antigravity", "Antigravity.exe"),
                Path.Combine(prog,   "Antigravity", "Antigravity.exe"),
                Path.Combine(prog86, "Antigravity", "Antigravity.exe"),
                Path.Combine(local,  "Programs", "antigravity", "antigravity.exe"),
                Path.Combine(prog,   "antigravity", "antigravity.exe"),
            };
#elif UNITY_EDITOR_OSX
            return new[] { "/Applications/Antigravity.app/Contents/MacOS/Antigravity" };
#else
            return new[] { "/usr/bin/antigravity", "/usr/local/bin/antigravity", "/bin/antigravity" };
#endif
        }

        // ── EditorPath ───────────────────────────────────────────────────────
        public static string EditorPath
        {
            get
            {
                string p = AntigravitySettings.Instance.executablePath;
                return !string.IsNullOrEmpty(p) ? p :
                    (GetCandidatePaths().FirstOrDefault(File.Exists) ?? "antigravity");
            }
            set
            {
                AntigravitySettings.Instance.executablePath = value;
                AntigravitySettings.Instance.Save();
                _cachedInstallations = null;
            }
        }

        public static string ArgumentsFormat
        {
            get => AntigravitySettings.Instance.argumentsFormat;
            set { AntigravitySettings.Instance.argumentsFormat = value; AntigravitySettings.Instance.Save(); }
        }

        public static bool OpenFileExternal(string filePath, int line, int column)
        {
            if (_instance == null) _instance = new AntigravityScriptEditor();
            string projectPath = Directory.GetParent(Application.dataPath).FullName;
            return _instance.OpenFileInProject(projectPath, filePath, line, column);
        }

        // ── IExternalCodeEditor ──────────────────────────────────────────────
        public void Initialize(string editorInstallationPath)
        {
            if (!string.IsNullOrEmpty(editorInstallationPath) && File.Exists(editorInstallationPath))
                if (!string.Equals(EditorPath, editorInstallationPath, StringComparison.OrdinalIgnoreCase))
                    EditorPath = editorInstallationPath;
            AntigravitySettings.Instance.PerformFirstTimeSetup();
        }

        public bool TryGetInstallationForPath(string editorPath, out CodeEditor.Installation installation)
        {
            if (string.IsNullOrEmpty(editorPath)) { installation = default; return false; }

            string fileName = Path.GetFileNameWithoutExtension(editorPath).ToLowerInvariant();
            if (fileName == "antigravity")
            { installation = new CodeEditor.Installation { Name = "Antigravity IDE", Path = editorPath }; return true; }

            if (GetCandidatePaths().Any(c => string.Equals(c, editorPath, StringComparison.OrdinalIgnoreCase)))
            { installation = new CodeEditor.Installation { Name = "Antigravity IDE", Path = editorPath }; return true; }

            if (string.Equals(AntigravitySettings.Instance.executablePath, editorPath, StringComparison.OrdinalIgnoreCase))
            { installation = new CodeEditor.Installation { Name = "Antigravity IDE", Path = editorPath }; return true; }

            if (editorPath.IndexOf("antigravity", StringComparison.OrdinalIgnoreCase) >= 0)
            { installation = new CodeEditor.Installation { Name = "Antigravity IDE", Path = editorPath }; return true; }

            installation = default; return false;
        }

        public bool OpenProject(string filePath = "", int line = -1, int column = -1)
        {
            string projectPath = Directory.GetParent(Application.dataPath).FullName;
            if (!string.IsNullOrEmpty(filePath))
                return OpenFileInProject(projectPath, filePath, line, column);
            return LaunchAntigravity($"--new-window \"{projectPath}\"");
        }

        private bool OpenFileInProject(string projectPath, string filePath, int line, int column)
        {
            if (!File.Exists(filePath))
            { UnityEngine.Debug.LogWarning($"[Antigravity] File not found: {filePath}"); return false; }

            if (!Array.Exists(SupportedExtensions,
                ext => ext == Path.GetExtension(filePath).ToLowerInvariant())) return false;

            projectPath = projectPath.Replace('/', Path.DirectorySeparatorChar);
            filePath    = filePath.Replace('/', Path.DirectorySeparatorChar);

            string args = $"--new-window \"{projectPath}\" -g \"{filePath}\":{Math.Max(1,line)}:{Math.Max(0,column)}";
            return LaunchAntigravity(args);
        }

        public void OnGUI()
        {
            // Version label (top-right, like cursor package)
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            try
            {
                var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssembly(GetType().Assembly);
                if (pkg != null)
                {
                    var style = new GUIStyle { richText = true, margin = new RectOffset(0, 4, 0, 0) };
                    GUILayout.Label($"<size=10><color=grey>Antigravity IDE Editor v{pkg.version} enabled</color></size>", style);
                }
            }
            catch { }
            GUILayout.EndHorizontal();

            // Generate .csproj checkboxes (matches cursor layout)
            var s = AntigravitySettings.Instance;
            EditorGUILayout.LabelField("Generate .csproj files for:");
            EditorGUI.indentLevel++;
            s.includeEmbeddedPackages  = EditorGUILayout.Toggle("Embedded packages",             s.includeEmbeddedPackages);
            s.includeLocalPackages     = EditorGUILayout.Toggle("Local packages",                s.includeLocalPackages);
            s.includeRegistryPackages  = EditorGUILayout.Toggle("Registry packages",             s.includeRegistryPackages);
            s.includeGitPackages       = EditorGUILayout.Toggle("Git packages",                  s.includeGitPackages);
            s.includeBuiltinPackages   = EditorGUILayout.Toggle("Built-in packages",             s.includeBuiltinPackages);
            s.includeLocalTarball      = EditorGUILayout.Toggle("Local tarball",                 s.includeLocalTarball);
            s.includeUnknownPackages   = EditorGUILayout.Toggle("Packages from unknown sources", s.includeUnknownPackages);
            s.includePlayerProjects    = EditorGUILayout.Toggle(new GUIContent("Player projects",
                "For each player project generate an additional csproj with the name 'project-player.csproj'"),
                s.includePlayerProjects);
            EditorGUI.indentLevel--;

            var rect = EditorGUI.IndentedRect(EditorGUILayout.GetControlRect());
            rect.width = 252;
            if (GUI.Button(rect, "Regenerate project files"))
                AntigravitySolutionSync.RegenerateSolution();

            if (GUI.changed) s.Save();
        }

        public void SyncAll() { }
        public void SyncIfNeeded(string[] a, string[] d, string[] m, string[] mf, string[] i) { }

        // ── Launch ───────────────────────────────────────────────────────────
        private bool LaunchAntigravity(string arguments)
        {
            try
            {
                string exe = EditorPath;
                if (!File.Exists(exe) && !IsCliCommand(exe))
                {
                    UnityEngine.Debug.LogError($"[Antigravity] Not found: {exe}\nSet path in Edit → Preferences → External Tools.");
                    return false;
                }
                var p = Process.Start(new ProcessStartInfo
                {
                    FileName         = exe,
                    Arguments        = arguments,
                    UseShellExecute  = true,
                    WorkingDirectory = File.Exists(exe) ? (Path.GetDirectoryName(exe) ?? "") : ""
                });
                return p != null;
            }
            catch (System.ComponentModel.Win32Exception ex)
            { UnityEngine.Debug.LogError($"[Antigravity] Win32 ({ex.NativeErrorCode}): {ex.Message}"); return false; }
            catch (Exception ex)
            { UnityEngine.Debug.LogError($"[Antigravity] {ex.GetType().Name}: {ex.Message}"); return false; }
        }

        private static bool IsCliCommand(string cmd) =>
            !string.IsNullOrEmpty(cmd) &&
            !cmd.Contains(Path.DirectorySeparatorChar.ToString()) &&
            !cmd.Contains(Path.AltDirectorySeparatorChar.ToString());
    }
}