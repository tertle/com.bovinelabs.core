namespace BovineLabs.Core
{
    using BovineLabs.Core.ConfigVars;
    using BovineLabs.Core.Extensions;
    using BovineLabs.Core.Utility;
    using Unity.Burst;
    using Unity.Collections;
    using Unity.Entities;
    using Unity.Mathematics;

    [Configurable]
    [WorldSystemFilter(WorldSystemFilterFlags.Default | WorldSystemFilterFlags.ThinClientSimulation | WorldSystemFilterFlags.Editor)]
    [UpdateInGroup(typeof(InitializationSystemGroup), OrderFirst = true)]
    public partial class BLDebugSystem : SystemBase
    {
        private const int DefaultMinLength = 0;

        [ConfigVar("debug.loglevel.min-world-length", DefaultMinLength, "The min length of the world name, useful for alignment.")]
        private static readonly SharedStatic<int> MinWorldLength = SharedStatic<int>.GetOrCreate<BLDebugSystem>();

        internal static void CreateLogger(World world, SystemHandle systemHandle)
        {
            if (world.EntityManager.HasSingleton<BLLogger>())
            {
                return;
            }

            var worldName = world.Name.TrimEnd("World").TrimEnd();

            var maxLength = FixedString32Bytes.UTF8MaxLengthInBytes;
            var minLength = math.min(MinWorldLength.Data, maxLength);

            // Apply size limits
            worldName = worldName.Length > maxLength ? worldName[..maxLength] : worldName;
            worldName = worldName.PadRight(minLength);

            world.EntityManager.AddComponentData(systemHandle, new BLLogger { World = worldName });
        }

        protected override void OnCreate()
        {
            CreateLogger(World, SystemHandle);
        }

        protected override void OnUpdate()
        {
            var frameCount = UnityEngine.Time.frameCount;
            SystemAPI.GetSingletonRW<BLLogger>().ValueRW.Frame = frameCount;
            BLGlobalLogger.Frame.Data = frameCount;
        }
    }
}
