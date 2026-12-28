using UnityEngine;

namespace Dreamwalker
{
    /// <summary>
    /// 滑鼠視角：左右轉動整個玩家，上下只轉攝影機。
    /// 開始時鎖住滑鼠；按 Esc 放開，點一下畫面再鎖回去。
    /// 之後做闇柱時，用 LookRay 或 TryGetLookHit 找準星對著的牆。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(PlayerInputReader))]
    public class MouseLook : MonoBehaviour
    {
        [Header("攝影機")]
        [Tooltip("玩家底下的攝影機。空著的話會自動找子物件裡的 Camera。")]
        [SerializeField] private Transform cameraTransform;

        [Header("靈敏度")]
        [Tooltip("滑鼠每移動 1 像素轉幾度。太快就調小，太慢就調大。")]
        [SerializeField] private float sensitivity = 0.12f;
        [SerializeField] private bool invertY = false;

        [Header("上下看的角度限制")]
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        [Header("滑鼠鎖定")]
        [SerializeField] private bool lockCursorOnStart = true;

        [Header("準星射線（之後給闇柱用）")]
        [SerializeField] private float lookRayDistance = 50f;
        [SerializeField] private LayerMask lookRayMask = ~0;
        [SerializeField] private bool showCrosshair = true;

        private PlayerInputReader input;
        private float pitch;
        private int framesToSkip;

        public Transform CameraTransform => cameraTransform;
        public bool IsCursorLocked => Cursor.lockState == CursorLockMode.Locked;

        /// <summary>
        /// 滑鼠最近一次被鎖住是第幾格畫面。點畫面重新鎖滑鼠的那一下，
        /// 闇柱腳本用它判斷「這一下是在鎖滑鼠，不是在丟錨點」。
        /// </summary>
        public int LockedFrame { get; private set; } = -1;

        /// <summary>從攝影機往正前方的射線。</summary>
        public Ray LookRay => new Ray(cameraTransform.position, cameraTransform.forward);

        /// <summary>
        /// 準星對著的東西。射線從玩家身體裡出發，不會打到玩家自己的 CharacterController。
        /// </summary>
        public bool TryGetLookHit(out RaycastHit hit)
        {
            return Physics.Raycast(LookRay, out hit, lookRayDistance, lookRayMask, QueryTriggerInteraction.Ignore);
        }

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();

            if (cameraTransform == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraTransform = cam.transform;
            }

            if (cameraTransform == null)
            {
                Debug.LogError("沉夢行者 MouseLook：找不到攝影機。請把 Camera 放在 Player 底下，或拖進 Camera Transform 欄位。", this);
                enabled = false;
                return;
            }

            // 從攝影機現在的角度開始，避免一開場就跳一下。
            pitch = Mathf.DeltaAngle(0f, cameraTransform.localEulerAngles.x);
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        private void Start()
        {
            if (lockCursorOnStart) SetCursorLocked(true);
        }

        private void Update()
        {
            if (input.ReleaseCursorPressed)
            {
                SetCursorLocked(false);
            }
            else if (!IsCursorLocked && input.PrimaryPressed)
            {
                SetCursorLocked(true);
            }

            if (!IsCursorLocked) return;

            // 剛鎖定的那一格，滑鼠位移常常會突然很大，跳過它。
            if (framesToSkip > 0)
            {
                framesToSkip--;
                return;
            }

            Vector2 delta = input.LookDelta * sensitivity;

            // 左右：轉整個玩家，這樣 WASD 的「前方」會跟著視角走。
            transform.Rotate(0f, delta.x, 0f, Space.Self);

            // 上下：只轉攝影機。
            pitch += invertY ? delta.y : -delta.y;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        public void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
            if (locked)
            {
                framesToSkip = 1;
                LockedFrame = Time.frameCount;
            }
        }

        private void OnGUI()
        {
            if (IsCursorLocked)
            {
                if (!showCrosshair) return;
                const float size = 4f;
                Rect r = new Rect(Screen.width * 0.5f - size * 0.5f, Screen.height * 0.5f - size * 0.5f, size, size);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
            }
            else
            {
                // 用英文，避免有些電腦的預設字型顯示不出中文。
                GUI.Label(new Rect(10f, 10f, 400f, 24f), "Click the game view to look around (Esc to release)");
            }
        }
    }
}
