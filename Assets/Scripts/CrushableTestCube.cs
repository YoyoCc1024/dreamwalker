using System.Collections;
using UnityEngine;

namespace Dreamwalker
{
    /// <summary>
    /// 測試用：會被闇柱碾碎的方塊，代替還沒做的敵人。
    /// 被夾在闇柱和牆之間就會壓扁消失。
    /// 之後做敵人時，敵人腳本照這個樣子實作 IDarkPillarCrushable 就好。
    /// </summary>
    public class CrushableTestCube : MonoBehaviour, IDarkPillarCrushable
    {
        [Tooltip("取消勾選的話，闇柱夾到它就會停住，不會碾碎（像打不死的敵人）。")]
        [SerializeField] private bool canBeCrushed = true;
        [SerializeField] private float squashDuration = 0.25f;

        private bool crushed;

        public bool CanBeCrushed => canBeCrushed && !crushed;

        public void OnCrushedByPillar(DarkPillar pillar)
        {
            if (crushed) return;
            crushed = true;

            // 先關掉碰撞，柱子才不會一直頂著它。
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = true;

            StartCoroutine(Squash(pillar != null ? pillar.Axis : Vector3.forward));
        }

        private IEnumerator Squash(Vector3 axis)
        {
            // 沿著柱子的方向壓扁，再消失。
            Vector3 localAxis = transform.InverseTransformDirection(axis);
            localAxis = new Vector3(Mathf.Abs(localAxis.x), Mathf.Abs(localAxis.y), Mathf.Abs(localAxis.z));
            Vector3 start = transform.localScale;
            float t = 0f;
            while (t < squashDuration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / squashDuration);
                Vector3 squash = Vector3.one - localAxis * (0.9f * k);
                transform.localScale = Vector3.Scale(start, squash);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
