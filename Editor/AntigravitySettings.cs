using System.IO;
using UnityEditor;
using UnityEngine;

namespace Melozing.Editor
{
    public class AntigravitySettings : ScriptableObject
    {
        private const string SETTINGS_PATH   = "Assets/Editor/AntigravitySettings.asset";
        private const string SETTINGS_FOLDER = "Assets/Editor";

        private static AntigravitySettings _instance;

        [Header("Executable")]
        public string executablePath = "";

        [Header("Command Format")]
        public string argumentsFormat = "$(File):$(Line)";

        [Header("Generate .csproj files for:")]
        public bool includeEmbeddedPackages  = true;
        public bool includeLocalPackages     = true;
        public bool includeRegistryPackages  = false;
        public bool includeGitPackages       = false;
        public bool includeBuiltinPackages   = false;
        public bool includeLocalTarball      = false;
        public bool includeUnknownPackages   = false;
        public bool includePlayerProjects    = true;

        [HideInInspector] public bool hasInitialized = false;

        public static AntigravitySettings Instance
        {
            get { if (_instance == null) _instance = LoadOrCreate(); return _instance; }
        }

        private static AntigravitySettings LoadOrCreate()
        {
            var s = AssetDatabase.LoadAssetAtPath<AntigravitySettings>(SETTINGS_PATH);
            if (s == null)
            {
                string[] guids = AssetDatabase.FindAssets("t:AntigravitySettings");
                if (guids.Length > 0)
                    s = AssetDatabase.LoadAssetAtPath<AntigravitySettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            if (s == null)
            {
                s = CreateInstance<AntigravitySettings>();
                MigrateFromEditorPrefs(s);
                if (!Directory.Exists(SETTINGS_FOLDER)) Directory.CreateDirectory(SETTINGS_FOLDER);
                AssetDatabase.CreateAsset(s, SETTINGS_PATH);
                AssetDatabase.SaveAssets();
            }
            return s;
        }

        private static void MigrateFromEditorPrefs(AntigravitySettings s)
        {
            if (EditorPrefs.HasKey("AntigravityEditor_Path"))
                s.executablePath  = EditorPrefs.GetString("AntigravityEditor_Path", "");
            if (EditorPrefs.HasKey("AntigravityEditor_Arguments"))
                s.argumentsFormat = EditorPrefs.GetString("AntigravityEditor_Arguments", "$(File):$(Line)");
        }

        public void Save() { EditorUtility.SetDirty(this); AssetDatabase.SaveAssets(); }

        public void ResetToDefaults()
        {
            executablePath = ""; argumentsFormat = "$(File):$(Line)";
            includeEmbeddedPackages = true; includeLocalPackages = true;
            includeRegistryPackages = false; includeGitPackages = false;
            includeBuiltinPackages = false; includeLocalTarball = false;
            includeUnknownPackages = false; includePlayerProjects = true;
            hasInitialized = false; Save();
        }

        public void PerformFirstTimeSetup()
        {
            if (hasInitialized) return;
            hasInitialized = true; Save();
            EditorApplication.delayCall += () =>
            {
                AntigravitySolutionSync.GenerateSolutionSilent();
                Debug.Log("[Antigravity] First-time setup completed.");
            };
        }
    }
}
