using UnityEngine;

/// <summary>
/// ロビーのボタンの上に「何をするボタンか」を、カメラのほうを向く文字で出す（2026/12/16・小野田さんの依頼）。
/// ボタンの色は、プレハブ（Prefabs/Gimmick/LobbyButton_〜）のマテリアルで付けている。
/// 説明は Documents/スクリプトの説明/Lobby/Gimmick/LobbyButtonSign.md
/// </summary>
public class LobbyButtonSign : MonoBehaviour
{
    [Header("文字")]
    [Tooltip("ボタンの上に出す文字（何をするボタンか）")]
    [SerializeField] private string label = "ボタン";

    [Tooltip("文字の色（ふつうはボタンと同じ色）")]
    [SerializeField] private Color labelColor = Color.white;

    [Tooltip("縁取りの色（ロビーの床が白いので、濃い色で囲んで浮かせる）")]
    [SerializeField] private Color outlineColor = new Color(0.08f, 0.1f, 0.16f);

    [Header("場所と大きさ")]
    [Tooltip("ボタンの真ん中から、文字の下の端までの高さ（m。世界の大きさ。ボタンを縮めても変わらない）")]
    [SerializeField] private float height = 0.9f;

    [Tooltip("文字の大きさ（世界の大きさ。ボタンを縮めても変わらない）")]
    [SerializeField] private float characterSize = 0.08f;

    [Tooltip("縁取りの太さ（文字の高さに対する割合）")]
    [SerializeField] private float outlineRatio = 0.09f;

    private OutlinedWorldText text;

    /// <summary>出している文字。</summary>
    public string Label => label;

    private void Start()
    {
        // ボタンの子にすると、ボタンの縮め方（0.7 倍など）で文字も縮むので、親を持たせずに作って毎フレーム追いかける
        text = OutlinedWorldText.Create(null, $"LobbyButtonSign ({name})", 64, characterSize, outlineRatio);
        text.Text = label;
        text.Color = labelColor;
        text.OutlineColor = outlineColor;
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
        if (text != null)
        {
            text.gameObject.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        Follow();
    }

    private void Follow()
    {
        if (text != null)
        {
            text.transform.position = transform.position + Vector3.up * height;
        }
    }

    private void OnDrawGizmosSelected()
    {
        // 文字が出る場所の目安（エディタで選んだときだけ）
        Gizmos.color = labelColor;
        Gizmos.DrawWireCube(transform.position + Vector3.up * (height + 0.15f), new Vector3(1.2f, 0.3f, 0.02f));
    }
}
