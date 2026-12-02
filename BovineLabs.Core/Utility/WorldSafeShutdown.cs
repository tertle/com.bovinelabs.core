namespace BovineLabs.Core.Utility
{
    using Unity.Entities;
    using Unity.Profiling;
    using Unity.Scripting.LifecycleManagement;
#if UNITY_EDITOR
    using UnityEditor;
#endif
    using UnityEngine;

    internal static partial class WorldSafeShutdown
    {
        [NoAutoStaticsCleanup]
        private static readonly ProfilerMarker CodeInitializingMarker = new("BovineLabs.Core.WorldSafeShutdown.Initialize");

        [NoAutoStaticsCleanup]
        internal static bool IsShuttingDown { get; private set; }

        [OnCodeInitializing]
        private static void Initialize()
        {
            using var marker = CodeInitializingMarker.Auto();

            Application.quitting += OnQuit;
#if UNITY_EDITOR
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.EnteredEditMode)
                {
                    IsShuttingDown = false;
                }
            };
#endif
        }

        private static void OnQuit()
        {
            IsShuttingDown = true;

            // ReSharper disable once ForCanBeConvertedToForeach
            for (var index = 0; index < World.All.Count; index++)
            {
                var world = World.All[index];
                if (!world.IsCreated || (world.Flags & WorldFlags.Live) == 0)
                {
                    continue;
                }

                world.EntityManager.CompleteAllTrackedJobs();

                TryDisableUpdateSystemGroup<InitializationSystemGroup>(world);
                TryDisableUpdateSystemGroup<SimulationSystemGroup>(world);
                TryDisableUpdateSystemGroup<PresentationSystemGroup>(world);
            }
        }

        private static void TryDisableUpdateSystemGroup<T>(World world)
            where T : ComponentSystemBase
        {
            var system = world.GetExistingSystemManaged<T>();
            if (system != null)
            {
                system.Enabled = false;
                system.Update();
            }
        }
    }
}
