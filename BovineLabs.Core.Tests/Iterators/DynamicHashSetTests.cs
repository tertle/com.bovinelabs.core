namespace BovineLabs.Core.Tests.Iterators
{
    using System;
    using System.Collections.Generic;
    using BovineLabs.Core.Iterators;
    using BovineLabs.Testing;
    using NUnit.Framework;

    public class DynamicHashSetTests : ECSTestsFixture
    {
        private const int MinGrowth = 64;

        [Test]
        public void AddRemove()
        {
            const int count = 1024;

            var set = CreateSet();

            for (var i = 0; i < count; i++)
            {
                Assert.IsTrue(set.Add(i));
            }

            Assert.AreEqual(count, set.Count);

            for (var i = 0; i < count; i++)
            {
                Assert.IsTrue(set.Remove(i));
            }

            Assert.AreEqual(0, set.Count);
            Assert.IsTrue(set.IsEmpty);
        }

        [Test]
        public void EnumerationConsistency()
        {
            const int count = 100;
            var set = CreateSet();

            for (var i = 0; i < count; i++)
            {
                set.Add(i);
            }

            var found = new HashSet<int>();
            foreach (var value in set)
            {
                Assert.IsTrue(found.Add(value), $"Duplicate value {value} found during enumeration");
            }

            Assert.AreEqual(count, found.Count);
        }

        [Test]
        public unsafe void Flatten_RemovesHolesAndClearsFreeList()
        {
            const int count = 128;
            var set = CreateSet();

            for (var i = 0; i < count; i++)
            {
                set.Add(i);
            }

            for (var i = 0; i < count; i += 2)
            {
                Assert.IsTrue(set.Remove(i));
            }

            set.Flatten();

            var helper = set.Helper;
            Assert.AreEqual(-1, helper->FirstFreeIdx);
            Assert.AreEqual(helper->Count, helper->AllocatedIndex);

            for (var i = 1; i < count; i += 2)
            {
                Assert.IsTrue(set.Contains(i));
            }

            for (var i = 0; i < count; i += 2)
            {
                Assert.IsFalse(set.Contains(i));
            }
        }

#if ENABLE_UNITY_COLLECTIONS_CHECKS
        [Test]
        public void Remove_ReadOnlyBuffer_Throws()
        {
            var entity = Manager.CreateEntity(typeof(DynamicHashSetTestsBuffer));

            var rw = Manager.GetBuffer<DynamicHashSetTestsBuffer>(entity).InitializeHashSet<DynamicHashSetTestsBuffer, int>(0, MinGrowth);
            var setRw = rw.AsHashSet<DynamicHashSetTestsBuffer, int>();
            setRw.Add(1);
            Assert.IsTrue(setRw.Contains(1));

            var ro = Manager.GetBuffer<DynamicHashSetTestsBuffer>(entity, true);
            var setRo = ro.AsHashSet<DynamicHashSetTestsBuffer, int>();
            Assert.Throws<InvalidOperationException>(() => setRo.Remove(1));
        }
#endif

        private DynamicHashSet<int> CreateSet()
        {
            var entity = Manager.CreateEntity(typeof(DynamicHashSetTestsBuffer));
            return Manager
                .GetBuffer<DynamicHashSetTestsBuffer>(entity)
                .InitializeHashSet<DynamicHashSetTestsBuffer, int>(0, MinGrowth)
                .AsHashSet<DynamicHashSetTestsBuffer, int>();
        }
    }
}
