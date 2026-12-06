namespace BovineLabs.Core.Editor.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using BovineLabs.Core.Authoring.Settings;
    using BovineLabs.Core.PropertyDrawers;
    using BovineLabs.Core.Settings;
    using UnityEditor;
    using UnityEngine;

    public class EditorSettings : ScriptableObject, ISettings
    {
        public const string SettingsKey = "bl.settings";
        public const string DefaultSettingsDirectory = "Assets/Settings/Settings";
        public const string DefaultSettingsPrefabDirectory = "Assets/Settings/Prefabs";

        [SerializeField]
        private List<string> _scriptingDefineSymbols = new List<string>();

        [SerializeField]
        private KeyPath[] _paths = Array.Empty<KeyPath>();

        [Header("Settings")]
        [SerializeField]
        private SettingsAuthoring _defaultSettingsAuthoring;

        [Tooltip("Additional world settings routes loaded as fallbacks in edit mode. Default settings are always included.")]
        [SerializeField]
        private string[] _additionalEditorWorldSettings = { "client" };

        [SerializeField]
        private KeyAuthoring[] _settingAuthoring = { new() { World = "service" } };

        public IReadOnlyList<string> ScriptingDefineSymbols => _scriptingDefineSymbols;

        public SettingsAuthoring DefaultSettingsAuthoring => _defaultSettingsAuthoring;

        public IReadOnlyList<string> AdditionalEditorWorldSettings => _additionalEditorWorldSettings;

        public IReadOnlyList<KeyAuthoring> SettingsAuthorings => _settingAuthoring;

        public void GetOrAddPath(string key, ref string path)
        {
            var result = _paths.FirstOrDefault(k => k.Key.ToLower() == key);
            if (result == null)
            {
                var serializedObject = new SerializedObject(this);
                serializedObject.Update();

                var serializedProperty = serializedObject.FindProperty("_paths");

                var index = serializedProperty.arraySize;
                serializedProperty.InsertArrayElementAtIndex(index);
                var keyPath = serializedProperty.GetArrayElementAtIndex(index);
                keyPath.FindPropertyRelative("Key").stringValue = key;
                keyPath.FindPropertyRelative("Path").stringValue = path;

                serializedObject.ApplyModifiedProperties();
                AssetDatabase.SaveAssetIfDirty(this);
                return;
            }

            path = result.Path;
        }

        public bool TryGetAuthoring(string world, out SettingsAuthoring authoring)
        {
            world = world.ToLower();

            authoring = _settingAuthoring.FirstOrDefault(k => k.World.ToLower() == world)?.Authoring;

#if !UNITY_NETCODE
            if (!authoring && world is "client" or "server")
            {
                authoring = _defaultSettingsAuthoring;
            }
#endif

            return authoring;
        }

        public SettingsWorlds GetWorlds(SettingsAuthoring authoring)
        {
            var prefab = EditorUtility.IsPersistent(authoring) ? authoring :
                PrefabUtility.GetCorrespondingObjectFromSourceAtPath(authoring, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(authoring));

            // Resolve both role keys even when a standalone project uses their implicit default mapping.
            var routes = _settingAuthoring.Select(route => route.World).Append("client").Append("server").Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(world => TryGetAuthoring(world, out var target) && target == prefab).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (prefab == _defaultSettingsAuthoring)
            {
#if UNITY_NETCODE
                routes.Add("client");
                routes.Add("server");
#else
                routes.Add("game");
#endif
            }

            return new SettingsWorlds(routes.ToArray());
        }

        internal void UpdateDefines(IReadOnlyList<string> add, IReadOnlyList<string> remove)
        {
            bool changes = false;

            foreach (var d in add)
            {
                if (!_scriptingDefineSymbols.Contains(d))
                {
                    _scriptingDefineSymbols.Add(d);
                    changes = true;
                }
            }

            if (remove != null)
            {
                foreach (var d in remove)
                {
                    if (_scriptingDefineSymbols.Contains(d))
                    {
                        _scriptingDefineSymbols.Remove(d);
                        changes = true;
                    }
                }
            }

            if (changes)
            {
                EditorUtility.SetDirty(this);
            }
        }

        internal void SetAuthorings(SettingsAuthoring defaultAuthoring, KeyAuthoring[] authorings)
        {
            _defaultSettingsAuthoring = defaultAuthoring;
            _settingAuthoring = authorings;
        }

        [Serializable]
        public class KeyPath
        {
            [InspectorReadOnly]
            public string Key = string.Empty;

            public string Path = string.Empty;
        }

        [Serializable]
        public class KeyAuthoring
        {
            public string World = string.Empty;

            public SettingsAuthoring Authoring;
        }
    }
}
