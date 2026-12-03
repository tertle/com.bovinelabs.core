namespace BovineLabs.Core.Tests
{
    using BovineLabs.Testing;
    using NUnit.Framework;
    using Unity.Collections;
    using Unity.Entities;

    public class BLDebugSystemTests : ECSTestsFixture
    {
        [Test]
        public void ClearingBakedEntities_PreservesTheBakingSystemLogger()
        {
            var world = CreateWorld("Baking Logger", WorldFlags.Conversion);
            var manager = world.EntityManager;
            var system = world.CreateSystem<BLDebugBakingSystem>();
            manager.CreateEntity();

            manager.DestroyEntity(manager.UniversalQuery);

            Assert.IsTrue(manager.UniversalQuery.IsEmptyIgnoreFilter);
            Assert.IsTrue(manager.HasComponent<BLLogger>(system));
        }

        [Test]
        public void DestroyAllSystems_TransfersOnlyTheIndependentLogger()
        {
            var editor = CreateWorld("Editor Logger", WorldFlags.Editor);
            var play = CreateWorld("Play Logger", WorldFlags.Game);
            var manager = editor.EntityManager;
            editor.CreateSystemManaged<BLDebugSystem>();
            using var source = new EntityQueryBuilder(Allocator.Temp).WithAll<BLLogger>().WithOptions(EntityQueryOptions.IncludeSystems).Build(manager);
            var logger = source.GetSingletonEntity();
            var otherLogger = manager.CreateEntity(typeof(BLLogger));
            manager.SetComponentData(otherLogger, new BLLogger { Frame = 17 });

            editor.DestroyAllSystemsAndLogException(out var loggedException);
            Assert.IsFalse(loggedException);
            Assert.IsFalse(manager.Exists(logger));
            play.EntityManager.MoveEntitiesFrom(manager);

            using var target = new EntityQueryBuilder(Allocator.Temp).WithAll<BLLogger>().WithOptions(EntityQueryOptions.IncludeSystems)
                .Build(play.EntityManager);
            Assert.AreEqual(17, target.GetSingleton<BLLogger>().Frame);
        }
    }
}
