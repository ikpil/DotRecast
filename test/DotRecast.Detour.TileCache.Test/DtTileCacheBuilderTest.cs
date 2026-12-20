/*
Copyright (c) 2009-2010 Mikko Mononen memon@inside.org
recast4j copyright (c) 2015-2019 Piotr Piastucki piotr@jtilia.org
DotRecast Copyright (c) 2023-2024 Choi Ikpil ikpil@naver.com

This software is provided 'as-is', without any express or implied
warranty.  In no event will the authors be held liable for any damages
arising from the use of this software.
Permission is granted to anyone to use this software for any purpose,
including commercial applications, and to alter it and redistribute it
freely, subject to the following restrictions:
1. The origin of this software must not be misrepresented; you must not
 claim that you wrote the original software. If you use this software
 in a product, an acknowledgment in the product documentation would be
 appreciated but is not required.
2. Altered source versions must be plainly marked as such, and must not be
 misrepresented as being the original software.
3. This notice may not be removed or altered from any source distribution.
*/

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DotRecast.Detour.TileCache.Test;

public class DtTileCacheBuilderTest
{
    private const int NullIdx = DtTileCacheBuilder.DT_TILECACHE_NULL_IDX;

    [TestCase(6)]
    [TestCase(3)]
    public void TestRemoveVertex_OutOfOrderBoundaryFan_PreservesRimAreaAndAreaIds(int nvp)
    {
        var rim = new[] { (20, 10), (15, 0), (5, 0), (0, 10) };
        var slots = new[] { 2, 0, 3, 1 };
        var triOrder = new[] { 0, 1, 2 };
        const int areaId = 7;

        var mesh = CreateOpenBoundaryFan((10, 10), rim, slots, triOrder, areaId, nvp, capacity: 16);
        Assert.That(DtTileCacheBuilder.CanRemoveVertex(mesh, 0), Is.True);

        DtTileCacheBuilder.RemoveVertex(mesh, 0, 16);

        AssertBoundaryFanPreserved(mesh, rim.Length, expectedTwiceArea: 300, expectedAreaId: areaId);
    }

    [TestCase(6)]
    [TestCase(3)]
    public void TestRemoveVertex_OutOfOrderBoundaryFan_DoesNotOverrunTriangulate(int nvp)
    {
        // RemoveVertex removes matching polygons by swapping with the last polygon,
        // collecting edges in order (1, 2), (0, 3), (3, 1). Consuming edge 0 moves (3, 1)
        // into slot 0; corrupting its end vertex leaves a 2-vertex hole and throws
        // IndexOutOfRangeException inside Triangulate.
        var rim = new[] { (20, 10), (15, 0), (5, 0), (0, 10) };
        var slots = new[] { 0, 3, 1, 2 };
        var triOrder = new[] { 2, 1, 0 };
        const int areaId = 7;

        var mesh = CreateOpenBoundaryFan((10, 10), rim, slots, triOrder, areaId, nvp, capacity: 16);
        Assert.That(DtTileCacheBuilder.CanRemoveVertex(mesh, 0), Is.True);

        DtTileCacheBuilder.RemoveVertex(mesh, 0, 16);

        AssertBoundaryFanPreserved(mesh, rim.Length, expectedTwiceArea: 300, expectedAreaId: areaId);
    }

    private static DtTileCachePolyMesh CreateOpenBoundaryFan(
        (int X, int Z) v,
        (int X, int Z)[] rim,
        int[] slots,
        int[] triOrder,
        int areaId,
        int nvp,
        int capacity)
    {
        int n = rim.Length;
        var mesh = new DtTileCachePolyMesh(nvp)
        {
            verts = new int[(n + 1) * 3],
            nverts = n + 1,
            polys = Enumerable.Repeat(NullIdx, capacity * nvp * 2).ToArray(),
            areas = new int[capacity],
            flags = new int[capacity],
            npolys = triOrder.Length,
        };

        mesh.verts[0] = v.X;
        mesh.verts[2] = v.Z;
        for (int i = 0; i < n; i++)
        {
            mesh.verts[(1 + slots[i]) * 3] = rim[i].X;
            mesh.verts[(1 + slots[i]) * 3 + 2] = rim[i].Z;
        }

        for (int i = 0; i < triOrder.Length; i++)
        {
            int t = triOrder[i];
            int p = i * nvp * 2;
            mesh.polys[p] = 0;
            mesh.polys[p + 1] = 1 + slots[t];
            mesh.polys[p + 2] = 1 + slots[t + 1];
            mesh.areas[i] = areaId;
        }

        return mesh;
    }

    private static void AssertBoundaryFanPreserved(
        DtTileCachePolyMesh mesh,
        int expectedVerts,
        long expectedTwiceArea,
        int expectedAreaId)
    {
        Assert.That(mesh.nverts, Is.EqualTo(expectedVerts));
        Assert.That(mesh.npolys, Is.GreaterThan(0));

        var usedVerts = new HashSet<int>();
        long twiceArea = 0;

        for (int i = 0; i < mesh.npolys; i++)
        {
            Assert.That(mesh.areas[i], Is.EqualTo(expectedAreaId));

            int p = i * mesh.nvp * 2;
            var poly = new List<(int X, int Z)>();
            for (int j = 0; j < mesh.nvp && mesh.polys[p + j] != NullIdx; j++)
            {
                int vi = mesh.polys[p + j];
                usedVerts.Add(vi);
                poly.Add((mesh.verts[vi * 3], mesh.verts[vi * 3 + 2]));
            }

            Assert.That(poly.Count, Is.GreaterThanOrEqualTo(3));
            twiceArea += Math.Abs(Shoelace(poly));
        }

        Assert.That(usedVerts, Is.EquivalentTo(Enumerable.Range(0, expectedVerts)));
        Assert.That(twiceArea, Is.EqualTo(expectedTwiceArea));
    }

    private static long Shoelace(IReadOnlyList<(int X, int Z)> poly)
    {
        long sum = 0;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            sum += (long)poly[j].X * poly[i].Z - (long)poly[i].X * poly[j].Z;
        }

        return sum;
    }
}
