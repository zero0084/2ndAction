using UnityEngine;

// 2026-12-01(マスター決定・試作): ラスダンの敵の攻撃を少し強くする(LastDungeonBossTuning.enemyAttackMul、試作 1.1)。
//  ・HP の点数(ハート1つ = 10)で掛けて四捨五入する(10 → 11 / 20 → 22 / 30 → 33)。ハート単位へ丸めないので、
//    1 回の被弾で変化が消えたり、急に倍(ハート1つ → 2つ)になったりしない。HP の表示はハートの端数を描ける
//  ・対象は敵の攻撃だけ(雑魚の接触/近接、ボスの部位/弾/技、三姉妹、空からの攻撃、マルチの JOIN が受けた共有の攻撃)。
//    落下・障害物・地形の壁・天井の針、名前の分からない出どころは変えない
//  ・入口は 2 つだけ: GameManager.TryDamagePlayer(ソロ/HOST 自身)と NetMatch.ApplyHostDamage(JOIN の被弾を HOST が確定)。
//    1 回の被弾はどちらか一方しか通らないので、二重に掛からない
//  ・ボスの HP は増やさない(走るテンポとボス戦の長さを保つ)
public static class LastDungeonDamage
{
    public static int Applied, Unchanged, Skipped; // 確認用
    public static string LastApplied = "", LastSkipped = "";
    public static float DevMulOverride = -1f; // 開発用(比較): -ldAtkMul 1.0 など

    static readonly string[] EnemyPrefixes =
    {
        "Enemy", "Boss", "WildBoss", "CaveBoss", "Dragon", "SkyStrike", "Majin", "Mech", "Reaper", "Fireball", "Net",
    };

    public static float Mul
    {
        get
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.ActiveRunStageId != BossManager.LastStageId || ArenaMode.Active || TutorialMode.Active) return 1f;
            if (Debug.isDebugBuild && DevMulOverride >= 0f) return DevMulOverride;
            return Mathf.Max(0f, LastDungeonBossTuning.I.enemyAttackMul);
        }
    }

    public static bool IsEnemyAttack(string reason)
    {
        if (string.IsNullOrEmpty(reason)) return false;
        if (reason.StartsWith("HPZero:")) reason = reason.Substring(7);
        foreach (var p in EnemyPrefixes) if (reason.StartsWith(p)) return true;
        return false;
    }

    public static int Apply(int amount, string reason)
    {
        float mul = Mul;
        if (Mathf.Approximately(mul, 1f) || amount <= 0) return amount;
        if (!IsEnemyAttack(reason)) { Skipped++; LastSkipped = reason; return amount; }
        int r = Mathf.Max(1, Mathf.RoundToInt(amount * mul));
        if (r == amount) Unchanged++; else Applied++;
        LastApplied = $"{reason} {amount} -> {r}";
        return r;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void DevArgs()
    {
        var a = QaArgs.All;
        for (int i = 0; i < a.Length - 1; i++)
            if (a[i] == "-ldAtkMul" && float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float m)) DevMulOverride = m;
    }
#endif
}
