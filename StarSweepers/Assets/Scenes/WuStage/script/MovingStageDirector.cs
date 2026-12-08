using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// MovingStage director: cycles platform groups through a list of formations.
/// Phase order per step: Dwell -> Warn (tint/blink) -> Move (constant speed) -> next formation.
/// Moving groups and static groups use the SAME platform prefab (see GenerateGrids).
/// </summary>
public class MovingStageDirector : MonoBehaviour
{
    [System.Serializable]
    public class Formation
    {
        public string label = "";
        /// <summary>Slot handles as scene objects: drag them in Hierarchy/Scene to edit the formation.</summary>
        public Transform[] slotObjects = new Transform[0];
        /// <summary>Legacy numeric fallback, used only when a slotObjects entry is missing. Hidden: edit via slot handles.</summary>
        [HideInInspector]
        public Vector3[] slots = new Vector3[0];
    }

    public enum WarnStyle { Steady, Blink, None }

    [Header("プラットフォームグループ（移動も固定も同じ prefab）")]
    public Transform[] groups = new Transform[0];

    [Header("フォーメーション（順に循環）")]
    public List<Formation> formations = new List<Formation>();

    [Header("タイミング")]
    public float dwellSeconds = 2f;
    public float warnSeconds = 1.5f;
    [Tooltip("一定移動速度 m/秒（イージングなし）")]
    public float moveSpeed = 4f;
    [Tooltip("回転前に中心から後退する距離（メートル）")]
    public float gapDistance = 3f;

    [Header("移動前の警告")]
    public WarnStyle warnStyle = WarnStyle.Blink;
    public Color warnColor = new Color(1f, 0.25f, 0.6f, 1f);
    [Tooltip("点滅1周期の秒数（点→滅）")]
    public float blinkPeriod = 0.5f;

    [Header("乗客")]
    [Tooltip("オンにすると移動グループ上の乗客も一緒に運ぶ")]
    public bool carryPassengers = true;

    [Header("グリッド生成（エディタ専用）")]
    [Tooltip("SM_Platform をここへドラッグ、その後メニュー 1) を実行")]
    public GameObject platePrefab;
    [Tooltip("SM_Half_Platform：側面のトリム輪")]
    public GameObject halfPlatePrefab;
    [Tooltip("SM_Half_Edge：トリムの端キャップ")]
    public GameObject halfEdgePrefab;
    [Tooltip("オフ＝内部グリッドのみ、トリムなし")]
    public bool buildTrim = true;
    public float tileSize = 3f;
    public int gridCount = 3;
    [HideInInspector, SerializeField] int lastGenGridCount = -1;
    [HideInInspector, SerializeField] float lastGenTileSize = -1f;
    [HideInInspector, SerializeField] bool lastGenTrim = true;

    [Header("再生")]
    public bool playOnStart = true;
    [HideInInspector] public bool paused;

    enum Phase { Dwell, Warn, Move }

    Phase phase;
    float phaseTime;
    int current;
    bool warnedOnce;
    readonly List<Vector3> targets = new List<Vector3>();
    readonly List<Renderer> warnRenderers = new List<Renderer>();
    MaterialPropertyBlock tintBlock;
    MaterialPropertyBlock clearBlock;

    public int CurrentFormationIndex { get { return current; } }

    void OnValidate()
    {
#if UNITY_EDITOR
        if (Application.isPlaying) return;
        if (gridCount == lastGenGridCount && Mathf.Approximately(tileSize, lastGenTileSize)) return;
        lastGenGridCount = gridCount;
        lastGenTileSize = tileSize;
        // NON-DESTRUCTIVE: only rescales formation slot distances. Never deletes or rebuilds objects.
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            FitFormationsToGrid();
        };
#endif
    }

    void Awake()
    {
        tintBlock = new MaterialPropertyBlock();
        clearBlock = new MaterialPropertyBlock();
        foreach (MovingStageCarrier c in FindObjectsOfType<MovingStageCarrier>())
            c.carry = carryPassengers;
    }

    void Start()
    {
        paused = !playOnStart;
        current = 0;
        SnapToFormation(current);
        phase = Phase.Dwell;
        phaseTime = 0f;
    }

    void Update()
    {
        if (paused || formations.Count == 0 || groups.Length == 0) return;
        phaseTime += Time.deltaTime;
        if (phase == Phase.Dwell)
        {
            if (phaseTime >= dwellSeconds) BeginWarn();
        }
        else if (phase == Phase.Warn)
        {
            ApplyWarnVisual();
            if (phaseTime >= warnSeconds)
            {
                ClearWarnVisual();
                BeginMove();
            }
        }
        else
        {
            StepMove();
            if (Arrived())
            {
                SnapToFormation(current);
                phase = Phase.Dwell;
                phaseTime = 0f;
            }
        }
    }

    int NextIndex() { return (current + 1) % formations.Count; }

    void BeginWarn()
    {
        Formation next = formations[NextIndex()];
        targets.Clear();
        warnRenderers.Clear();
        for (int i = 0; i < groups.Length; i++)
        {
            Vector3 slot = SlotFor(next, i);
            targets.Add(slot);
            if (groups[i] == null) continue;
            if (Vector3.Distance(groups[i].position, slot) > 0.01f)
                warnRenderers.AddRange(groups[i].GetComponentsInChildren<Renderer>(true));
        }
        phase = Phase.Warn;
        phaseTime = 0f;
        warnedOnce = true;
    }

    void ApplyWarnVisual()
    {
        bool apply;
        if (warnStyle == WarnStyle.None) apply = false;
        else if (warnStyle == WarnStyle.Steady) apply = true;
        else apply = Mathf.Repeat(Time.time, blinkPeriod) < blinkPeriod * 0.5f;
        tintBlock.Clear();
        tintBlock.SetColor("_BaseColor", warnColor);
        for (int i = 0; i < warnRenderers.Count; i++)
        {
            if (warnRenderers[i] == null) continue;
            if (apply) warnRenderers[i].SetPropertyBlock(tintBlock);
            else warnRenderers[i].SetPropertyBlock(clearBlock);
        }
    }

    void ClearWarnVisual()
    {
        for (int i = 0; i < warnRenderers.Count; i++)
            if (warnRenderers[i] != null) warnRenderers[i].SetPropertyBlock(clearBlock);
        warnRenderers.Clear();
    }

    struct GroupMove
    {
        public int stage;            // 0 back off, 1 orbit around center, 2 forward in, 3 done
        public Vector3 backPos;
        public float radius;
        public float angFrom, angTo;
        public float startYaw;
        public Vector3 target;
    }
    readonly List<GroupMove> moves = new List<GroupMove>();

    static float AngOf(Vector3 p) { return Mathf.Atan2(p.x, p.z); }
    static Vector3 PosOf(float ang, float r, float y) { return new Vector3(Mathf.Sin(ang) * r, y, Mathf.Cos(ang) * r); }
    static float SignedDelta(float from, float to)
    {
        float d = Mathf.Repeat(to - from, Mathf.PI * 2f);
        if (d > Mathf.PI) d -= Mathf.PI * 2f;
        return d;
    }

    void BeginMove()
    {
        current = NextIndex();
        moves.Clear();
        for (int i = 0; i < groups.Length; i++)
        {
            GroupMove m = new GroupMove();
            m.target = i < targets.Count ? targets[i] : Vector3.zero;
            Vector3 start = groups[i] != null ? groups[i].position : Vector3.zero;
            float r0 = new Vector3(start.x, 0f, start.z).magnitude;
            float rT = new Vector3(m.target.x, 0f, m.target.z).magnitude;
            if (groups[i] == null || r0 < 0.01f || rT < 0.01f || Vector3.Distance(start, m.target) < 0.01f)
            {
                m.stage = 3;
            }
            else
            {
                m.stage = 0;
                Vector3 dir0 = new Vector3(start.x, 0f, start.z).normalized;
                m.backPos = start + dir0 * gapDistance;
                m.radius = new Vector3(m.backPos.x, 0f, m.backPos.z).magnitude;
                m.angFrom = AngOf(m.backPos);
                m.angTo = m.angFrom + SignedDelta(AngOf(m.backPos), AngOf(m.target));
                m.startYaw = groups[i].rotation.eulerAngles.y;
            }
            moves.Add(m);
        }
        phase = Phase.Move;
        phaseTime = 0f;
    }

    void StepMove()
    {
        float step = moveSpeed * Time.deltaTime;
        for (int i = 0; i < groups.Length && i < moves.Count; i++)
        {
            GroupMove m = moves[i];
            if (m.stage == 3 || groups[i] == null) continue;
            Vector3 pos = groups[i].position;
            if (m.stage == 0)
            {
                Vector3 delta = m.backPos - pos;
                if (delta.magnitude <= step) { pos = m.backPos; m.stage = 1; }
                else pos += delta.normalized * step;
            }
            if (m.stage == 1)
            {
                float ang = AngOf(pos);
                float delta = SignedDelta(ang, m.angTo);
                float dAng = (moveSpeed / Mathf.Max(m.radius, 0.1f)) * Time.deltaTime;
                float angNew;
                if (Mathf.Abs(delta) <= dAng) { angNew = m.angTo; pos = PosOf(angNew, m.radius, m.backPos.y); m.stage = 2; }
                else { angNew = ang + Mathf.Sign(delta) * dAng; pos = PosOf(angNew, m.radius, m.backPos.y); }
                // the block yaw-rotates with the orbit so edge tiles (goal etc.) stay on the outer edge
                groups[i].rotation = Quaternion.Euler(0f, m.startYaw + (angNew - m.angFrom) * Mathf.Rad2Deg, 0f);
            }
            if (m.stage == 2)
            {
                Vector3 delta = m.target - pos;
                if (delta.magnitude <= step) { pos = m.target; m.stage = 3; }
                else pos += delta.normalized * step;
            }
            groups[i].position = pos;
            moves[i] = m;
        }
    }

    bool Arrived()
    {
        for (int i = 0; i < moves.Count; i++)
            if (moves[i].stage != 3) return false;
        return true;
    }

    Vector3 SlotFor(Formation f, int i)
    {
        if (f.slotObjects != null && i < f.slotObjects.Length && f.slotObjects[i] != null)
            return f.slotObjects[i].position;
        if (f.slots == null || i >= f.slots.Length) return groups[i] != null ? groups[i].position : Vector3.zero;
        return f.slots[i];
    }

    public void SnapToFormation(int index)
    {
        if (formations.Count == 0) return;
        index = ((index % formations.Count) + formations.Count) % formations.Count;
        Formation f = formations[index];
        for (int i = 0; i < groups.Length; i++)
            if (groups[i] != null) groups[i].position = SlotFor(f, i);
        current = index;
    }

#if UNITY_EDITOR
    [ContextMenu("1) グループごとにグリッドを生成 (Plate Prefab が必要)")]
    public void GenerateGrids()
    {
        if (platePrefab == null)
        {
            Debug.LogError("MovingStageDirector: まず SM_Platform を Plate Prefab へドラッグしてください。");
            return;
        }
        if (!UnityEditor.EditorUtility.DisplayDialog(
            "グリッド再生成の確認",
            "各グループの Plate_* / TrimHalf_* / TrimCap_* / CarrierZone 子オブジェクトを全て削除して再生成します。手動で並べた配置は失われます。続行しますか？",
            "再生成する", "キャンセル"))
            return;
        float half = (gridCount - 1) * 0.5f;
        float edge = (gridCount - 1) * 0.5f * tileSize;          // outer row/col center offset
        float trimOff = edge + tileSize * 0.75f;                // 2.25 for tileSize 3, like longstage
        float capOff = edge + tileSize * 0.5f;                  // caps just past run ends
        for (int g = 0; g < groups.Length; g++)
        {
            if (groups[g] == null) continue;
            for (int c = groups[g].childCount - 1; c >= 0; c--)
            {
                Transform child = groups[g].GetChild(c);
                if (child.name.StartsWith("Plate_") || child.name.StartsWith("TrimHalf_")
                    || child.name.StartsWith("TrimCap_") || child.name == "CarrierZone")
                    Undo.DestroyObjectImmediate(child.gameObject);
            }
            // interior grid (longstage plates are yawed 180)
            for (int x = 0; x < gridCount; x++)
            {
                for (int z = 0; z < gridCount; z++)
                {
                    GameObject p = Spawn(platePrefab, groups[g], "Plate_" + x + "_" + z);
                    p.transform.localPosition = new Vector3((x - half) * tileSize, 0f, (z - half) * tileSize);
                    p.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
            }
            if (buildTrim && halfPlatePrefab != null)
            {
                for (int i = 0; i < gridCount; i++)
                {
                    float t = (i - half) * tileSize;
                    // left / right runs (long axis along Z)
                    SpawnHalf(halfPlatePrefab, groups[g], "TrimHalf_L" + i, new Vector3(-trimOff, 0f, t), 0f);
                    SpawnHalf(halfPlatePrefab, groups[g], "TrimHalf_R" + i, new Vector3(trimOff, 0f, t), 180f);
                    // top / bottom runs (long axis along X)
                    SpawnHalf(halfPlatePrefab, groups[g], "TrimHalf_T" + i, new Vector3(t, 0f, trimOff), 90f);
                    SpawnHalf(halfPlatePrefab, groups[g], "TrimHalf_B" + i, new Vector3(t, 0f, -trimOff), 270f);
                }
            }
            if (buildTrim && halfEdgePrefab != null)
            {
                // two caps per run, just past its ends
                SpawnHalf(halfEdgePrefab, groups[g], "TrimCap_L0", new Vector3(-trimOff, 0f, -capOff), 90f);
                SpawnHalf(halfEdgePrefab, groups[g], "TrimCap_L1", new Vector3(-trimOff, 0f, capOff), 90f);
                SpawnHalf(halfEdgePrefab, groups[g], "TrimCap_R0", new Vector3(trimOff, 0f, -capOff), 270f);
                SpawnHalf(halfEdgePrefab, groups[g], "TrimCap_R1", new Vector3(trimOff, 0f, capOff), 270f);
                SpawnHalf(halfEdgePrefab, groups[g], "TrimCap_T0", new Vector3(-capOff, 0f, trimOff), 0f);
                SpawnHalf(halfEdgePrefab, groups[g], "TrimCap_T1", new Vector3(capOff, 0f, trimOff), 0f);
                SpawnHalf(halfEdgePrefab, groups[g], "TrimCap_B0", new Vector3(-capOff, 0f, -trimOff), 180f);
                SpawnHalf(halfEdgePrefab, groups[g], "TrimCap_B1", new Vector3(capOff, 0f, -trimOff), 180f);
            }
            GameObject zone = new GameObject("CarrierZone");
            Undo.RegisterCreatedObjectUndo(zone, "Generate grid");
            zone.transform.SetParent(groups[g], false);
            zone.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            BoxCollider bc = zone.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            float zoneSize = gridCount * tileSize + tileSize * 1.5f;
            bc.size = new Vector3(zoneSize, 3f, zoneSize);
            zone.AddComponent<MovingStageCarrier>();
            Undo.RegisterCreatedObjectUndo(bc, "Generate grid");
        }
        Debug.Log("MovingStageDirector: " + groups.Length + " グループにグリッドを生成しました。");
    }

    GameObject Spawn(GameObject src, Transform parent, string name)
    {
        GameObject p = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
        p.name = name;
        p.transform.localRotation = Quaternion.identity;
        p.transform.localScale = Vector3.one;
        p.SetActive(true);
        Undo.RegisterCreatedObjectUndo(p, "Generate grid");
        return p;
    }

    void SpawnHalf(GameObject src, Transform parent, string name, Vector3 localPos, float yaw)
    {
        GameObject p = Spawn(src, parent, name);
        p.transform.localPosition = localPos;
        p.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    [ContextMenu("2) テスト用乗客キューブを追加")]
    void AddTestPassenger()
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(cube, "Add test passenger");
        cube.name = "TestPassenger";
        cube.transform.localScale = new Vector3(1f, 2f, 1f);
        Vector3 anchor = groups.Length > 1 && groups[1] != null ? groups[1].position : Vector3.zero;
        cube.transform.position = anchor + new Vector3(0f, 3f, 0f);
        Rigidbody rb = cube.AddComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        Undo.RegisterCreatedObjectUndo(rb, "Add test passenger");
    }

    [ContextMenu("フォーメーション0にスナップ")]
    void SnapToFirst() { SnapToFormation(0); }

    [ContextMenu("ポーズ切替")]
    void TogglePause() { paused = !paused; }

    [MenuItem("WuStage/プラットフォームグリッドを生成 (MovingStage)")]
    static void MenuGenerateGrids()
    {
        MovingStageDirector d = GameObject.FindObjectOfType<MovingStageDirector>();
        if (d == null) { Debug.LogError("現在のシーンに MovingStageDirector がありません。"); return; }
        Selection.activeGameObject = d.gameObject;
        d.GenerateGrids();
    }

    [MenuItem("WuStage/フォーメーション間隔をグリッドサイズに合わせる (MovingStage)")]
    static void MenuFitFormations()
    {
        MovingStageDirector d = GameObject.FindObjectOfType<MovingStageDirector>();
        if (d == null) { Debug.LogError("現在のシーンに MovingStageDirector がありません。"); return; }
        Selection.activeGameObject = d.gameObject;
        d.FitFormationsToGrid();
    }

    [MenuItem("WuStage/フォーメーション槽位を空オブジェクトに変換 (MovingStage)")]
    static void MenuSlotsToObjects()
    {
        MovingStageDirector d = GameObject.FindObjectOfType<MovingStageDirector>();
        if (d == null) { Debug.LogError("現在のシーンに MovingStageDirector がありません。"); return; }
        Selection.activeGameObject = d.gameObject;
        d.ConvertSlotsToObjects();
    }

    [MenuItem("WuStage/現在グループの位置をフォーメーション0に記録 (MovingStage)")]
    static void MenuCaptureStart()
    {
        MovingStageDirector d = GameObject.FindObjectOfType<MovingStageDirector>();
        if (d == null) { Debug.LogError("現在のシーンに MovingStageDirector がありません。"); return; }
        Selection.activeGameObject = d.gameObject;
        d.CaptureCurrentToFormation(0);
    }

    [ContextMenu("5) 現在グループの位置をフォーメーション0に記録")]
    public void CaptureCurrentToFormation(int index)
    {
        if (formations.Count == 0 || index >= formations.Count) return;
        Formation f = formations[index];
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i] == null) continue;
            Vector3 p = groups[i].position;
            if (f.slotObjects != null && i < f.slotObjects.Length && f.slotObjects[i] != null)
                f.slotObjects[i].position = p;
            else
            {
                if (f.slots == null || f.slots.Length <= i) System.Array.Resize(ref f.slots, i + 1);
                f.slots[i] = p;
            }
        }
        Debug.Log("MovingStageDirector: 現在のグループ位置をフォーメーション " + index + " に記録しました。");
    }

    [ContextMenu("4) フォーメーション槽位を空オブジェクトに変換")]
    public void ConvertSlotsToObjects()
    {
        for (int f = 0; f < formations.Count; f++)
        {
            Formation form = formations[f];
            int n = Mathf.Max(form.slots != null ? form.slots.Length : 0,
                              form.slotObjects != null ? form.slotObjects.Length : 0,
                              groups.Length);
            if (form.slotObjects == null || form.slotObjects.Length != n)
                System.Array.Resize(ref form.slotObjects, n);
            for (int i = 0; i < n; i++)
            {
                if (form.slotObjects[i] != null) continue;
                GameObject go = new GameObject((string.IsNullOrEmpty(form.label) ? "F" + f : form.label) + "_Slot" + i);
                UnityEditor.Undo.RegisterCreatedObjectUndo(go, "slots to objects");
                go.transform.SetParent(transform, false);
                go.transform.position = SlotFor(form, i);
                form.slotObjects[i] = go.transform;
            }
        }
        Debug.Log("MovingStageDirector: 槽位を空オブジェクトに変換しました。Hierarchy でドラッグして調整できます。");
    }

    [ContextMenu("3) フォーメーション間隔をグリッドサイズに合わせる")]
    public void FitFormationsToGrid()
    {
        float off = gridCount * tileSize;
        for (int f = 0; f < formations.Count; f++)
        {
            Formation form = formations[f];
            if (form.slots == null) continue;
            for (int i = 0; i < form.slots.Length; i++)
            {
                Vector3 s = form.slots[i];
                if (s.sqrMagnitude < 0.01f) continue;
                Vector3 flat = new Vector3(s.x, 0f, s.z);
                Vector3 nv = flat.normalized * off;
                nv.y = s.y;
                form.slots[i] = nv;
                if (form.slotObjects != null && i < form.slotObjects.Length && form.slotObjects[i] != null)
                    form.slotObjects[i].position = nv;
            }
        }
        SnapToFormation(current);
        Debug.Log("MovingStageDirector: フォーメーション間隔を ±" + off + " m に合わせました。");
    }

    void OnDrawGizmosSelected()
    {
        float size = gridCount * tileSize * 0.9f;
        for (int f = 0; f < formations.Count; f++)
        {
            bool isCurrent = f == current;
            Gizmos.color = isCurrent ? Color.cyan : new Color(0.6f, 0.6f, 0.6f, 0.35f);
            Formation form = formations[f];
            if (form.slots == null) continue;
            for (int i = 0; i < form.slots.Length; i++)
            {
                Gizmos.DrawWireCube(form.slots[i], Vector3.one * size);
                Handles.Label(form.slots[i] + Vector3.up * size * 0.6f, f + " " + form.label + (i < (groups.Length) ? "" : ""));
            }
        }
    }
#endif
}

#if UNITY_EDITOR
/// <summary>
/// Inspector labels are read from Assets/Scenes/WuStage/MovingStageLabelsJa.txt
/// so designers can rename/translate them without touching code or serialized data.
/// </summary>
[UnityEditor.CustomEditor(typeof(MovingStageDirector))]
public class MovingStageDirectorEditor : UnityEditor.Editor
{
    const string LabelPath = "Assets/Scenes/WuStage/MovingStageLabelsJa.txt";
    static System.Collections.Generic.Dictionary<string, string[]> labels;

    void LoadLabels(bool force)
    {
        if (labels != null && !force) return;
        labels = new System.Collections.Generic.Dictionary<string, string[]>();
        TextAsset txt = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(LabelPath);
        if (txt == null) return;
        foreach (string raw in txt.text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line.Substring(0, eq).Trim();
            string[] parts = line.Substring(eq + 1).Split('|');
            labels[key] = new string[] { parts[0].Trim(), parts.Length > 1 ? parts[1].Trim() : "" };
        }
    }

    GUIContent Content(string fieldName)
    {
        if (labels != null && labels.TryGetValue(fieldName, out string[] kv))
            return new GUIContent(kv[0], kv[1]);
        return new GUIContent(UnityEditor.ObjectNames.NicifyVariableName(fieldName));
    }

    public override void OnInspectorGUI()
    {
        LoadLabels(false);
        if (GUILayout.Button("ラベルファイルを再読込")) LoadLabels(true);
        serializedObject.Update();
        var it = serializedObject.GetIterator();
        bool first = true;
        while (it.NextVisible(first))
        {
            first = false;
            using (new EditorGUI.DisabledScope(it.propertyPath == "m_Script"))
                EditorGUILayout.PropertyField(it, Content(it.name), true);
        }
        serializedObject.ApplyModifiedProperties();
    }
}
#endif
