namespace BovineLabs.Core.Tests.Iterators
{
    using System;
    using BovineLabs.Core.Iterators;
    using BovineLabs.Core.Utility;
    using BovineLabs.Testing;
    using NUnit.Framework;
    using Unity.Collections.LowLevel.Unsafe;
    using Unity.Entities;
    using Unity.Mathematics;

    public class DynamicUntypedBufferTests : ECSTestsFixture
    {


        [Test]
        public void RemoveAt_CompactsAndPreservesOrder()
        {
            var entity = Manager.CreateEntity(typeof(DynamicUntypedBufferTestsBuffer));
            var buffer = Manager.GetBuffer<DynamicUntypedBufferTestsBuffer>(entity);

            var untyped = buffer.InitializeUntypedBuffer().AsUntypedBuffer();

            untyped.Add(7);
            untyped.Add(new float3(1, 2, 3));
            untyped.Add(new Large { TestValue0 = 11, TestValue1 = 22 });
            untyped.Add((short)9);

            untyped.RemoveAt(1);

            Assert.AreEqual(3, untyped.Length);
            Assert.AreEqual(7, untyped.ElementAtRO<int>(0));

            ref readonly var large = ref untyped.ElementAtRO<Large>(1);
            Assert.AreEqual(11UL, large.TestValue0);
            Assert.AreEqual(22UL, large.TestValue1);

            Assert.AreEqual((short)9, untyped.ElementAtRO<short>(2));
        }

        [Test]
        public unsafe void LargeValuePointer_IsAligned_WhenMixedTypesAndAfterRemoveAt()
        {
            var entity = Manager.CreateEntity(typeof(DynamicUntypedBufferTestsBuffer));
            var buffer = Manager.GetBuffer<DynamicUntypedBufferTestsBuffer>(entity);

            var untyped = buffer.InitializeUntypedBuffer().AsUntypedBuffer();

            untyped.Add(new float3(1, 2, 3));
            untyped.Add(new Large { TestValue0 = 10, TestValue1 = 20 });

            var align = UnsafeUtility.AlignOf<Large>();
            var helper = untyped.Helper;
            Assert.AreEqual(0u, ((ulong)(helper->Data + helper->Offsets[1])) % (ulong)align);

            untyped.RemoveAt(0);

            helper = untyped.Helper;
            Assert.AreEqual(0u, ((ulong)(helper->Data + helper->Offsets[0])) % (ulong)align);
        }

#if ENABLE_UNITY_COLLECTIONS_CHECKS || UNITY_DOTS_DEBUG
        [Test]
        public void ElementAt_WhenTypeDoesNotMatch_Throws()
        {
            var entity = Manager.CreateEntity(typeof(DynamicUntypedBufferTestsBuffer));
            var buffer = Manager.GetBuffer<DynamicUntypedBufferTestsBuffer>(entity);

            var untyped = buffer.InitializeUntypedBuffer().AsUntypedBuffer();

            untyped.Add(1);

            Assert.Throws<InvalidOperationException>(() =>
            {
                _ = untyped.ElementAtRO<short>(0);
            });
        }
#endif

        public struct Large
        {
            public ulong TestValue0;
            public ulong TestValue1;
        }
    }
}
