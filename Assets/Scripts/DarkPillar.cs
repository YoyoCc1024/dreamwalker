using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Dreamwalker
{
    /// <summary>
    /// 一根闇柱的設定。數字都在 Dark Pillar Caster 的 Inspector 裡調。
    /// </summary>
    [Serializable]
    public class DarkPillarSettings
    {
        [Tooltip("長多快（公尺 / 秒）。設計單要「慢慢長」，所以預設很慢。")]
        [Min(0.05f)] public float growSpeed = 1.5f;

        [Tooltip("柱子多粗（公尺，正方形截面的邊長）。")]
        [Min(0.1f)] public float thickness = 0.6f;

        [Tooltip("前端推東西那一截有多長（公尺）。不太需要改。")]
        [Min(0.05f)] public float tipLength = 0.25f;

        [Tooltip("被推不動的東西（例如玩家自己、不能碾碎的箱子）頂住超過幾秒，柱子就停在現在的長度。")]
        [Min(0f)] public float stallTimeout = 1.5f;

        [Tooltip("被夾到剩多少空間以下才算碾碎（公尺）。數字大，比較早碾碎。")]
        [Min(0f)] public float crushTolerance = 0.05f;

        [Tooltip("柱子崩掉的動畫要幾秒。")]
        [Min(0f)] public float collapseDuration = 0.5f;

        [Tooltip("柱子會撞到、會推的圖層。一般不用改。")]
        public LayerMask collisionMask = ~0;
    }

    /// <summary>
    /// 一根闇柱：從第一個錨點慢慢長向第二個錨點。
    ///
    /// 做法：柱子分成兩段。
    /// - 前端（Tip）：一小截「運動學剛體」，用 MovePosition 往前推，Unity 的物理就會把前面的箱子推走。
    /// - 柱身（Shaft）：前端走過的地方才長出來的固定碰撞體，所以柱身不會從旁邊擠到東西。
    /// 玩家用的是 CharacterController，物理推不動它，所以由這支腳本自己推玩家，
    /// 推不動（被夾在牆上）就停下來等，絕不硬擠，玩家不會被卡進柱子或被彈飛。
    ///
    /// 長完會一直留在場上，直到被 Collapse()（超過上限時最舊的一根）。
    /// </summary>
    public class DarkPillar : MonoBehaviour
    {
        public enum PillarState { Growing, Finished, Collapsing }

        private const float Embed = 0.05f;        // 柱子尾端插進第一面牆多深，看起來才像釘在牆上
        private const float CastShrink = 0.96f;   // 檢查碰撞時截面縮小一點，擦邊的不算
        private const float Gap = 0.002f;         // 跟牆保留的一點點縫

        private static readonly RaycastHit[] HitBuffer = new RaycastHit[32];
        private static readonly Collider[] OverlapBuffer = new Collider[32];
        private static readonly List<CharacterController> CharactersInTheWay = new List<CharacterController>();

        /// <summary>第一個錨點（柱子從這裡長出來）。</summary>
        public Vector3 StartPoint { get; private set; }

        /// <summary>第二個錨點（柱子長向這裡）。</summary>
        public Vector3 EndPoint { get; private set; }

        /// <summary>生長方向（單位向量）。</summary>
        public Vector3 Axis { get; private set; }

        /// <summary>兩個錨點之間的距離，也就是長滿時的長度。</summary>
        public float TargetLength { get; private set; }

        /// <summary>現在的長度。</summary>
        public float Length { get; private set; }

        public float Thickness => settings.thickness;
        public PillarState State { get; private set; }

        /// <summary>沒長到第二個錨點就停了（被擋住或頂不動）。</summary>
        public bool StoppedEarly { get; private set; }

        /// <summary>放這根柱子時扣了多少理智（給之後的理智系統用）。</summary>
        public float CostPaid { get; set; }

        /// <summary>柱子把東西碾碎時（第二個參數是被碾碎的物件）。</summary>
        public event Action<DarkPillar, GameObject> Crushed;

        /// <summary>柱子不再長時（長滿或停住）。</summary>
        public event Action<DarkPillar> Finished;

        /// <summary>柱子開始崩掉時。</summary>
        public event Action<DarkPillar> Collapsed;

        private DarkPillarSettings settings;
        private Collider anchorSurfaceA;
        private Quaternion rotation;
        private BoxCollider shaftCollider;
        private GameObject tipObject;
        private BoxCollider tipCollider;
        private Rigidbody tipBody;
        private Transform visual;
        private float stallTimer;
        private readonly HashSet<Collider> crushedColliders = new HashSet<Collider>();

        /// <summary>
        /// 做出一根新的闇柱。a、b 是兩個錨點，anchorSurfaceA 是第一個錨點所在的牆（柱子會忽略它）。
        /// </summary>
        public static DarkPillar Create(Vector3 a, Vector3 b, Collider anchorSurfaceA,
            DarkPillarSettings settings, Material material, string name)
        {
            GameObject root = new GameObject(name);
            DarkPillar pillar = root.AddComponent<DarkPillar>();
            pillar.Init(a, b, anchorSurfaceA, settings, material);
            return pillar;
        }

        private void Init(Vector3 a, Vector3 b, Collider surfaceA, DarkPillarSettings s, Material material)
        {
            settings = s;
            anchorSurfaceA = surfaceA;
            StartPoint = a;
            EndPoint = b;
            Vector3 delta = b - a;
            TargetLength = delta.magnitude;
            Axis = delta / Mathf.Max(TargetLength, 0.0001f);
            Vector3 up = Mathf.Abs(Axis.y) > 0.99f ? Vector3.forward : Vector3.up;
            rotation = Quaternion.LookRotation(Axis, up);

            transform.SetPositionAndRotation(a, rotation);

            // 柱身：固定的碰撞體，跟著前端往前長。
            shaftCollider = gameObject.AddComponent<BoxCollider>();

            // 前端：運動學剛體，往前推東西。
            tipObject = new GameObject("Tip");
            tipObject.transform.SetParent(transform, false);
            tipCollider = tipObject.AddComponent<BoxCollider>();
            tipCollider.size = new Vector3(s.thickness, s.thickness, s.tipLength);
            tipBody = tipObject.AddComponent<Rigidbody>();
            tipBody.isKinematic = true;
            tipBody.useGravity = false;
            tipBody.interpolation = RigidbodyInterpolation.Interpolate;
            tipBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            // 看得到的部分：一個沒有碰撞體的方塊。
            GameObject visualObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visualObject.name = "Visual";
            Collider visualCollider = visualObject.GetComponent<Collider>();
            visualCollider.enabled = false;
            Destroy(visualCollider);
            visualObject.transform.SetParent(transform, false);
            if (material != null) visualObject.GetComponent<Renderer>().sharedMaterial = material;
            visual = visualObject.transform;

            Length = Mathf.Min(s.tipLength, TargetLength);
            State = PillarState.Growing;
            ApplyGeometry(true);
        }

        private void FixedUpdate()
        {
            if (State != PillarState.Growing) return;

            float dt = Time.fixedDeltaTime;
            float remaining = TargetLength - Length;
            if (remaining <= 0.001f)
            {
                Finish(false);
                return;
            }

            float step = Mathf.Min(settings.growSpeed * dt, remaining);

            // 1. 前面多遠會撞到推不動的東西（牆、別根闇柱、第二個錨點那面牆）。
            float staticGap = FindStaticGap(remaining);
            if (staticGap <= 0.005f)
            {
                Finish(remaining > 0.05f);
                return;
            }

            float allowed = Mathf.Min(step, staticGap - Gap);

            // 2. 夾在前端和牆之間的東西：能碾碎就碾碎，不能就停下來等。
            if (!float.IsPositiveInfinity(staticGap))
            {
                allowed = HandleSqueeze(staticGap, allowed);
            }

            // 3. 玩家擋在前面就推開；推不開就不前進。
            if (allowed > 0f) allowed = PushCharacters(allowed);

            if (allowed > 0.0001f)
            {
                Length += allowed;
                stallTimer = 0f;
                ApplyGeometry(false);
            }
            else
            {
                stallTimer += dt;
                if (stallTimer >= settings.stallTimeout) Finish(true);
            }
        }

        /// <summary>讓柱子崩掉（超過上限時由 DarkPillarCaster 呼叫）。</summary>
        public void Collapse()
        {
            if (State == PillarState.Collapsing) return;
            State = PillarState.Collapsing;

            // 先關掉碰撞，避免崩的時候還頂著東西。
            if (shaftCollider != null) shaftCollider.enabled = false;
            if (tipObject != null) Destroy(tipObject);
            tipObject = null;

            Collapsed?.Invoke(this);
            StartCoroutine(CollapseRoutine());
        }

        private IEnumerator CollapseRoutine()
        {
            Vector3 startScale = visual.localScale;
            float duration = settings.collapseDuration;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = 1f - Mathf.Clamp01(t / duration);
                visual.localScale = new Vector3(startScale.x * k, startScale.y * k, startScale.z);
                yield return null;
            }
            Destroy(gameObject);
        }

        private void Finish(bool stoppedEarly)
        {
            if (State != PillarState.Growing) return;
            State = PillarState.Finished;
            StoppedEarly = stoppedEarly;

            // 長完就不需要會推東西的前端了，整根變成固定的地形。
            if (tipObject != null) Destroy(tipObject);
            tipObject = null;
            ApplyGeometry(false);

            Finished?.Invoke(this);
        }

        // ---------- 檢查前方 ----------

        private Vector3 TipCenter(float length) => StartPoint + Axis * (length - settings.tipLength * 0.5f);
        private Vector3 TipFront(float length) => StartPoint + Axis * length;

        private Vector3 CrossHalf(float depth, float shrink)
        {
            float h = settings.thickness * 0.5f * shrink;
            return new Vector3(h, h, depth * 0.5f);
        }

        /// <summary>前端還能往前走多遠才會碰到推不動的東西。前面沒有就回傳無限大。</summary>
        private float FindStaticGap(float remaining)
        {
            int n = Physics.BoxCastNonAlloc(TipCenter(Length), CrossHalf(settings.tipLength, CastShrink), Axis,
                HitBuffer, rotation, remaining + 0.02f, settings.collisionMask, QueryTriggerInteraction.Ignore);

            float best = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                RaycastHit hit = HitBuffer[i];
                Collider col = hit.collider;
                if (col == null || IsOwn(col) || col == anchorSurfaceA) continue;
                if (hit.distance <= 0f) continue;       // 一開始就重疊的不算，避免卡死
                if (IsMovable(col)) continue;            // 推得動的東西另外處理
                if (hit.distance < best) best = hit.distance;
            }
            return best;
        }

        /// <summary>處理夾在前端和牆之間的東西，回傳這一步還能前進多少。</summary>
        private float HandleSqueeze(float staticGap, float allowed)
        {
            float zoneLength = staticGap;
            Vector3 front = TipFront(Length);
            Vector3 center = front + Axis * (zoneLength * 0.5f);
            int n = Physics.OverlapBoxNonAlloc(center, CrossHalf(zoneLength, CastShrink), OverlapBuffer, rotation,
                settings.collisionMask, QueryTriggerInteraction.Ignore);

            float spaceAfterStep = staticGap - allowed;

            for (int i = 0; i < n; i++)
            {
                Collider col = OverlapBuffer[i];
                if (col == null || IsOwn(col) || col == anchorSurfaceA) continue;
                if (crushedColliders.Contains(col)) continue;
                if (!IsMovable(col)) continue;

                float extent = ExtentAlongAxis(col.bounds);
                if (extent <= spaceAfterStep + settings.crushTolerance) continue; // 還塞得下，繼續推

                if (col is CharacterController)
                {
                    // 玩家被夾在柱子和牆之間：不碾碎，停下來。
                    return 0f;
                }

                IDarkPillarCrushable crushable = col.GetComponentInParent<IDarkPillarCrushable>();
                if (crushable != null && crushable.CanBeCrushed)
                {
                    Crush(crushable);
                    continue;
                }

                // 推不動、也不能碾碎的東西：停下來。
                return 0f;
            }
            return allowed;
        }

        private void Crush(IDarkPillarCrushable crushable)
        {
            Component component = crushable as Component;
            GameObject target = component != null ? component.gameObject : null;
            if (target != null)
            {
                foreach (Collider c in target.GetComponentsInChildren<Collider>()) crushedColliders.Add(c);
            }

            crushable.OnCrushedByPillar(this);
            Crushed?.Invoke(this, target);
        }

        /// <summary>把擋在前端前面的角色（玩家）推開。推不開就回傳 0。</summary>
        private float PushCharacters(float allowed)
        {
            Vector3 nextCenter = TipCenter(Length + allowed);
            Vector3 half = CrossHalf(settings.tipLength, 1f);

            int n = Physics.OverlapBoxNonAlloc(nextCenter, half, OverlapBuffer, rotation,
                settings.collisionMask, QueryTriggerInteraction.Ignore);

            // 先抄出來，因為下面檢查重疊時會重用同一個暫存陣列。
            CharactersInTheWay.Clear();
            for (int i = 0; i < n; i++)
            {
                if (OverlapBuffer[i] is CharacterController found) CharactersInTheWay.Add(found);
            }

            foreach (CharacterController cc in CharactersInTheWay)
            {

                // 往下長的柱子不把玩家往地板裡推，只往水平方向推。
                Vector3 dir = Axis;
                if (dir.y < 0f) dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) return 0f; // 從正上方壓下來：推不開，停住
                dir.Normalize();

                float along = Mathf.Max(Vector3.Dot(dir, Axis), 0.3f);
                bool cleared = false;
                for (int tries = 0; tries < 4 && !cleared; tries++)
                {
                    cc.Move(dir * (allowed / along + 0.01f));
                    cleared = !Overlaps(cc, nextCenter, half);
                }
                if (!cleared) return 0f;
            }
            return allowed;
        }

        private bool Overlaps(Collider target, Vector3 center, Vector3 half)
        {
            int n = Physics.OverlapBoxNonAlloc(center, half, OverlapBuffer, rotation,
                settings.collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (OverlapBuffer[i] == target) return true;
            }
            return false;
        }

        private float ExtentAlongAxis(Bounds b)
        {
            Vector3 s = b.size;
            return Mathf.Abs(Axis.x) * s.x + Mathf.Abs(Axis.y) * s.y + Mathf.Abs(Axis.z) * s.z;
        }

        private bool IsOwn(Collider col) => col.transform == transform || col.transform.IsChildOf(transform);

        /// <summary>推得動的東西：玩家、會動的剛體、之後的敵人。</summary>
        private static bool IsMovable(Collider col)
        {
            if (col is CharacterController) return true;
            Rigidbody rb = col.attachedRigidbody;
            if (rb != null && !rb.isKinematic) return true;
            return col.GetComponentInParent<IDarkPillarCrushable>() != null;
        }

        // ---------- 外型 ----------

        private void ApplyGeometry(bool teleportTip)
        {
            float t = settings.thickness;

            // 柱身：從牆裡一點點到前端後面。長完之後到尾。
            float shaftEnd = State == PillarState.Growing ? Length - settings.tipLength : Length;
            float shaftDepth = shaftEnd + Embed;
            if (shaftDepth > 0.01f)
            {
                shaftCollider.enabled = true;
                shaftCollider.size = new Vector3(t, t, shaftDepth);
                shaftCollider.center = new Vector3(0f, 0f, (shaftEnd - Embed) * 0.5f);
            }
            else
            {
                shaftCollider.enabled = false;
            }

            // 前端
            if (tipObject != null)
            {
                Vector3 tipCenter = TipCenter(Length);
                if (teleportTip)
                {
                    tipObject.transform.SetPositionAndRotation(tipCenter, rotation);
                    tipBody.position = tipCenter;
                    tipBody.rotation = rotation;
                }
                else
                {
                    tipBody.MovePosition(tipCenter);
                }
            }

            // 看得到的方塊
            visual.localPosition = new Vector3(0f, 0f, (Length - Embed) * 0.5f);
            visual.localRotation = Quaternion.identity;
            visual.localScale = new Vector3(t, t, Length + Embed);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(StartPoint, EndPoint);
            Gizmos.DrawWireSphere(StartPoint, 0.1f);
            Gizmos.DrawWireSphere(EndPoint, 0.1f);
        }
    }
}
