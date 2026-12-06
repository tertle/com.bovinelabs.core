# Settings

The Settings framework discovers project configuration `ScriptableObject` types, creates and organizes their assets, and presents them in **BovineLabs > Settings**. Choose the settings shape according to how the configured data must reach runtime code.

For process-wide developer tuning, command-line overrides, or Burst-compatible values that do not belong in a project asset, see [ConfigVars](ConfigVars.md).

## Choose a Settings Type

| Shape | Use it for | Runtime path |
|---|---|---|
| `ScriptableObject, ISettings` | Editor tooling or configuration referenced explicitly by another asset | Reference or load the asset yourself |
| `SettingsBase` | Authoring data that must bake ECS components into selected worlds | Read the baked ECS component |
| `SettingsSingleton<T>` | A configured global asset needed before ECS worlds or by managed runtime code | Access `T.I` |

Implementing `ISettings` provides Settings-window discovery and asset creation. It does not by itself include the asset in a player or create ECS data.

Editor world preparation creates missing package `SettingsBase` assets by default. Mark a settings class with `[SettingsOptional]` to require explicit creation instead. Package registration, automatic asset references and Settings-window discovery also leave missing optional settings absent. Create them through the type's `CreateAssetMenu` entry or `EditorSettingsUtility.GetSettings<T>()`; existing assets appear in the Settings window, receive automatic asset references and keep their normal settings-authoring routes.

## Assemblies

The Core assemblies have `autoReferenced` disabled:

| Assembly | Settings surface |
|---|---|
| `BovineLabs.Core` | `ISettings`, attributes, `SettingsSingleton<T>`, and `SettingsTag` |
| `BovineLabs.Core.Authoring` | `SettingsBase`, `SettingsAuthoring`, and `AuthoringSettingsUtility` |
| `BovineLabs.Core.Editor` | Settings window, `EditorSettingsUtility`, editor routing, and custom settings panels |

`BovineLabs.Core.Authoring` is constrained to `UNITY_EDITOR`. Do not call `AuthoringSettingsUtility` from player code.

## Plain Settings Assets

Use `ScriptableObject, ISettings` when the Settings window should own and display an asset but no automatic ECS or global runtime integration is required.

```csharp
namespace Example.Settings
{
    using BovineLabs.Core.Settings;
    using UnityEngine;

    [SettingsGroup("Game")]
    public sealed class GameConfiguration : ScriptableObject, ISettings
    {
        [SerializeField]
        private float musicVolume = 0.75f;

        [SerializeField]
        private bool enableTutorials = true;

        public float MusicVolume => this.musicVolume;

        public bool EnableTutorials => this.enableTutorials;
    }
}
```

Reference this asset from another included asset, load it through project-specific code, or use it only in editor tooling. The Settings framework does not automatically preload plain `ISettings` assets in a player.

## ECS-Integrated Settings

Inherit `SettingsBase` when the settings asset should bake ECS data through `SettingsAuthoring`.

```csharp
namespace Example.Settings
{
    using BovineLabs.Core.Authoring.Settings;
    using BovineLabs.Core.Settings;
    using Unity.Entities;
    using UnityEngine;

    public struct GameplayData : IComponentData
    {
        public float MoveSpeed;
        public int MaxHealth;
    }

    [SettingsGroup("Game")]
    [SettingsWorld("Client", "Server")]
    public sealed class GameplaySettings : SettingsBase
    {
        [SerializeField]
        private float playerMoveSpeed = 5;

        [SerializeField]
        private int maxHealth = 100;

        public override void Bake(Baker<SettingsAuthoring> baker, SettingsWorlds worlds)
        {
            var entity = baker.GetEntity(TransformUsageFlags.None);
            baker.AddComponent(entity, new GameplayData
            {
                MoveSpeed = this.playerMoveSpeed,
                MaxHealth = this.maxHealth,
            });
        }
    }
}
```

`SettingsAuthoring` adds `SettingsTag` to its entity, registers a baking dependency on each distinct settings asset, and invokes `Bake` on that asset. All settings assigned to one authoring component bake onto the same entity.

At runtime, read the component through normal ECS APIs:

```csharp
var settings = SystemAPI.GetSingleton<GameplayData>();
```

This requires exactly one matching component in the world. Avoid loading multiple `SettingsAuthoring` objects that bake the same singleton component into one world.

## Create and Organize Assets

In an interactive editor, when the Package Manager adds or updates a package, Core makes one pass over every settings type owned by an installed package and
creates any missing assets after registration finishes. The pass includes settings activated in an existing package by a newly installed optional dependency.
That package-registration pass does not run on ordinary domain reloads, create settings declared by project assemblies, or remove settings left behind by
removed packages. Editor world preparation also creates missing package `SettingsBase` assets and `EditorSettings`, including after editing an embedded
package without changing its registration. Open **BovineLabs > Settings** to create project settings and other settings assets.

1. Open **BovineLabs > Settings** and select a settings panel.
2. Configure the generated asset.
3. Configure paths and, when needed, customize ECS authoring assignments under **Core > Editor Settings**.

The default settings directory is `Assets/Settings/Settings`.

When Core first creates `EditorSettings`, it also creates settings-authoring prefabs under `Assets/Settings/Prefabs`. `GameSettings` is the default route,
while `ServiceSettings` and `MenuSettings` are additional routes. Projects with `com.unity.netcode` also receive `ServerSettings` and `ClientSettings`.
Each new prefab contains a root `SettingsAuthoring`, and Core immediately rebuilds their settings assignments. Existing prefabs at those paths are reused
when they already have `SettingsAuthoring` on the root; Core does not overwrite them.

Use `[SettingSubDirectory("UI")]` to create a new settings asset under `Assets/Settings/Settings/UI`. The configured root path in **Core > Editor Settings** is applied when an asset is created. Existing assets are discovered anywhere in the project and are not moved when the root or attribute changes.

Only one asset of each settings type is valid. Editor retrieval and authoring reconciliation reject duplicates; singleton initialization can initialize multiple assets and leave an order-dependent value in `T.I`.

Editor discovery caches settings asset GUIDs in `SessionState` across domain reloads. Each reload still resolves and loads the assets, validates their types,
and checks authoring assignments. Adding, deleting, moving, or changing the type of a settings asset invalidates discovery, as does a change to the concrete
settings types after compilation. Value edits and authoring or route edits trigger validation without repeating unchanged asset searches. Import-time
searches are not retained, and closing the Editor discards the session cache.

The Editor's singleton startup also caches the project-wide GUID search across code reloads. It resolves and initializes the assets before ECS systems
start. Asset inventory changes and changes to the concrete singleton types invalidate that search. The first search during an unsettled refresh warms the
cache after the Asset Database settles.

The Editor caches the required scripting define list for the session and refreshes it when its settings inputs change. On code reload it checks installed
build targets for missing required symbols and writes Player Settings only when the resulting list differs.

## Route ECS Settings to Worlds

`SettingsWorldAttribute` is an editor-time routing key. It does not inspect or filter ECS worlds at runtime.

Core passes the worlds served by the current settings prefab into `SettingsBase.Bake`. Query membership with `worlds.Contains("Client")`.
With NetCode the default prefab serves both Client and Server. Without NetCode it serves Game and any client or server role that resolves to it,
including implicit mappings. Explicitly configured route keys are included in both cases.
Baking requires an `EditorSettings` asset. The baker matches the source prefab against it and tracks it for rebaking.
A prefab can match multiple keys, including project-specific keys. Each assigned setting bakes once per prefab.

Core configures the standard routing when it creates `EditorSettings`. Configure custom routing under **BovineLabs > Settings > Core > Editor Settings**:

1. Create any extra prefabs containing `SettingsAuthoring` for project-specific routes.
2. Assign the default prefab to **Default Settings Authoring** when overriding `GameSettings`.
3. Add or change world-key and prefab pairs under **Settings Authoring**.
4. Click **Update Settings** to validate and rebuild every authoring assignment.

Routing behavior:

- A `SettingsBase` without `[SettingsWorld]` goes to the default authoring.
- Keys are matched case-insensitively against the configured world-key entries.
- A blank key routes to the default authoring.
- Without `com.unity.netcode`, unconfigured `client` and `server` keys route to the default authoring; explicit mappings still win.
- If none of the declared keys resolves to an assigned authoring, the setting falls back to default.
- Repeating a resolved authoring in the attribute does not duplicate the asset in that authoring.

Opening the Settings window or calling `EditorSettingsUtility.GetSettings<T>()` asks the editor utility to add a `SettingsBase` to its configured authoring.
The Editor world also reconciles assignments on startup and after settings assets or authoring prefabs are imported. Reconciliation resolves and validates
the complete asset and route snapshot before writing any prefab. Empty and unresolved prefab entries are removed while assignments are rebuilt from resolved
settings assets and their current routes. Existing settings assets that cannot be loaded, duplicate settings assets, and invalid configured routes are errors;
existing assignments are preserved when validation fails. Each changed prefab array is saved once and synchronously imported, while unchanged arrays are left alone.
If missing-asset creation or reconciliation repairs assignments after settings are already active in the Editor world, Core pauses previews and requests a
domain reload automatically so an older SubScene bake cannot reach consumers. When no settings are active yet, preparation continues with the repaired prefabs.
Use **Update Settings** after changing attributes or multi-world mappings without an asset import.

The selected authoring prefab still has to be present in content baked into the intended ECS world. The attribute alone does not load a SubScene or prefab.

## Provide ECS Settings to the Editor World

Editor systems can require settings even when the SubScene that normally contains them is not open. Core always loads **Default Settings Authoring** as an
Editor fallback. **Additional Editor World Settings** contains route keys resolved through the existing **Settings Authoring** mappings and includes
`client` by default. Every additional route must resolve to a configured `SettingsAuthoring`. Core loads each resolved prefab through
`SceneSystem`, so normal baker dependencies continue to invalidate and rebake it when a referenced settings asset changes. Empty keys are invalid and
prevent the Editor world from running.

The fallback is active only while no normal instance of that same prefab exists in the Editor world. Core instantiates the loaded prefab for the fallback
and destroys that instance when a SubScene supplies the same prefab. When the normal instance disappears, Core instantiates the fallback again. The source
prefab remains loaded for dependency tracking without creating duplicate settings singletons. Normal prefab instantiation preserves linked entities and
their `Disabled` components. Nested settings authoring prefabs must use separate routes.

`SettingsAuthoring` is only valid on a prefab root; baking throws when it is placed on a scene GameObject or an ordinary child of a prefab root. For editor baking, its
identity is marked ready only after every assigned setting has baked successfully. Core requires every selected prefab to finish loading with a ready
identity and rejects incomplete or duplicate authoritative instances before activating fallbacks.

If configuration, reconciliation, import, or baking fails, Core stops the current Editor world update and disables Initialization, Simulation, and
Presentation. Fix the reported configuration and reload the domain to restore previews. Changing the selected editor prefab routes also requires a domain
reload. Player baking and runtime systems are unaffected by this editor readiness policy.

While the Editor is compiling scripts or importing assets, Core quietly pauses the Editor world update groups. It retries settings preparation once the Editor
is ready, restoring the previous Simulation and Presentation enabled states. Normal compilation and import activity does not report a settings error or require
a domain reload to resume previews.

`EditorSettingsFallbackSystem` uses `SystemBase` because asset discovery, synchronous imports, and editor-world control require managed Unity APIs.
Systems that can run with Burst use `ISystem` with `[BurstCompile]` on `OnUpdate`.

Systems in Simulation or Presentation observe the resolved settings state. An Initialization system that consumes these settings must update after
`EditorSettingsFallbackSystem`; its `OnCreate` cannot consume the asynchronously loaded settings.

## Retrieve Settings in Editor and Authoring Code

### Editor tooling

```csharp
using BovineLabs.Core.Editor.Settings;

var settings = EditorSettingsUtility.GetSettings<GameConfiguration>();
```

`GetSettings<T>()` creates a missing asset and, when Core Editor Settings has a default authoring configured, attempts to wire `SettingsBase` into editor authoring configuration. Use `TryGetSettings<T>(out var settings)` when inspection must not create files or directories.

### Baking and authoring

```csharp
using BovineLabs.Core.Authoring.Settings;

var settings = this.DependsOn(AuthoringSettingsUtility.GetSettings<GameplaySettings>());
```

`AuthoringSettingsUtility.GetSettings<T>()` finds an existing asset and throws when none exists. Open the Settings window first to create it. When another baker reads the asset, register it with `DependsOn` so edits invalidate the bake.

`AuthoringSettingsUtility.GetSettings<T>(required: false)` returns null when the asset is missing. Both forms use the same lookup cache, refreshed when the asset database changes.

## Global SettingsSingleton Assets

Use `SettingsSingleton<T>` for managed configuration that must be available before ECS worlds are created, such as UI maps, boot assets, and lookup tables.

```csharp
namespace Example.Settings
{
    using BovineLabs.Core.Settings;
    using UnityEngine;

    [SettingsGroup("Game")]
    public sealed class GameBootstrapSettings : SettingsSingleton<GameBootstrapSettings>
    {
        [SerializeField]
        private TextAsset bootConfig;

        [SerializeField]
        private string defaultProfile = "Default";

        public TextAsset BootConfig => this.bootConfig;

        public string DefaultProfile => this.defaultProfile;

        protected override void OnInitialize()
        {
            // Rebuild non-serialized lookup state derived from the configured fields here.
        }
    }
}
```

Access the initialized asset with:

```csharp
var bootConfig = GameBootstrapSettings.I.BootConfig;
```

### Initialization

- Players initialize the preloaded settings at `AfterAssembliesLoaded`. K tables are ready for gameplay world startup without first reading `T.I`.
- In the Editor, `OnCodeInitializing` loads settings through the Asset Database so Edit Mode and baking can also read them.
- `OnInitialize()` runs after the concrete asset becomes `T.I`. Use it to rebuild non-serialized state.
- An early managed read of `T.I` resolves and initializes the configured asset. It throws if it cannot find exactly one asset of that type.

### Build inclusion

Before a player build, `CoreBuildSetup`:

1. Removes existing `SettingsSingleton` entries from `PlayerSettings.preloadedAssets`.
2. Adds every discovered singleton whose `IncludeInBuild` is `true`.
3. Removes all `SettingsSingleton` entries again after the build.

The build processor therefore owns preloaded-asset handling for this settings type. Do not rely on manually maintained `SettingsSingleton` entries in `PlayerSettings.preloadedAssets`.

Override `IncludeInBuild` and return `false` for settings that Player code can run without.

## Customize the Settings Window

`[SettingsGroup("Name")]` groups related settings panels. Without it, the panel uses the settings type's display name.

The Settings window hides panels with no visible serialized properties by default. Add `[AlwaysShowSettings]` when a custom editor draws the content or all serialized fields use `[HideInInspector]`.

For a fully custom panel, derive directly from `SettingsBasePanel<T>`. Override `OnActivate`, `OnDeactivate`, or `GetKeyWords` as needed. The Settings window discovers direct subclasses and uses their group, display name, empty-state, and filtering behavior instead of `GenericSettingsPanel<T>`.

## Troubleshooting

### A settings asset is missing

- After adding or updating a package, wait for Package Manager registration and compilation to finish.
- Open **BovineLabs > Settings** to create discoverable project settings or to recover from an interrupted automatic pass.
- Confirm the settings type is concrete, derives from `ScriptableObject`, and implements `ISettings`.
- Confirm the editor assembly references `BovineLabs.Core.Editor`.
- Use `EditorSettingsUtility.GetSettings<T>()` when creation is intended; `TryGetSettings` and `AuthoringSettingsUtility` do not create assets.

### A settings asset was created in the wrong directory

`SettingSubDirectory` and the configured settings root apply only during creation. Move an existing asset manually if its location should change, and keep only one asset of the type.

### ECS settings are missing from a world

- Confirm **Default Settings Authoring** is assigned.
- Confirm every `[SettingsWorld]` key has the expected case-insensitive mapping.
- Click **Update Settings** after routing changes.
- Confirm the selected authoring prefab or SubScene is actually baked into the world.
- Confirm the settings `Bake` method adds the expected component.
- If the Editor world was disabled, fix its reported settings error and reload the domain. A ready prefab identity confirms that every assigned settings
  baker completed; it does not create missing package settings assets. Open **BovineLabs > Settings** to create those assets before reloading.

### ECS singleton access reports zero or multiple matches

Inspect the baked `SettingsTag` entities. The intended world should contain one settings authoring path for each singleton component type.

### Baking does not react to a referenced settings edit

When a baker fetches another settings asset through `AuthoringSettingsUtility`, pass that asset to `baker.DependsOn(...)`.

### A configured SettingsSingleton is empty in a player

- Confirm its asset exists and is unique.
- Confirm `IncludeInBuild` is `true`.
- Read K tables after settings initialization. Unity does not guarantee ordering between callbacks registered for the same runtime initialization phase.
