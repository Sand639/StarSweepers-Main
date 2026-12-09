using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>ベルトの模様を流す <see cref="ConveyorBeltScroll"/> の、ずれ方と面の探し方を確かめる。</summary>
public class ConveyorBeltScrollTests
{
    private GameObject root;
    private Material belt;
    private Material rail;

    [TearDown]
    public void TearDown()
    {
        if (root != null) Object.DestroyImmediate(root);
        if (belt != null) Object.DestroyImmediate(belt);
        if (rail != null) Object.DestroyImmediate(rail);
    }

    [Test]
    public void NextOffset_PositiveSpeedMovesBackwardByDistanceOverRepeat()
    {
        // 4m/s・模様1回が3m・0.3秒 → 1.2m 進む ＝ 0.4 回分。ずれは 0.5 から 0.1 へ減る
        float next = ConveyorBeltScroll.NextOffset(0.5f, 4f, 3f, 0.3f);
        Assert.That(next, Is.EqualTo(0.1f).Within(0.0001f));
    }

    [Test]
    public void NextOffset_WrapsIntoZeroToOne()
    {
        float forward = ConveyorBeltScroll.NextOffset(0.1f, 4f, 3f, 0.3f);
        Assert.That(forward, Is.EqualTo(0.7f).Within(0.0001f), "0 を下回ったら 1 側へ回り込む");

        float backward = ConveyorBeltScroll.NextOffset(0.9f, -4f, 3f, 0.3f);
        Assert.That(backward, Is.EqualTo(0.3f).Within(0.0001f), "マイナスの速さは逆へ流れ、1 を超えたら 0 側へ回り込む");
    }

    [Test]
    public void NextOffset_ZeroRepeatLengthDoesNotMove()
    {
        Assert.That(ConveyorBeltScroll.NextOffset(0.25f, 4f, 0f, 1f), Is.EqualTo(0.25f));
    }

    [Test]
    public void FindsOnlyBeltMaterialSlotsInChildren()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        belt = new Material(shader) { name = "TestBelt" };
        rail = new Material(shader) { name = "TestRail" };

        root = new GameObject("ConveyorModelsTest");
        for (int i = 0; i < 2; i++)
        {
            GameObject model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            model.transform.SetParent(root.transform, false);
            model.GetComponent<Renderer>().sharedMaterials = new[] { rail, belt };
        }

        ConveyorBeltScroll scroll = root.AddComponent<ConveyorBeltScroll>();
        SerializedObject so = new SerializedObject(scroll);
        so.FindProperty("beltMaterial").objectReferenceValue = belt;
        so.ApplyModifiedPropertiesWithoutUndo();

        scroll.RefreshSlots(); // テスト（再生していない）では Awake が呼ばれないので、直接呼ぶ
        Assert.That(scroll.SlotCount, Is.EqualTo(2), "子のモデル2つの、ベルトの面だけ（枠の面は数えない）");
    }
}
