namespace BovineLabs.Core
{
    using Unity.Entities;

    [WorldSystemFilter(WorldSystemFilterFlags.BakingSystem)]
    [UpdateInGroup(typeof(TransformBakingSystemGroup), OrderFirst = true)]
    internal partial struct BLDebugBakingSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            BLDebugSystem.CreateLogger(state.World, state.SystemHandle);
        }
    }
}
