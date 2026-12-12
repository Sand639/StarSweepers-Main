using UnityEngine;

/// <summary>
/// **このステージでは、デブリ（物資）がバリアに当たらず、そのまま場外へ落ちる**ようにする目印。（2026/12/12・大槻さん「デブリはバリアに当たらないようにして、そのままステージ外に落ちるようにして」。ベルトコンベアマップ）
///
/// ステージのシーンに1つ置くだけでよい（値は無い）。同じシーンのバリア（<see cref="StageBarrier"/>）が再生の始めに見つけて、
/// 物資とバリアの壁が当たらないようにする。プレイヤーは今までどおりバリアで止まる（速くぶつかれば砕けて落ちるのも同じ）。
/// 物資はバリアに触れても波紋を出さず、砕きもしない。落ちた物資は、ふつうに落ちたときと同じく消える。
/// 置いていないステージは今までどおり（物資もバリアで止まる）。
/// </summary>
public class DebrisPassesBarrier : MonoBehaviour
{
    /// <summary>そのシーンにこの目印が置いてあるか。</summary>
    public static bool IsIn(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (DebrisPassesBarrier marker in FindObjectsByType<DebrisPassesBarrier>(FindObjectsSortMode.None))
        {
            if (marker.gameObject.scene == scene)
            {
                return true;
            }
        }

        return false;
    }
}
