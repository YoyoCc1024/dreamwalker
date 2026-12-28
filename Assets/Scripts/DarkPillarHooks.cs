namespace Dreamwalker
{
    /// <summary>
    /// 會被闇柱碾碎的東西（之後的敵人）掛上這個介面。
    /// 有這個介面的東西也不能丟錨點上去（設計單：錨點不能丟在敵人身上）。
    /// </summary>
    public interface IDarkPillarCrushable
    {
        /// <summary>
        /// 現在能不能被碾碎。回傳 false（例如之後的 Boss）時，
        /// 闇柱把它夾在牆上就會停住，不會碾碎它。
        /// </summary>
        bool CanBeCrushed { get; }

        /// <summary>
        /// 被闇柱夾在柱子和牆之間、碾碎時呼叫一次。
        /// 這裡要自己把碰撞體關掉或把物件刪掉，不然柱子會一直頂著它。
        /// </summary>
        void OnCrushedByPillar(DarkPillar pillar);
    }

    /// <summary>
    /// 之後的理智系統掛在玩家身上、實作這個介面，放闇柱時就會來扣理智。
    /// 玩家身上沒有任何東西實作它的話，放闇柱不花任何東西。
    /// </summary>
    public interface IDarkPillarCostPayer
    {
        /// <summary>
        /// 付得起就扣掉並回傳 true；付不起回傳 false，這根闇柱就不會放出來。
        /// </summary>
        bool TryPayPillarCost(float amount);
    }
}
