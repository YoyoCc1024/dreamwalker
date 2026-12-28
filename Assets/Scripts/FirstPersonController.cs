using UnityEngine;

namespace Dreamwalker
{
    /// <summary>
    /// 第一人稱移動：WASD 走、Shift 跑、空白鍵跳、重力和地面檢查。
    /// 用 CharacterController，不用 Rigidbody，所以不會被物理推來推去。
    /// 「前方」跟著 MouseLook 轉的方向走。
    /// 玩家物件的 Scale 請保持 (1, 1, 1)，不然速度和高度會跟著被縮放。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputReader))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("走路（公尺 / 秒）")]
        [SerializeField] private float walkSpeed = 3.5f;
        [SerializeField] private bool allowSprint = true;
        [SerializeField] private float sprintSpeed = 6f;
        [Tooltip("起步有多快達到全速。數字小，起步就慢、像在濃墨裡走。")]
        [SerializeField] private float acceleration = 20f;
        [Tooltip("放開按鍵後多快停下。數字小，停下前會滑一段。")]
        [SerializeField] private float deceleration = 25f;
        [Tooltip("在空中還能控制多少（0 = 完全不能轉向，1 = 跟地上一樣）。")]
        [Range(0f, 1f)]
        [SerializeField] private float airControl = 0.3f;

        [Header("跳躍與重力")]
        [SerializeField] private bool allowJump = true;
        [Tooltip("跳多高（公尺）。")]
        [SerializeField] private float jumpHeight = 1.1f;
        [Tooltip("重力，要是負數。現實大約是 -9.81，遊戲常用更重一點的手感。")]
        [SerializeField] private float gravity = -20f;
        [Tooltip("最快的下墜速度。")]
        [SerializeField] private float maxFallSpeed = 40f;
        [Tooltip("站在地上時輕輕往下壓，下坡時才不會一直彈起來。")]
        [SerializeField] private float groundStickSpeed = 2f;

        [Header("地面檢查")]
        [Tooltip("腳底往下多遠內有東西就算站在地上。")]
        [SerializeField] private float groundCheckDistance = 0.1f;
        [SerializeField] private LayerMask groundMask = ~0;

        private CharacterController controller;
        private PlayerInputReader input;
        private Vector3 horizontalVelocity;
        private float verticalVelocity;

        /// <summary>這一格是否站在地上。</summary>
        public bool IsGrounded { get; private set; }

        /// <summary>現在的速度（水平 + 垂直）。</summary>
        public Vector3 Velocity => horizontalVelocity + Vector3.up * verticalVelocity;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            input = GetComponent<PlayerInputReader>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            CheckGround();

            // 想走的方向（只有水平，因為 MouseLook 只讓玩家左右轉）。
            Vector2 move = input.Move;
            Vector3 wishDir = transform.right * move.x + transform.forward * move.y;
            wishDir.y = 0f;
            wishDir = Vector3.ClampMagnitude(wishDir, 1f);

            float targetSpeed = (allowSprint && input.SprintHeld) ? sprintSpeed : walkSpeed;
            Vector3 targetVelocity = wishDir * targetSpeed;

            float rate = wishDir.sqrMagnitude > 0.0001f ? acceleration : deceleration;
            if (!IsGrounded) rate *= airControl;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, rate * dt);

            // 重力與跳躍。
            if (IsGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -groundStickSpeed;
            }

            if (allowJump && IsGrounded && input.JumpPressed)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                IsGrounded = false;
            }

            verticalVelocity += gravity * dt;
            if (verticalVelocity < -maxFallSpeed) verticalVelocity = -maxFallSpeed;

            CollisionFlags flags = controller.Move(Velocity * dt);

            // 頭撞到天花板就停止往上。
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            {
                verticalVelocity = 0f;
            }
        }

        private void CheckGround()
        {
            // 往上衝的時候不算站在地上，避免剛起跳就被當成落地。
            if (verticalVelocity > 0.1f)
            {
                IsGrounded = false;
                return;
            }

            if (controller.isGrounded)
            {
                IsGrounded = true;
                return;
            }

            // 從膠囊底部的球心往下掃一顆小一點的球。
            // 這顆球一開始就在玩家自己的膠囊裡，Unity 不會把自己算成地面。
            float radius = controller.radius * 0.9f;
            Vector3 bottomSphere = transform.position + controller.center
                                   + Vector3.down * (controller.height * 0.5f - controller.radius);
            float distance = (controller.radius - radius) + controller.skinWidth + groundCheckDistance;

            IsGrounded = Physics.SphereCast(bottomSphere, radius, Vector3.down, out _, distance,
                groundMask, QueryTriggerInteraction.Ignore);
        }
    }
}
