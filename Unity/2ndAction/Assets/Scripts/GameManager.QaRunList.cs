#if UNITY_EDITOR || DEVELOPMENT_BUILD
// 開発版だけ: 試験がカードの効果を直接付けた時(ApplyCardEffectsStacked)、RUN BUILD HUD の欄にも「取ったカード」として並べる。
//  効果は付けない(一覧 upgradeHistory だけ)。Lv の数だけ並べる = GetRunCardLevel が Lv を返す
public partial class GameManager
{
    public void QaSetRunCardList(params (string id, int lv)[] cards)
    {
        upgradeHistory.Clear();
        foreach (var c in cards)
        {
            var d = CardDatabase.FindById(c.id) ?? CardDatabase.FindBaseById(c.id);
            if (d != null) for (int i = 0; i < c.lv; i++) upgradeHistory.Add(d);
        }
    }
}
#endif
