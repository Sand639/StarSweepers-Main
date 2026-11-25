using UnityEngine;

/// <summary>
/// ゴールの見た目と判定範囲をまとめた親を、全員で同期した時計に合わせて道すじの上で動かす。
/// </summary>
[DefaultExecutionOrder(10001)]
public class SpaceJunkGoalConveyorMover : MonoBehaviour
{
    [Tooltip("周回する点と速さを持つ道すじ")]
    [SerializeField] private SpaceJunkGoalConveyorRoute route;

    [Tooltip("動かすゴール全体。空ならこのゴールの親を使う")]
    [SerializeField] private Transform movingRoot;

    [Tooltip("道すじのどこから始めるか。東西のゴールは 0 と 0.5 にすると反対側から始まる")]
    [Range(0f, 1f)]
    [SerializeField] private float startProgress;

    private Vector3 homePosition;
    private bool homePositionCaptured;

    /// <summary>ゴールが動き出す前の位置。スポーン地点を固定するために使う。</summary>
    public Vector3 HomePosition => homePositionCaptured
        ? homePosition
        : movingRoot != null ? movingRoot.position : transform.position;

    private void Awake()
    {
        if (movingRoot == null)
        {
            movingRoot = transform.parent != null ? transform.parent : transform;
        }

        homePosition = movingRoot.position;
        homePositionCaptured = true;
    }

    private void LateUpdate()
    {
        if (route == null || route.TotalLength <= 0f || route.Speed <= 0f)
        {
            return;
        }

        SpaceJunkRound round = SpaceJunkRound.Current;
        float elapsed;
        if (round != null)
        {
            // ラウンド開始前とゴール着地の演出中は、ゴールを元の位置に置いておく
            if (!SpaceJunkRound.PlayAllowed)
            {
                movingRoot.position = homePosition;
                return;
            }

            // PlayStartServerTime は全員に届くため、開始位置と動きが参加者間でずれない
            double start = round.PlayStartServerTime;
            elapsed = start > 0d ? Mathf.Max(0f, (float)(round.ServerNow - start)) : Time.timeSinceLevelLoad;
        }
        else
        {
            elapsed = Time.timeSinceLevelLoad;
        }

        float progress = startProgress + elapsed * route.Speed / route.TotalLength;
        if (route.TryGetPosition(progress, out Vector3 position))
        {
            movingRoot.position = position;
        }
    }
}
