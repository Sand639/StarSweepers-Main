using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// **列車に当たった爆弾が、その場ですぐ爆発するかの自動テスト。**（2026/12/15・小野田さんの依頼）
///
/// 通信なしで、列車（<see cref="SpaceJunkTrain"/>）1本と、線路の上に爆弾と普通の箱を置いて確かめる。
/// ・爆弾（火はついていない）は、列車が通ると消える（＝爆発した）
/// ・普通の箱は消えずに弾き飛ばされる（今までどおり）
///
/// `Window > General > Test Runner` の EditMode から実行できる。
/// </summary>
public class SpaceJunkTrainBombTests
{
    [UnityTest]
    public IEnumerator Bomb_ExplodesWhenTrainHits()
    {
        yield return new EnterPlayMode();

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(20f, 1f, 20f);

        // 列車：置いた場所が線路の真ん中。奥（+Z）から手前へ走る。見た目（Body）は当たり判定の無い空の物
        GameObject trainRoot = new GameObject("TestTrain");
        trainRoot.transform.position = new Vector3(0f, 1.25f, 0f);
        new GameObject("Body").transform.SetParent(trainRoot.transform, false);
        trainRoot.AddComponent<SpaceJunkTrain>();

        // 線路の上の爆弾（火はついていない）と、その少し手前の普通の箱
        GameObject bomb = MakeBox(new Vector3(0f, 0.5f, 0f));
        ExplosiveObject explosive = bomb.AddComponent<ExplosiveObject>();
        typeof(ExplosiveObject)
            .GetField("blinkRenderers", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(explosive, new Renderer[0]);
        HookableObject bombItem = bomb.GetComponent<HookableObject>();

        Vector3 boxStart = new Vector3(0f, 0.5f, -15f);
        GameObject box = MakeBox(boxStart);
        HookableObject boxItem = box.GetComponent<HookableObject>();

        try
        {
            Assert.That(explosive.FuseLit, Is.False, "テストの前提：爆弾に火がついていない");

            // 列車は 45m/s で、線路の端（45m 先）から走ってくる。真ん中まで約1秒、箱まで約1.3秒
            float until = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < until && Time.timeSinceLevelLoad < 2.5f)
            {
                yield return null;
            }

            Debug.Log($"[SpaceJunkTrainBombTests] 爆弾が消えた={bombItem.IsVanished} 箱が消えた={boxItem.IsVanished} 箱の位置={box.transform.position}");
            Assert.That(bombItem.IsVanished, Is.True, "列車に当たった爆弾が爆発していない");
            Assert.That(boxItem.IsVanished, Is.False, "普通の箱まで消えた");
            Assert.That(Vector3.Distance(box.transform.position, boxStart), Is.GreaterThan(1f),
                "普通の箱が弾き飛ばされていない");
        }
        finally
        {
            Object.Destroy(trainRoot);
            Object.Destroy(bomb);
            Object.Destroy(box);
            Object.Destroy(ground);
        }

        yield return new ExitPlayMode();
    }

    private static GameObject MakeBox(Vector3 position)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.transform.position = position;
        box.AddComponent<Rigidbody>();
        box.AddComponent<HookableObject>();
        return box;
    }
}
