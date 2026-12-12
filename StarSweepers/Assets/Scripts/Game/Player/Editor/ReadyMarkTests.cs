using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// 検証用ロビーの準備OKの印（緑の √）のテスト。2026/12/12
/// 準備OKのあとで名前を変えると、√ が名前に置き換わっていた（印が体の子にあり、名前を配る処理に書き換えられていた）。
/// </summary>
public class ReadyMarkTests
{
    [UnityTest]
    public IEnumerator ReadyMark_StaysCheckMark_WhenNameChanges()
    {
        yield return new EnterPlayMode();
        yield return CheckMarkAfterRename();
        yield return new ExitPlayMode();
    }

    // EnterPlayMode より前に作った物は再生の切り替えで消えるので、中身は別の関数に分ける
    private static IEnumerator CheckMarkAfterRename()
    {
        GameObject body = new GameObject("ReadyMarkTestBody");
        body.transform.localScale = Vector3.one * 1.1f;
        body.transform.position = new Vector3(2f, 0f, 3f);
        SweeperPlayer player = body.AddComponent<SweeperPlayer>();
        player.SetProfile("Before", 0);

        SweeperNameTag mark = LobbyTestDeparture.CreateReadyMark();
        try
        {
            LobbyTestDeparture.FollowPlayer(mark, body.transform, hidden: false);
            player.SetProfile("After", 0);
            yield return null;

            Assert.That(mark.GetComponentInChildren<TextMesh>().text, Is.EqualTo("√"), "名前を変えても √ のまま");
            Assert.That(Vector3.Distance(mark.transform.position, new Vector3(2f, 0.65f * 1.1f, 3f)), Is.LessThan(1e-4f),
                "頭の上（体の子だったときと同じ場所）");
            Assert.That(Vector3.Distance(mark.transform.localScale, Vector3.one * 1.1f), Is.LessThan(1e-4f), "体と同じ大きさ");

            LobbyTestDeparture.FollowPlayer(mark, body.transform, hidden: true);
            Assert.That(mark.gameObject.activeSelf, Is.False, "体を隠している間は印も隠す");
        }
        finally
        {
            Object.Destroy(mark.gameObject);
            Object.Destroy(body);
        }
        yield return null;
    }
}
