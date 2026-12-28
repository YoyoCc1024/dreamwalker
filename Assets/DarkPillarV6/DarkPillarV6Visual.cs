// 沉夢行者：闇柱第 6 版外觀（選定的 1C 2B 3C 4A）。取代第 5 版的 DarkPillarKitVisual + DarkPillarInkBurst。
// 未在 Unity 裡測試過（2026-12-14 依網頁版寫成，數字和網頁版一樣）。
//
// 用法：在 DarkPillarCaster 建立柱子之後加一行
//     DarkPillarV6Visual.Attach(pillar, v6Settings);
// v6Settings 是一個 [SerializeField] DarkPillarV6Settings，在 Inspector 放入兩個材質：
//   pillarMaterial = Dreamwalker/Ink Pillar v6，tongueMaterial = Dreamwalker/Ink Tongue v6（_Lick 放 InkLick_v6.jpg）。
//
// 做了什麼：
//   * 柱身：程式自己產生一根七角管子（不用 FBX），Shader 負責變細、轉動、呼吸起伏和上色。
//   * 呼吸（1C）：一道慢慢的鼓起沿著柱子跑，波速和波長一直在飄；長完後兩端固定在牆裡。
//   * 墨舌（4A）：沿著柱子在畫面上的輪廓放兩片面向鏡頭的薄片，Shader 只在墨暈到邊緣、綠色筆觸碰到輪廓的地方噴出墨舌。
//   * 吼：Roar() 讓一波墨從某處沿著柱子推開，墨舌跟著湧出、呼吸變大。沒接吼聲時會自己隨機吼（生長中 0.7–2 秒一次，之後 4–9 秒一次）。
//     要接聲音：在 onRoar 掛上播放吼聲的方法。
using UnityEngine;
using UnityEngine.Events;

namespace Dreamwalker
{
    [System.Serializable]
    public class DarkPillarV6Settings
    {
        public Material pillarMaterial;   // Dreamwalker/Ink Pillar v6
        public Material tongueMaterial;   // Dreamwalker/Ink Tongue v6
        [Tooltip("平均轉速範圍（度/公尺），每根柱子隨機挑")] public Vector2 twistRange = new Vector2(4f, 8f);
        [Tooltip("還沒接吼聲時，自己隨機吼")] public bool autoRoar = true;
        [Tooltip("墨舌最遠伸出多少公尺")] public float tongueReach = 0.42f;
        public UnityEvent onRoar = new UnityEvent();
    }

    public class DarkPillarV6Visual : MonoBehaviour
    {
        // 這幾個數字要和 InkPillarV6Common.hlsl 一樣
        const float TAPER = 0.09f, MINF = 0.5f, TL = 0.5f, A0 = 0.35f;
        const int FinRings = 110;

        DarkPillar pillar;
        DarkPillarV6Settings set;
        Transform root, oldVisual;
        Material bodyMat, tongueMat;
        Mesh finMesh;
        Vector3[] finPos; Vector4[] finInfo;
        float oldVisualWidth = 1f, rate, roarAt = -99f, roarS = 2f, nextRoar, t0;
        Vector4 ph;
        readonly float[] corner = new float[7];

        public static DarkPillarV6Visual Attach(DarkPillar pillar, DarkPillarV6Settings settings)
        {
            var v = pillar.gameObject.AddComponent<DarkPillarV6Visual>();
            v.pillar = pillar; v.set = settings;
            v.Build();
            return v;
        }

        /// <summary>吼一聲：一波墨從柱子上某處推開，墨舌跟著湧出，呼吸變大，再慢慢平息。</summary>
        public void Roar()
        {
            roarAt = Time.time;
            float top = Done ? pillar.TargetLength : pillar.Length;
            roarS = Random.Range(0.3f, Mathf.Max(0.4f, top - 0.3f));
            set.onRoar?.Invoke();
        }

        bool Done => pillar.State != DarkPillar.PillarState.Growing;
        float R0 => 0.5f * pillar.Thickness;

        void Build()
        {
            rate = Random.Range(set.twistRange.x, set.twistRange.y) * Mathf.Deg2Rad;
            ph = new Vector4(Random.Range(0f, 6.28f), Random.Range(0f, 6.28f), Random.Range(0f, 6.28f), Random.Range(0f, 6.28f));
            t0 = Random.Range(0f, 100f);
            nextRoar = Time.time + 0.3f;

            oldVisual = transform.Find("Visual");
            if (oldVisual != null)
            {
                oldVisual.GetComponent<Renderer>().enabled = false; // 留著它，崩塌動畫還會縮放它
                oldVisualWidth = Mathf.Max(oldVisual.localScale.x, 0.0001f);
            }
            root = new GameObject("InkV6").transform;
            root.SetParent(transform, false);

            bodyMat = new Material(set.pillarMaterial);
            tongueMat = new Material(set.tongueMaterial);

            var body = new GameObject("Body");
            body.transform.SetParent(root, false);
            body.AddComponent<MeshFilter>().sharedMesh = BuildTube(pillar.TargetLength);
            var br = body.AddComponent<MeshRenderer>(); br.sharedMaterial = bodyMat;

            var fins = new GameObject("InkTongues");
            fins.transform.SetParent(root, false);
            finMesh = new Mesh { name = "InkTongues" };
            finMesh.MarkDynamic();
            finPos = new Vector3[FinRings * 4]; finInfo = new Vector4[FinRings * 4];
            var idx = new int[2 * (FinRings - 1) * 6]; int n = 0;
            for (int sd = 0; sd < 2; sd++)
                for (int j = 0; j < FinRings - 1; j++)
                {
                    int a = sd * FinRings * 2 + 2 * j;
                    idx[n++] = a; idx[n++] = a + 1; idx[n++] = a + 2; idx[n++] = a + 1; idx[n++] = a + 3; idx[n++] = a + 2;
                }
            finMesh.vertices = finPos; finMesh.SetUVs(0, finInfo); finMesh.triangles = idx;
            finMesh.bounds = new Bounds(new Vector3(0, 0, pillar.TargetLength * 0.5f), new Vector3(3, 3, pillar.TargetLength + 3));
            fins.AddComponent<MeshFilter>().sharedMesh = finMesh;
            var fr = fins.AddComponent<MeshRenderer>(); fr.sharedMaterial = tongueMat;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // 七角管子：每 4 公分一圈，每一面平的；uv.x = 繞柱的角度（弧度），uv.y = 離起點的距離
        Mesh BuildTube(float len)
        {
            int rings = Mathf.CeilToInt((len + 0.6f) / 0.04f) + 1;
            var pos = new Vector3[rings * 14]; var nor = new Vector3[rings * 14]; var uv = new Vector2[rings * 14];
            var idx = new int[(rings - 1) * 7 * 6]; int n = 0;
            for (int j = 0; j < rings; j++)
            {
                float s = -0.3f + j * 0.04f;
                for (int i = 0; i < 7; i++)
                {
                    float pa = A0 + 2 * Mathf.PI * i / 7, pb = pa + 2 * Mathf.PI / 7, pn = pa + Mathf.PI / 7;
                    int b = j * 14 + 2 * i;
                    pos[b] = new Vector3(R0 * Mathf.Cos(pa), R0 * Mathf.Sin(pa), s);
                    pos[b + 1] = new Vector3(R0 * Mathf.Cos(pb), R0 * Mathf.Sin(pb), s);
                    nor[b] = nor[b + 1] = new Vector3(Mathf.Cos(pn), Mathf.Sin(pn), 0);
                    uv[b] = new Vector2(pa, s); uv[b + 1] = new Vector2(pb, s);
                    if (j < rings - 1) { int c = b + 14, d = b + 15; idx[n++] = b; idx[n++] = c; idx[n++] = b + 1; idx[n++] = b + 1; idx[n++] = c; idx[n++] = d; }
                }
            }
            var m = new Mesh { name = "InkPillarV6", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.vertices = pos; m.normals = nor; m.uv = uv; m.triangles = idx;
            m.bounds = new Bounds(new Vector3(0, 0, len * 0.5f), new Vector3(2, 2, len + 2));
            return m;
        }

        // ---- 和 Shader 一樣的形狀公式（墨舌要貼著柱子的輪廓） ----
        float Taper(float s) => Mathf.Max(Mathf.Exp(-TAPER * Mathf.Max(s, 0)), MINF);
        float Tw(float s) => rate * (s - (Mathf.Cos(0.8f * s + ph.x) - Mathf.Cos(ph.x)) - 0.15f / 2.3f * (Mathf.Cos(2.3f * s + ph.y) - Mathf.Cos(ph.y)));
        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        float Breath(float s, float t, float roar, float len, float done)
        {
            float c1 = 0.21f * t + ph.z, c2 = -0.13f * t + ph.w;
            float p = 3f * s - (0.9f / 0.7f) * Mathf.Cos(0.7f * s + c1) - (0.45f / 1.9f) * Mathf.Cos(1.9f * s + c2)
                      - (1.7f * t - 4f * Mathf.Cos(0.17f * t + ph.z) - 1.5f * Mathf.Sin(0.29f * t + 1f));
            float amp = 0.055f * (0.6f + 0.4f * Mathf.Sin(0.5f * s + 0.11f * t + ph.w)) + 0.035f * roar;
            float fix = SS(0, 0.6f, s) * Mathf.Lerp(1f, SS(0, 0.6f, len - s), done);
            return 1 + amp * Mathf.Sin(p) * fix;
        }

        void LateUpdate()
        {
            if (pillar == null || root == null) return;
            float now = Time.time, t = now - t0 + 100f;
            bool done = Done;
            float front = done ? pillar.TargetLength : pillar.Length, len = pillar.TargetLength;

            if (set.autoRoar && now >= nextRoar) { Roar(); nextRoar = now + (done ? Random.Range(4f, 9f) : Random.Range(0.7f, 2f)); }
            float rt = now - roarAt;
            float roar = rt < 0 ? 0 : (rt < 0.12f ? rt / 0.12f : Mathf.Exp(-(rt - 0.12f) / 1.1f));

            float collapse = oldVisual != null ? oldVisual.localScale.x / oldVisualWidth : 1f;
            root.localScale = new Vector3(collapse, collapse, 1);

            foreach (var m in new[] { bodyMat, tongueMat })
            {
                m.SetFloat("uTime", t); m.SetFloat("uRoar", roar); m.SetFloat("uRoarT", Mathf.Max(rt, 0)); m.SetFloat("uRoarS", roarS);
                m.SetFloat("uRate", rate); m.SetVector("uPh", ph); m.SetFloat("uFront", front); m.SetFloat("uLen", len);
                m.SetFloat("uDone", done ? 1 : 0); m.SetFloat("uR0", R0);
            }
            UpdateFins(t, roar, front, len, done ? 1f : 0f);
        }

        void UpdateFins(float t, float roar, float front, float len, float done)
        {
            var cam = Camera.main; if (cam == null) return;
            Vector3 c = root.InverseTransformPoint(cam.transform.position);
            float top = Mathf.Min(front, len);
            for (int sd = 0; sd < 2; sd++)
            {
                float sg = sd == 1 ? 1f : -1f; float prev = 0; bool first = true;
                for (int j = 0; j < FinRings; j++)
                {
                    float s = top * j / (FinRings - 1);
                    float tip = done > 0.5f ? 1f : Mathf.Pow(Mathf.Clamp01((front - s) / TL), 0.7f);
                    float k = Taper(s) * Breath(s, t, roar, len, done) * tip;
                    float a = Tw(Mathf.Min(s, front));
                    // 側面方向 = 柱軸 × 視線（在柱子的 x-y 截面上）
                    float dx = -c.y, dy = c.x, ln = Mathf.Sqrt(dx * dx + dy * dy); if (ln < 1e-5f) ln = 1;
                    dx = dx / ln * sg; dy = dy / ln * sg;
                    float h = -1e9f;
                    for (int i = 0; i < 7; i++) { float p = A0 + 2 * Mathf.PI * i / 7 + a; h = Mathf.Max(h, R0 * k * (Mathf.Cos(p) * dx + Mathf.Sin(p) * dy)); }
                    float th = Mathf.Atan2(dy, dx) - a;
                    if (!first) th = prev + Mathf.Repeat(th - prev + Mathf.PI, 2 * Mathf.PI) - Mathf.PI;
                    prev = th; first = false;
                    int b = sd * FinRings * 2 + 2 * j;
                    finPos[b] = new Vector3(dx * h * 0.97f, dy * h * 0.97f, s); finInfo[b] = new Vector4(s, sg, th, -0.03f * h);
                    finPos[b + 1] = new Vector3(dx * (h + set.tongueReach), dy * (h + set.tongueReach), s); finInfo[b + 1] = new Vector4(s, sg, th, set.tongueReach);
                }
            }
            finMesh.vertices = finPos; finMesh.SetUVs(0, finInfo);
        }

        void OnDestroy()
        {
            if (bodyMat != null) Destroy(bodyMat);
            if (tongueMat != null) Destroy(tongueMat);
            if (finMesh != null) Destroy(finMesh);
        }
    }
}
