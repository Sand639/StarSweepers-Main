using UnityEngine;

/// <summary>
/// ロビーのボタンの横の床に「何をするボタンか」の文字を貼る（2026/12/16・小野田さんの依頼。12/18 に床に貼る形にした）。
/// 自分のプレイヤーがボタンに近づいたとき（初期値は床の 1.5 マス＝4.5m 以内）だけ、ふわっと出る。
/// ボタンの色は、プレハブ（Prefabs/Gimmick/LobbyButton_〜）のマテリアルで付けている。
/// 説明は Documents/スクリプトの説明/Lobby/Gimmick/LobbyButtonSign.md
/// </summary>
public class LobbyButtonSign : MonoBehaviour
{
    [Header("文字")]
    [Tooltip("床に貼る文字（何をするボタンか）")]
    [SerializeField] private string label = "ボタン";

    [Tooltip("文字の色（ふつうはボタンと同じ色）")]
    [SerializeField] private Color labelColor = Color.white;

    [Tooltip("縁取りの色（ロビーの床が白いので、濃い色で囲んで浮かせる）")]
    [SerializeField] private Color outlineColor = new Color(0.08f, 0.1f, 0.16f);

    [Header("場所と大きさ")]
    [Tooltip("ボタンの真ん中から、文字の真ん中までの横の距離（m。世界の大きさ）")]
    [SerializeField] private float floorOffset = 2.8f;

    [Tooltip("文字を置く向き。(0,0,0) なら、ロビーの真ん中（X=0）の側へ自動で置く")]
    [SerializeField] private Vector3 floorDirection = Vector3.zero;

    [Tooltip("床から文字を浮かせる高さ（m。床とちらつかないための少しの隙間）")]
    [SerializeField] private float floorLift = 0.02f;

    [Tooltip("文字の大きさ（世界の大きさ。ボタンを縮めても変わらない）")]
    [SerializeField] private float characterSize = 0.08f;

    [Tooltip("縁取りの太さ（文字の高さに対する割合）")]
    [SerializeField] private float outlineRatio = 0.09f;

    [Header("出るとき")]
    [Tooltip("自分のプレイヤーがボタンからこの距離（m。横の距離）まで近づくと文字が出る。ロビーの床は1マス3mなので、4.5 で1.5マス")]
    [SerializeField] private float showDistance = 4.5f;

    [Tooltip("出る・消えるのにかかる時間（秒）")]
    [SerializeField] private float fadeTime = 0.15f;

    private OutlinedWorldText text;
    private float floorY;
    private float alpha;

    /// <summary>出している文字。</summary>
    public string Label => label;

    /// <summary>自分のプレイヤーが近くにいて、文字を出そうとしているか。</summary>
    public bool IsShowing { get; private set; }

    private void Start()
    {
        // ボタンの子にすると、ボタンの縮め方（0.7 倍など）で文字も縮むので、親を持たせずに作って毎フレーム追いかける
        text = OutlinedWorldText.Create(null, $"LobbyButtonSign ({name})", 64, characterSize, outlineRatio, TextAnchor.MiddleCenter);
        text.FaceCamera = false;
        text.Text = label;
        text.Color = labelColor;
        text.OutlineColor = outlineColor;
        alpha = 0f;
        text.Alpha = 0f;
        floorY = FindFloorY();
        Follow();
    }

    private void OnDestroy()
    {
        if (text != null)
        {
            Destroy(text.gameObject);
        }
    }

    private void OnEnable()
    {
        if (text != null)
        {
            text.gameObject.SetActive(true);
        }
    }

    private void OnDisable()
    {
        IsShowing = false;
        alpha = 0f;
        if (text != null)
        {
            text.Alpha = 0f;
            text.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        IsShowing = IsLocalPlayerNearby();
        float step = fadeTime > 0f ? Time.deltaTime / fadeTime : 1f;
        alpha = Mathf.MoveTowards(alpha, IsShowing ? 1f : 0f, step);
        if (text != null)
        {
            text.Alpha = alpha;
        }
    }

    private void LateUpdate()
    {
        Follow();
    }

    /// <summary>このPCで操作しているプレイヤーの誰かが、ボタンから Show Distance 以内（横の距離）にいるか。</summary>
    private bool IsLocalPlayerNearby()
    {
        float range = Mathf.Max(0f, showDistance);
        Vector3 center = transform.position;
        foreach (SweeperNetPlayer player in SweeperNetPlayer.All)
        {
            if (player == null || !player.IsSpawned || !player.IsOwner)
            {
                continue;
            }

            Vector3 delta = player.transform.position - center;
            delta.y = 0f;
            if (delta.sqrMagnitude <= range * range)
            {
                return true;
            }
        }

        return false;
    }

    private void Follow()
    {
        if (text == null)
        {
            return;
        }

        text.transform.position = FloorPoint();

        // 床に寝かせる。文字の上がカメラの奥へ向くように、カメラの左右の向きにだけ合わせる
        Camera view = Camera.main;
        float yaw = view != null ? view.transform.eulerAngles.y : 0f;
        text.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
    }

    /// <summary>文字の真ん中を置く場所（床の上）。</summary>
    private Vector3 FloorPoint()
    {
        Vector3 point = transform.position + SideDirection() * floorOffset;
        point.y = floorY + floorLift;
        return point;
    }

    /// <summary>文字を置く向き（横向き・長さ1）。</summary>
    private Vector3 SideDirection()
    {
        Vector3 direction = floorDirection;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f)
        {
            return direction.normalized;
        }

        // 自動：ロビーの真ん中（X=0）の側。真ん中にあるボタンは右（+X）
        return transform.position.x > 0.01f ? Vector3.left : Vector3.right;
    }

    /// <summary>床の高さ。ボタンの見た目の下の端を床とみなす（ボタンは床に置いてあるため）。</summary>
    private float FindFloorY()
    {
        float bottom = float.MaxValue;
        foreach (Renderer target in GetComponentsInChildren<Renderer>())
        {
            if (target.enabled)
            {
                bottom = Mathf.Min(bottom, target.bounds.min.y);
            }
        }

        // 見た目が無ければ、ボタンの位置の高さにしておく
        return bottom == float.MaxValue ? transform.position.y : bottom;
    }

    private void OnDrawGizmosSelected()
    {
        // 文字が出る場所と、出る距離の目安（エディタで選んだときだけ）
        Gizmos.color = labelColor;
        Vector3 point = transform.position + SideDirection() * floorOffset;
        point.y = (Application.isPlaying ? floorY : FindFloorY()) + floorLift;
        Gizmos.DrawWireCube(point, new Vector3(2.6f, 0.02f, 0.8f));
        Gizmos.DrawWireSphere(transform.position, Mathf.Max(0f, showDistance));
    }
}
