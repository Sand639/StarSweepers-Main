using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>ベルトの流れの線 <see cref="ConveyorArrowPath"/> と、矢印を流す <see cref="ConveyorArrowFlow"/> を確かめる。</summary>
public class ConveyorArrowFlowTests
{
    private readonly List<GameObject> created = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created)
        {
            if (go != null) Object.DestroyImmediate(go);
        }
        created.Clear();
    }

    [Test]
    public void Arc_SouthToWestTurnsClockwiseAndHeadsWestFirst()
    {
        var arc = ConveyorArrowPath.Segment.Arc(Vector3.zero, Vector3.back, Vector3.left, 2f);
        Assert.That(arc.SweepDegrees, Is.EqualTo(90f).Within(0.01f));
        Assert.That(arc.Length, Is.EqualTo(Mathf.PI).Within(0.001f));
        AssertVector(arc.TangentAt(0f), Vector3.left);
        AssertVector(arc.TangentAt(arc.Length), Vector3.forward);
        AssertVector(arc.PointAt(arc.Length * 0.5f), new Vector3(-1f, 0f, -1f).normalized * 2f);
    }

    [Test]
    public void Link_SquareIsOneClosedLoop()
    {
        var segments = new List<ConveyorArrowPath.Segment>
        {
            // 順番をばらばらにしても、つながる順に並ぶ
            ConveyorArrowPath.Segment.Line(new Vector3(4, 0, 4), new Vector3(4, 0, 0)),
            ConveyorArrowPath.Segment.Line(new Vector3(0, 0, 0), new Vector3(0, 0, 4)),
            ConveyorArrowPath.Segment.Line(new Vector3(4, 0, 0), new Vector3(0, 0, 0)),
            ConveyorArrowPath.Segment.Line(new Vector3(0, 0, 4), new Vector3(4, 0, 4)),
        };
        List<ConveyorArrowPath> paths = ConveyorArrowPath.Link(segments, 0.5f);
        Assert.That(paths.Count, Is.EqualTo(1));
        Assert.That(paths[0].Closed, Is.True);
        Assert.That(paths[0].Length, Is.EqualTo(16f).Within(0.001f));
    }

    [Test]
    public void Link_SeparateLinesStaySeparate()
    {
        var segments = new List<ConveyorArrowPath.Segment>
        {
            ConveyorArrowPath.Segment.Line(new Vector3(0, 0, 0), new Vector3(3, 0, 0)),
            ConveyorArrowPath.Segment.Line(new Vector3(3, 0, 2.5f), new Vector3(6, 0, 2.5f)),
        };
        List<ConveyorArrowPath> paths = ConveyorArrowPath.Link(segments, 0.75f);
        Assert.That(paths.Count, Is.EqualTo(2));
        Assert.That(paths[0].Closed, Is.False);
    }

    [Test]
    public void Evaluate_FindsPointOnSecondSegment()
    {
        var segments = new List<ConveyorArrowPath.Segment>
        {
            ConveyorArrowPath.Segment.Line(new Vector3(0, 0, 0), new Vector3(3, 0, 0)),
            ConveyorArrowPath.Segment.Line(new Vector3(3, 0, 0), new Vector3(3, 0, 3)),
        };
        ConveyorArrowPath path = ConveyorArrowPath.Link(segments, 0.1f)[0];
        path.Evaluate(4f, out Vector3 position, out Vector3 tangent, out int index);
        Assert.That(index, Is.EqualTo(1));
        AssertVector(position, new Vector3(3, 0, 1));
        AssertVector(tangent, Vector3.forward);
    }

    [Test]
    public void Build_JoinsBeltCornerBeltIntoOneLineAndMovesArrows()
    {
        // 角は原点・向き 0・右曲がり（南から入って西へ進み、北へ出る）。線の半径はベルトの真ん中の線の 1.5m
        AddBelt(new Vector3(1.5f, 0f, -1.5f), Quaternion.Euler(0f, -90f, 0f)); // 西へ流れて、角の南の口に入る
        AddBelt(new Vector3(-1.5f, 0f, 1.5f), Quaternion.identity);             // 角の西の口から北へ流れる
        var corner = new GameObject("Corner");
        created.Add(corner);
        corner.AddComponent<SpaceJunkConveyorCorner>();

        var flowObject = new GameObject("Arrows");
        created.Add(flowObject);
        var flow = flowObject.AddComponent<ConveyorArrowFlow>();
        flow.Build();

        Assert.That(flow.LaneCount, Is.EqualTo(1));
        ConveyorArrowPath path = null;
        foreach (ConveyorArrowPath p in flow.Paths) path = p;
        Assert.That(path.Closed, Is.False);
        Assert.That(path.Segments.Count, Is.EqualTo(3));
        Assert.That(path.Segments[1].IsArc, Is.True);
        Assert.That(path.Segments[1].Radius, Is.EqualTo(1.5f).Within(0.01f));
        Assert.That(path.Length, Is.EqualTo(6f + Mathf.PI * 0.75f).Within(0.01f));
        Assert.That(flow.ArrowCount, Is.EqualTo(3));

        // 最初の矢印は、最初のベルトの上で西へ進む（ベルトの速さは 4m/秒）
        Transform first = flowObject.transform.GetChild(0);
        float before = first.position.x;
        flow.Step(0.25f);
        Assert.That(first.position.x, Is.EqualTo(before - 1f).Within(0.01f));
        AssertVector(first.forward, Vector3.left);
    }

    private void AddBelt(Vector3 position, Quaternion rotation)
    {
        var go = new GameObject("Belt");
        created.Add(go);
        go.transform.SetPositionAndRotation(position, rotation);
        go.AddComponent<SpaceJunkConveyor>();
        var box = go.GetComponent<BoxCollider>();
        box.size = new Vector3(2.5f, 0.19f, 3f);
        box.center = new Vector3(0f, -0.095f, 0f);
    }

    private static void AssertVector(Vector3 actual, Vector3 expected)
    {
        Assert.That(Vector3.Distance(actual, expected), Is.LessThan(0.01f), $"{actual} と {expected} が違う");
    }
}
