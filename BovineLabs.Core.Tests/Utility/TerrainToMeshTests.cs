#if UNITY_TERRAIN
namespace BovineLabs.Core.Tests.Utility
{
    using BovineLabs.Core.Utility;
    using NUnit.Framework;
    using Unity.Burst;
    using Unity.Collections;
    using Unity.Jobs;
    using Unity.Mathematics;
    using UnityEngine;

    public class TerrainToMeshTests
    {
        private bool _previousBurst;

        [OneTimeSetUp]
        public void SetUp()
        {
            _previousBurst = BurstCompiler.Options.EnableBurstCompilation;
            BurstCompiler.Options.EnableBurstCompilation = true;
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            BurstCompiler.Options.EnableBurstCompilation = _previousBurst;
        }

        [TestCase(TerrainToMesh.Output.FullMesh, false)]
        [TestCase(TerrainToMesh.Output.GeometryOnly, true)]
        public void NativeAlgorithmPreservesScheduledGeometry(TerrainToMesh.Output output, bool allHoles)
        {
            const int resolution = 9;
            const int vertexCount = resolution * resolution;
            const int cellCount = (resolution - 1) * (resolution - 1);
            var heights = new float[resolution, resolution];
            var holes = new bool[resolution - 1, resolution - 1];
            var scale = new Vector3(0.25f, 250, 3.5f);
            var job = new TerrainToMesh.ComputeTerrainMeshJob
            {
                Width = resolution,
                Height = resolution,
                HeightmapScale = scale,
                GeometryOnly = output == TerrainToMesh.Output.GeometryOnly,
                Heightmap = new NativeArray<float>(vertexCount, Allocator.TempJob),
                Holes = new NativeArray<bool>(cellCount, Allocator.TempJob),
                Positions = new NativeArray<float3>(vertexCount, Allocator.TempJob),
                Uvs = new NativeArray<float2>(output == TerrainToMesh.Output.GeometryOnly ? 0 : vertexCount, Allocator.TempJob),
                Normals = new NativeArray<float3>(output == TerrainToMesh.Output.GeometryOnly ? 0 : vertexCount, Allocator.TempJob),
                Indices = new NativeArray<int>(cellCount * 6, Allocator.TempJob),
            };
            using var nativeProof = new NativeArray<int>(1, Allocator.TempJob);
            try
            {
                for (var i = 0; i < vertexCount; i++)
                {
                    var height = ((i * 37) % 1024) / 1024f;
                    heights[i / resolution, i % resolution] = height;
                    job.Heightmap[i] = height;
                }

                for (var i = 0; i < cellCount; i++)
                {
                    var present = !allHoles && (i % 7 != 0);
                    holes[i / (resolution - 1), i % (resolution - 1)] = present;
                    job.Holes[i] = present;
                }

                new ConversionProbeJob { TerrainJob = job, NativeProof = nativeProof }.Run();
                Assert.AreEqual(1, nativeProof[0], "The existing terrain algorithm must execute native Burst code.");
                using var scheduled = TerrainToMesh.ConvertAsync(resolution, resolution, scale, heights, holes, output: output);
                scheduled.WaitForCompletion();
                using var vertices = scheduled.GetVerts(Allocator.TempJob);
                using var triangles = scheduled.GetTris(Allocator.TempJob);
                for (var i = 0; i < vertexCount; i++)
                {
                    Assert.AreEqual(math.asuint(job.Positions[i]), math.asuint(vertices[i]));
                }

                for (var i = 0; i < cellCount; i++)
                {
                    if (!job.Holes[i])
                    {
                        for (var corner = 0; corner < 6; corner++)
                        {
                            Assert.AreEqual(0, job.Indices[(i * 6) + corner]);
                        }
                    }
                }

                var copied = 0;
                for (var i = 0; i < job.Indices.Length; i += 3)
                {
                    if (job.Indices[i] == 0 || job.Indices[i + 1] == 0 || job.Indices[i + 2] == 0)
                    {
                        continue;
                    }

                    Assert.AreEqual(job.Indices[i], triangles[copied++]);
                    Assert.AreEqual(job.Indices[i + 1], triangles[copied++]);
                    Assert.AreEqual(job.Indices[i + 2], triangles[copied++]);
                }

                if (copied == 0)
                {
                    Assert.AreEqual(3, triangles.Length);
                    Assert.AreEqual(0, triangles[0]);
                    Assert.AreEqual(0, triangles[1]);
                    Assert.AreEqual(0, triangles[2]);
                }
                else
                {
                    Assert.AreEqual(copied, triangles.Length);
                }
            }
            finally
            {
                job.DisposeArrays();
            }
        }

        [BurstCompile(CompileSynchronously = true, DisableSafetyChecks = true)]
        private struct ConversionProbeJob : IJob
        {
            public TerrainToMesh.ComputeTerrainMeshJob TerrainJob;
            public NativeArray<int> NativeProof;

            public void Execute()
            {
                var compiled = 1;
                MarkManaged(ref compiled);
                for (var i = 0; i < TerrainJob.Width * TerrainJob.Height; i++)
                {
                    TerrainJob.Execute(i);
                }

                NativeProof[0] = compiled;
            }

            [BurstDiscard]
            private static void MarkManaged(ref int compiled)
            {
                compiled = 0;
            }
        }
    }
}
#endif
