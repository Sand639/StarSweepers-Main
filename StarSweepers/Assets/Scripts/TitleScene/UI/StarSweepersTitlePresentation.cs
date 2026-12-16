using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>シーンに置いたロボットとノートのキーホルダーを動かす。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TitleScreen))]
public sealed class StarSweepersTitlePresentation : MonoBehaviour
{
    [SerializeField] private RectTransform robotGroup;
    [SerializeField] private RectTransform[] floatingRobots;
    [SerializeField] private Button[] keychainButtons;

    private Vector2[] robotHomes;
    private Quaternion[] keychainRestRotations;
    private float swingTime;
    private float swingStrength;
    private UniversalAdditionalCameraData titleCamera;
    private const int UiRendererIndex = 1;
    private const float SwingDamping = 2.9f;
    private const float SwingStopAmplitude = 0.05f;

    private void Awake()
    {
        // 背景とロボットは Canvas に描くため、3D の描画と画面のコピーは要らない。
        Camera camera = Camera.main;
        if (camera != null && camera.gameObject.scene == gameObject.scene)
        {
            camera.cullingMask = 0;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            if (camera.TryGetComponent(out titleCamera))
            {
                titleCamera.renderShadows = false;
                titleCamera.requiresDepthOption = CameraOverrideOption.Off;
                titleCamera.requiresColorOption = CameraOverrideOption.Off;
                SetTitleRenderer(null, GraphicsSettings.currentRenderPipeline);
                RenderPipelineManager.activeRenderPipelineAssetChanged += SetTitleRenderer;
            }
        }

        // 毎フレーム動くロボットから、背景やメニューの描画のまとめ直しを分ける。
        if (!robotGroup.TryGetComponent<Canvas>(out _))
        {
            robotGroup.gameObject.AddComponent<Canvas>();
        }

        robotHomes = new Vector2[floatingRobots.Length];
        for (int i = 0; i < floatingRobots.Length; i++)
        {
            robotHomes[i] = floatingRobots[i].anchoredPosition;
        }

        keychainRestRotations = new Quaternion[keychainButtons.Length];
        for (int i = 0; i < keychainButtons.Length; i++)
        {
            Button button = keychainButtons[i];
            keychainRestRotations[i] = button.transform.localRotation;
            if (button.targetGraphic is Image image)
            {
                // 透明な余白を通して、奥にある部屋のボタンを押せるようにする。
                image.alphaHitTestMinimumThreshold = 0.15f;
            }

            button.onClick.AddListener(PlayClickSwing);
        }
    }

    private void OnDestroy()
    {
        RenderPipelineManager.activeRenderPipelineAssetChanged -= SetTitleRenderer;
    }

    private void SetTitleRenderer(RenderPipelineAsset previous, RenderPipelineAsset current)
    {
        if (titleCamera != null && current is UniversalRenderPipelineAsset urp)
        {
            // PC は2番目に、遮蔽効果を持たない Mobile_Renderer を登録している。
            int index = urp.rendererDataList.Length > UiRendererIndex ? UiRendererIndex : -1;
            titleCamera.SetRenderer(index);
        }
    }

    internal void PlayEntranceSwing()
    {
        Swing(-29f);
    }

    internal void PlayRetractionSwing()
    {
        Swing(21f);
    }

    private void PlayClickSwing()
    {
        Swing(27f);
    }

    private void Swing(float strength)
    {
        swingTime = 0f;
        swingStrength = strength;
    }

    private void Update()
    {
        if (robotGroup.gameObject.activeInHierarchy)
        {
            float time = Time.unscaledTime;
            for (int i = 0; i < floatingRobots.Length; i++)
            {
                float bob = Mathf.Sin(time * (1.45f + i * 0.21f) + i * 2.1f) * (10f + i * 3f);
                floatingRobots[i].anchoredPosition = robotHomes[i] + Vector2.up * bob;
            }
        }

        if (swingStrength == 0f)
        {
            return;
        }

        swingTime += Time.unscaledDeltaTime;
        float amplitude = Mathf.Exp(-swingTime * SwingDamping) * swingStrength;
        if (Mathf.Abs(amplitude) < SwingStopAmplitude)
        {
            amplitude = 0f;
            swingStrength = 0f;
        }
        float angle = Mathf.Sin(swingTime * 10.2f) * amplitude;
        Quaternion swing = Quaternion.AngleAxis(angle, Vector3.forward);
        for (int i = 0; i < keychainButtons.Length; i++)
        {
            keychainButtons[i].transform.localRotation = keychainRestRotations[i] * swing;
        }
    }
}
