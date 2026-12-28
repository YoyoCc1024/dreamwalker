using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dreamwalker
{
    /// <summary>
    /// 玩家放闇柱：左鍵丟錨點（最多兩個）、右鍵收回上一個、E 發動。
    /// 掛在 Player 上，跟 MouseLook、PlayerInputReader 放在一起。
    ///
    /// 規則（照設計單）：
    /// - 錨點只能丟在牆或物體上。朝上的面（地板、箱子頂）算地板，預設不能丟；
    ///   天花板和物體側面可以。掛了 NotAnchorable 的東西和會被碾碎的東西（之後的敵人）都不能丟。
    /// - 發動後闇柱從第一個錨點慢慢長向第二個。
    /// - 場上數量有上限，放超過時最舊的一根會崩掉。
    /// - 每放一根要付理智：玩家身上有 IDarkPillarCostPayer 時才會真的扣，現在還沒有理智系統，所以不花東西。
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    [RequireComponent(typeof(MouseLook))]
    public class DarkPillarCaster : MonoBehaviour
    {
        private struct Anchor
        {
            public Vector3 point;
            public Vector3 normal;
            public Collider collider;
        }

        [Header("錨點")]
        [Tooltip("朝上的面（地板、箱子頂）能不能丟錨點。設計單說只能丟在牆或物體上，所以預設不行。")]
        [SerializeField] private bool allowUpFacingSurfaces = false;
        [Tooltip("面的法線 y 大於這個值就算「朝上」（0.7 大約是 45 度以內的斜面）。")]
        [Range(0f, 1f)]
        [SerializeField] private float upFacingThreshold = 0.7f;
        [Tooltip("兩個錨點最近要隔多遠（公尺）。")]
        [Min(0.3f)] [SerializeField] private float minPillarLength = 0.5f;
        [Tooltip("兩個錨點最遠可以隔多遠（公尺），也就是闇柱最長多長。")]
        [Min(0.5f)] [SerializeField] private float maxPillarLength = 15f;

        [Header("闇柱")]
        [SerializeField] private DarkPillarSettings pillar = new DarkPillarSettings();
        [Tooltip("場上最多幾根。放超過時最舊的一根會崩掉。")]
        [Min(1)] [SerializeField] private int maxPillars = 3;
        [Tooltip("每放一根要付多少理智。現在還沒有理智系統，只會記在 Console。")]
        [Min(0f)] [SerializeField] private float sanityCostPerPillar = 10f;

        [Header("外觀")]
        [Tooltip("闇柱的材質。空著的話自動做一個綠黑色的。")]
        [SerializeField] private Material pillarMaterial;
        [SerializeField] private Color pillarColor = new Color(0.04f, 0.10f, 0.08f);
        [SerializeField] private Color validColor = new Color(0.35f, 0.65f, 1f);
        [SerializeField] private Color invalidColor = new Color(1f, 0.3f, 0.3f);
        [SerializeField] private Color firstAnchorColor = new Color(0.25f, 0.55f, 1f);
        [SerializeField] private Color secondAnchorColor = new Color(0.55f, 0.85f, 1f);
        [SerializeField] private bool showHud = true;
        [Tooltip("在 Console 印出放柱子、碾碎、崩掉等訊息，方便測試。")]
        [SerializeField] private bool logEvents = true;

        // ---------- 給之後的系統用的事件 ----------

        /// <summary>放出一根新闇柱。</summary>
        public event Action<DarkPillar> PillarSpawned;

        /// <summary>放闇柱付了理智（第二個參數是付了多少）。</summary>
        public event Action<DarkPillar, float> PillarCostPaid;

        /// <summary>任何一根闇柱碾碎了東西。</summary>
        public event Action<DarkPillar, GameObject> SomethingCrushed;

        /// <summary>一根闇柱崩掉了（超過上限時最舊的那根）。</summary>
        public event Action<DarkPillar> PillarCollapsed;

        /// <summary>場上現在的闇柱，舊的在前面。</summary>
        public IReadOnlyList<DarkPillar> Pillars => pillars;
        public int MaxPillars => maxPillars;
        public float SanityCostPerPillar => sanityCostPerPillar;
        public int AnchorCount => anchors.Count;

        private PlayerInputReader input;
        private MouseLook look;
        private IDarkPillarCostPayer costPayer;
        private readonly List<Anchor> anchors = new List<Anchor>(2);
        private readonly List<DarkPillar> pillars = new List<DarkPillar>();
        private int pillarCounter;

        private GameObject previewRoot;
        private Transform aimMarker;
        private Transform[] anchorMarkers;
        private LineRenderer previewLine;
        private Material aimMaterial, lineMaterial;
        private Material runtimePillarMaterial;

        private string message;
        private float messageUntil;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            look = GetComponent<MouseLook>();
            costPayer = GetComponent<IDarkPillarCostPayer>();

            if (pillarMaterial == null)
            {
                runtimePillarMaterial = DarkPillarMaterials.MakeLit(pillarColor);
            }

            BuildPreview();
        }

        private void OnDisable()
        {
            if (previewRoot != null) previewRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (previewRoot != null) previewRoot.SetActive(true);
        }

        private void OnDestroy()
        {
            if (previewRoot != null) Destroy(previewRoot);
        }

        private void Update()
        {
            pillars.RemoveAll(p => p == null);

            // 滑鼠沒鎖住，或這一下是在把滑鼠鎖回去：不丟錨點。
            bool canAct = look.enabled && look.IsCursorLocked && Time.frameCount != look.LockedFrame;

            bool hasAim = false;
            RaycastHit hit = default(RaycastHit);
            string aimProblem = null;
            if (canAct)
            {
                hasAim = look.TryGetLookHit(out hit);
                aimProblem = hasAim ? CheckSurface(hit) : "Nothing in range";
            }

            if (canAct)
            {
                if (input.PrimaryPressed) TryPlaceAnchor(hasAim, hit, aimProblem);
                if (input.SecondaryPressed) RemoveLastAnchor();
                if (input.ActivatePressed) TryActivate();
            }

            UpdatePreview(canAct, hasAim, hit, aimProblem);
        }

        // ---------- 錨點 ----------

        /// <summary>這個面能不能丟錨點。可以就回傳 null，不行就回傳原因（英文，顯示在畫面上）。</summary>
        private string CheckSurface(RaycastHit hit)
        {
            Collider col = hit.collider;
            if (col.GetComponentInParent<NotAnchorable>() != null) return "Can't anchor here";
            if (col.GetComponentInParent<IDarkPillarCrushable>() != null) return "Can't anchor on enemies";
            if (col.transform == transform || col.transform.IsChildOf(transform)) return "Can't anchor on yourself";
            if (!allowUpFacingSurfaces && hit.normal.y > upFacingThreshold) return "Can't anchor on the floor";
            return null;
        }

        /// <summary>兩個錨點配不配得起來。可以就回傳 null。</summary>
        private string CheckPair(Anchor a, Anchor b)
        {
            Vector3 delta = b.point - a.point;
            float distance = delta.magnitude;
            if (distance < minPillarLength) return "Anchors too close";
            if (distance > maxPillarLength) return "Too far (max " + maxPillarLength.ToString("0.#") + " m)";

            Vector3 dir = delta / distance;
            // 柱子要從第一面牆「長出來」，再「插進」第二面牆。兩個錨點在同一面平牆上就長不出來。
            if (Vector3.Dot(dir, a.normal) < 0.15f) return "Pillar can't leave the first wall";
            if (Vector3.Dot(dir, b.normal) > -0.15f) return "Second anchor faces the wrong way";
            return null;
        }

        private static Anchor MakeAnchor(RaycastHit hit)
        {
            return new Anchor { point = hit.point, normal = hit.normal, collider = hit.collider };
        }

        private void TryPlaceAnchor(bool hasAim, RaycastHit hit, string aimProblem)
        {
            if (!hasAim || aimProblem != null)
            {
                ShowMessage(aimProblem ?? "Nothing in range");
                return;
            }

            Anchor anchor = MakeAnchor(hit);
            if (anchors.Count == 0)
            {
                anchors.Add(anchor);
                return;
            }

            string pairProblem = CheckPair(anchors[0], anchor);
            if (pairProblem != null)
            {
                ShowMessage(pairProblem);
                return;
            }

            // 已經有兩個時，換掉第二個（第一個是長出來的那端，保留）。
            if (anchors.Count == 2) anchors[1] = anchor;
            else anchors.Add(anchor);
        }

        private void RemoveLastAnchor()
        {
            if (anchors.Count > 0) anchors.RemoveAt(anchors.Count - 1);
        }

        /// <summary>清掉所有錨點。</summary>
        public void ClearAnchors()
        {
            anchors.Clear();
        }

        // ---------- 發動 ----------

        private void TryActivate()
        {
            if (anchors.Count < 2)
            {
                ShowMessage("Place two anchors first");
                return;
            }

            Anchor a = anchors[0];
            Anchor b = anchors[1];

            // 錨點所在的東西可能已經不見了（例如被碾碎、柱子崩掉）。
            if (a.collider == null || b.collider == null || !a.collider.enabled || !b.collider.enabled)
            {
                anchors.Clear();
                ShowMessage("An anchor's surface is gone");
                return;
            }

            string pairProblem = CheckPair(a, b);
            if (pairProblem != null)
            {
                ShowMessage(pairProblem);
                return;
            }

            // 到上限時，最舊的那根會崩掉；錨點不能丟在那根上，不然新柱子會沒有東西可以接。
            DarkPillar oldest = pillars.Count >= maxPillars ? pillars[0] : null;
            if (oldest != null && (BelongsTo(a.collider, oldest) || BelongsTo(b.collider, oldest)))
            {
                ShowMessage("That anchor is on the pillar that would collapse");
                return;
            }

            // 付理智。沒有理智系統時不花東西。
            if (costPayer != null && !costPayer.TryPayPillarCost(sanityCostPerPillar))
            {
                ShowMessage("Not enough sanity");
                return;
            }

            // 超過上限：最舊的一根崩掉。
            while (pillars.Count >= maxPillars)
            {
                DarkPillar old = pillars[0];
                pillars.RemoveAt(0);
                if (old != null) old.Collapse();
            }

            pillarCounter++;
            DarkPillar pillarInstance = DarkPillar.Create(a.point, b.point, a.collider, pillar,
                pillarMaterial != null ? pillarMaterial : runtimePillarMaterial, "DarkPillar_" + pillarCounter);
            pillarInstance.CostPaid = costPayer != null ? sanityCostPerPillar : 0f;
            pillarInstance.Crushed += OnPillarCrushed;
            pillarInstance.Collapsed += OnPillarCollapsed;
            pillarInstance.Finished += OnPillarFinished;
            pillars.Add(pillarInstance);
            anchors.Clear();

            if (logEvents)
            {
                string cost = costPayer != null
                    ? "扣了 " + sanityCostPerPillar + " 理智"
                    : "應該扣 " + sanityCostPerPillar + " 理智（還沒有理智系統，所以沒扣）";
                Debug.Log("沉夢行者：放出 " + pillarInstance.name + "，長 " + pillarInstance.TargetLength.ToString("0.0")
                          + " 公尺，場上 " + pillars.Count + "/" + maxPillars + " 根，" + cost + "。", pillarInstance);
            }

            PillarSpawned?.Invoke(pillarInstance);
            if (costPayer != null) PillarCostPaid?.Invoke(pillarInstance, sanityCostPerPillar);
        }

        private static bool BelongsTo(Collider col, DarkPillar p)
        {
            return p != null && col != null && (col.transform == p.transform || col.transform.IsChildOf(p.transform));
        }

        private void OnPillarCrushed(DarkPillar p, GameObject target)
        {
            if (logEvents) Debug.Log("沉夢行者：" + p.name + " 碾碎了 " + (target != null ? target.name : "某個東西") + "。", p);
            SomethingCrushed?.Invoke(p, target);
        }

        private void OnPillarCollapsed(DarkPillar p)
        {
            if (logEvents) Debug.Log("沉夢行者：" + p.name + " 崩掉了（超過上限 " + maxPillars + " 根）。", p);
            PillarCollapsed?.Invoke(p);
        }

        private void OnPillarFinished(DarkPillar p)
        {
            if (logEvents && p.StoppedEarly)
            {
                Debug.Log("沉夢行者：" + p.name + " 被擋住，停在 " + p.Length.ToString("0.0") + " 公尺。", p);
            }
        }

        // ---------- 預覽 ----------

        private void BuildPreview()
        {
            previewRoot = new GameObject("DarkPillarPreview");

            aimMaterial = DarkPillarMaterials.MakeUnlit(validColor);
            aimMarker = MakeMarker("AimMarker", 0.12f, aimMaterial);

            anchorMarkers = new Transform[2];
            anchorMarkers[0] = MakeMarker("Anchor1", 0.22f, DarkPillarMaterials.MakeUnlit(firstAnchorColor));
            anchorMarkers[1] = MakeMarker("Anchor2", 0.22f, DarkPillarMaterials.MakeUnlit(secondAnchorColor));

            GameObject lineObject = new GameObject("PreviewLine");
            lineObject.transform.SetParent(previewRoot.transform, false);
            previewLine = lineObject.AddComponent<LineRenderer>();
            lineMaterial = DarkPillarMaterials.MakeUnlit(validColor);
            previewLine.sharedMaterial = lineMaterial;
            previewLine.positionCount = 2;
            previewLine.widthMultiplier = 0.05f;
            previewLine.useWorldSpace = true;
            previewLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            previewLine.receiveShadows = false;
            previewLine.enabled = false;
        }

        private Transform MakeMarker(string markerName, float size, Material material)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = markerName;
            marker.layer = 2; // Ignore Raycast
            Collider col = marker.GetComponent<Collider>();
            col.enabled = false;
            Destroy(col);
            Renderer r = marker.GetComponent<Renderer>();
            if (material != null) r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            marker.transform.SetParent(previewRoot.transform, false);
            marker.transform.localScale = Vector3.one * size;
            marker.SetActive(false);
            return marker.transform;
        }

        private void UpdatePreview(bool canAct, bool hasAim, RaycastHit hit, string aimProblem)
        {
            // 錨點標記
            for (int i = 0; i < 2; i++)
            {
                bool show = i < anchors.Count;
                anchorMarkers[i].gameObject.SetActive(show);
                if (show) anchorMarkers[i].position = anchors[i].point + anchors[i].normal * 0.03f;
            }

            // 準星對著的地方
            bool showAim = canAct && hasAim;
            aimMarker.gameObject.SetActive(showAim);

            string pairProblem = null;
            if (showAim && anchors.Count >= 1 && aimProblem == null)
            {
                pairProblem = CheckPair(anchors[0], MakeAnchor(hit));
            }

            if (showAim)
            {
                aimMarker.position = hit.point + hit.normal * 0.03f;
                bool ok = aimProblem == null && pairProblem == null;
                DarkPillarMaterials.SetColor(aimMaterial, ok ? validColor : invalidColor);
            }

            // 預覽線：兩個錨點都放好時畫兩點之間；只有一個時畫到準星。
            if (anchors.Count == 2)
            {
                previewLine.enabled = true;
                previewLine.SetPosition(0, anchors[0].point);
                previewLine.SetPosition(1, anchors[1].point);
                DarkPillarMaterials.SetColor(lineMaterial, validColor);
            }
            else if (anchors.Count == 1 && showAim)
            {
                previewLine.enabled = true;
                previewLine.SetPosition(0, anchors[0].point);
                previewLine.SetPosition(1, hit.point);
                bool ok = aimProblem == null && pairProblem == null;
                DarkPillarMaterials.SetColor(lineMaterial, ok ? validColor : invalidColor);
            }
            else
            {
                previewLine.enabled = false;
            }

            if (showAim && (aimProblem != null || pairProblem != null) && Time.time > messageUntil)
            {
                // 準星指著不能用的地方時，把原因小小地顯示出來（不會蓋掉剛剛的訊息）。
                hoverReason = aimProblem ?? pairProblem;
            }
            else
            {
                hoverReason = null;
            }
        }

        private string hoverReason;

        private void ShowMessage(string text)
        {
            message = text;
            messageUntil = Time.time + 2f;
        }

        private void OnGUI()
        {
            if (!showHud) return;

            // 用英文，避免有些電腦的預設字型顯示不出中文。
            string status = "Pillars " + pillars.Count + "/" + maxPillars
                            + "   Anchors " + anchors.Count + "/2"
                            + "   [LMB] anchor  [RMB] undo  [E] grow";
            GUI.Label(new Rect(10f, Screen.height - 50f, 700f, 22f), status);

            string line = Time.time < messageUntil ? message : hoverReason;
            if (!string.IsNullOrEmpty(line))
            {
                GUI.Label(new Rect(10f, Screen.height - 28f, 700f, 22f), line);
            }
        }
    }
}
