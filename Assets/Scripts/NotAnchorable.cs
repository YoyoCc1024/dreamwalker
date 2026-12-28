using UnityEngine;

namespace Dreamwalker
{
    /// <summary>
    /// 掛在不能丟闇柱錨點的東西上（例如地板、之後的敵人或某些特別的牆）。
    /// 掛在父物件上時，底下的子物件也都不能丟。
    /// </summary>
    [DisallowMultipleComponent]
    public class NotAnchorable : MonoBehaviour
    {
    }
}
