using NUnit.Framework;
using Unity.Collections;
using UnityEngine;

/// <summary>
/// How far from the edges of the floor the basket is kept, in particular in corners.
/// </summary>
public class FloorEdgeTests
{
    static readonly Vector2[] s_Square = { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) };

    static Vector2 Pull(Vector2[] polygon, Vector2 point, Vector2 center)
    {
        using var boundary = new NativeArray<Vector2>(polygon, Allocator.Temp);
        return FloorBasketFollower.PullInside(boundary, point, center, 0.15f, out _);
    }

    [Test]
    public void AlongASide_ThePointStopsTheInsetAway()
    {
        var point = Pull(s_Square, new Vector2(1f, 0f), Vector2.zero);
        Assert.AreEqual(0.85f, point.x, 0.002f);
        Assert.AreEqual(0f, point.y, 0.002f);
    }

    [Test]
    public void InACorner_BothSidesAreTheInsetAway()
    {
        // Straight for the middle it would stop at 0.894, only 0.106 from either side.
        var point = Pull(s_Square, new Vector2(1f, 1f), Vector2.zero);
        Assert.AreEqual(0.85f, point.x, 0.002f);
        Assert.AreEqual(0.85f, point.y, 0.002f);
    }

    [Test]
    public void InsideButNearASide_ThePointIsMovedAwayFromIt()
    {
        var point = Pull(s_Square, new Vector2(0.95f, 0.4f), Vector2.zero);
        Assert.AreEqual(0.85f, point.x, 0.002f);
        Assert.AreEqual(0.4f, point.y, 0.002f);
    }

    [Test]
    public void FarInside_ThePointIsKept()
    {
        Assert.AreEqual(new Vector2(0.5f, -0.6f), Pull(s_Square, new Vector2(0.5f, -0.6f), Vector2.zero));
    }

    [Test]
    public void FarOutside_ThePointComesToTheNearestSide()
    {
        var point = Pull(s_Square, new Vector2(10f, 0.4f), Vector2.zero);
        Assert.AreEqual(0.85f, point.x, 0.002f);
        Assert.AreEqual(0.4f, point.y, 0.002f);
    }

    [Test]
    public void OnANarrowPlane_ThePointStaysInside_AndTheRoomIsHalfItsWidth()
    {
        var narrow = new[] { new Vector2(-1f, -0.07f), new Vector2(1f, -0.07f), new Vector2(1f, 0.07f), new Vector2(-1f, 0.07f) };
        using var boundary = new NativeArray<Vector2>(narrow, Allocator.Temp);
        var point = FloorBasketFollower.PullInside(boundary, new Vector2(0.2f, 0.5f), Vector2.zero, 0.15f, out float room);
        Assert.AreEqual(0.07f, room, 0.02f);
        Assert.AreEqual(0.2f, point.x, 0.002f);
        Assert.Less(Mathf.Abs(point.y), 0.04f);
    }

    [Test]
    public void APointMovedOnce_StaysThereTheNextTime([Values(0.1f, 0.2f, 0.35f, 1f)] float halfWidth, [Values(0f, 35f, 100f, 250f)] float angle)
    {
        // A five-sided plane that is not regular, from far too small for the basket to large.
        var polygon = new[] { new Vector2(-1f, -0.8f), new Vector2(0.7f, -1f), new Vector2(1f, 0.1f), new Vector2(0.2f, 1f), new Vector2(-0.9f, 0.5f) };
        for (int i = 0; i < polygon.Length; i++)
            polygon[i] *= halfWidth;

        var far = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * 10f;
        var once = Pull(polygon, far, Vector2.zero);
        Assert.Less((Pull(polygon, once, Vector2.zero) - once).magnitude, 0.005f);
    }

    [Test]
    public void InASharpCorner_EverySideIsTheInsetAway()
    {
        // A corner of 37 degrees at the right.
        var triangle = new[] { new Vector2(-1f, -1f), new Vector2(2f, 0f), new Vector2(-1f, 1f) };
        var point = Pull(triangle, new Vector2(2f, 0f), Vector2.zero);

        // On the axis, where the distance to both sides is the inset: 0.15 / sin(18.43 degrees) from the tip.
        Assert.AreEqual(2f - 0.15f / Mathf.Sin(Mathf.Atan(1f / 3f)), point.x, 0.02f);
        Assert.AreEqual(0f, point.y, 0.02f);
    }

    [Test]
    public void OnAPlaneTooSmall_ThePointStaysInside()
    {
        var small = new[] { new Vector2(-0.1f, -0.1f), new Vector2(0.1f, -0.1f), new Vector2(0.1f, 0.1f), new Vector2(-0.1f, 0.1f) };
        var point = Pull(small, new Vector2(0.1f, 0.1f), Vector2.zero);
        Assert.Less(Mathf.Abs(point.x), 0.1f);
        Assert.Less(Mathf.Abs(point.y), 0.1f);
    }
}
