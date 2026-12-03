using System.Collections.Generic;
using UnityEngine;

// 2026-12-03 マスター依頼③: JOIN のカードの効果(属性・状態異常・カードの追加攻撃・押しのけ・敵の弾消し)を HOST の本物の敵へ届ける。
//
// それまで: 敵/ボスの HP と状態は HOST だけが持ち、JOIN から HOST へ届くのは「命中のダメージの値」だけだった。
//   JOIN の端末では属性(ElementSystem)・カードの追加攻撃(CardProcs)・WARD ORBIT の弾消し・群れの抜け道の押しのけが
//   「HP を持つ端末だけ」の条件で止まり、HOST も JOIN のカードを知らないので、JOIN の属性/状態異常は一切起きなかった(2026-10-04 からの課題)。
//
// いま: JOIN は自分のカードの判定を、自分の端末の敵の写し(パペット)に対して今までと同じコードで行う(確率・Lv・重ねがけ・凍結の数え・
//   炎上の継続の時間 は JOIN の端末で決まる)。敵を変える「結果」だけを HOST へ送り、HOST が範囲を確かめて本物の敵へ掛ける:
//   ・静かなダメージ(継続ダメージ/落雷/衝撃波/追撃など ElementSystem.DealQuiet)→ HitQuiet。0.1 秒ごとに敵×属性ごとにまとめる。
//     撃破/ラストヒットは送った JOIN の人(NetCombat.ResolveAttacker の上書き)
//   ・行動を遅く/止める(冷気・凍結・雷の一瞬の停止)→ HitControl。HOST の本物の ElementStatus に入れ、HOST から全員へ見た目が配られる
//   ・押す/引く(竜巻の引き寄せ・HORDE PATH の押しのけ)→ HitPush。HOST で押せる雑魚だけ・1回の距離に上限
//   ・敵の弾を消す(WARD ORBIT)→ NetAttackSync の ReqErase。HOST で弾の種類と、その人の分身からの距離を確かめる
//   ・回復(吸収/出血)は今までの JOIN の回復の申告(NetMatch.RequestHeal)
// 見た目(炎上/出血の色)は送った JOIN の画面に出る。ほかの人の画面には、HOST が掛けた冷気/凍結だけが出る(炎上/出血は JOIN の端末の継続ダメージ)。
// 開発版の -joinProcLegacy 1 で以前の動き(JOIN はダメージだけ)に戻して比べられる
public static class NetCardProxy
{
    public static bool Enabled = true;
    public static bool JoinSide => NetRunLauncher.IsMultiplayerRun && NetSession.IsActive && !NetCombat.Authority && NetCombat.Replica;
    public static bool Active => Enabled && JoinSide;

    public enum Control : byte { Chill = 1, Freeze = 2, Shock = 3, Stagger = 4 } // 4: 2026-12-04 依頼H(版 23)カードの BREAK

    // HOST の上限(JOIN が送る値は信じない)
    public const float MaxCardStagger = 0.5f; // 1回のカードの BREAK(ゲージの割合。SHATTER STRIKE / JUDGMENT BOLT の Lv9 より少し上)
    public static int StaggerSent, HostStagger; // 確認用
    public static void SendStagger(Component puppet, float fraction)
    {
        int id = NetIdOf(puppet);
        if (id == 0 || fraction <= 0f) return;
        if (NetCombat.RequestControl(id, (byte)Control.Stagger, fraction, 0f)) StaggerSent++; else SkippedDead++;
    }
    public const float MaxChillSlow = 0.85f, MaxChillSeconds = 8f, MaxFreezeSeconds = 5f, MaxShockSeconds = 0.6f;
    public const float MaxPushPerRequest = 1.6f;   // 竜巻の引き寄せ(Lv9 0.61m)・HORDE PATH(1.2m)より少し上
    public const float EraseReachSlack = 3.0f;     // WARD ORBIT の届く距離(2.4m)+ 分身の位置の遅れ
    public const int MaxProxyPerSecond = 150;      // 1人の結果の要求(命中の要求 90/秒 とは別の数え)

    // 確認用(JOIN が送った数 / HOST が掛けた数)
    public static int QuietSent, ControlSent, PushSent, EraseSent;
    public static int SkippedDead; // JOIN: HOST の撃破の確定を受けた後の結果(送らない。継続ダメージの残り等)
    public static long QuietDamageSent;
    public static int HostQuiet, HostControl, HostPush, HostErase, HostRejected;
    public static int HostStale;
    public static int HostFromDown; // HOST: 送った人が倒れている/脱落(命中と同じく受けない) // HOST: 届いた時にはもう倒れていた敵(通信の遅れの間の継続ダメージ等。掛けない = 正しい)
    public static long HostQuietDamage;
    public static void ResetCounters() { QuietSent = ControlSent = PushSent = EraseSent = SkippedDead = 0; QuietDamageSent = 0; HostQuiet = HostControl = HostPush = HostErase = HostRejected = HostStale = HostFromDown = 0; HostQuietDamage = 0; pending.Clear(); lastControl.Clear(); }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void DevArgs()
    {
        var a = QaArgs.All;
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-joinProcLegacy" && a[i + 1] != "0") Enabled = false;
    }
#endif

    // ---------------------------------------------------------------- 写し(パペット)
    public static bool IsPuppet(Component c)
    {
        switch (c)
        {
            case EnemyController e: return e.NetReplica;
            case WildBossBase b: return b.NetPuppet;
            case DragonController d: return d.NetPuppet;
            case MajinController m: return m.NetPuppet;
        }
        return false;
    }
    // JOIN: 写しが生きているか(HOST の撃破の確定が届くまで)
    public static bool PuppetAlive(Component c)
    {
        if (c == null || !c.gameObject.activeInHierarchy) return false;
        switch (c)
        {
            case EnemyController e: return e.NetReplica && !e.IsDying;
            case WildBossBase b: return b.NetPuppet && !b.IsDead;
            case DragonController d: return d.NetPuppet && !d.IsDead;
            case MajinController m: return m.NetPuppet && !m.IsDead;
        }
        return false;
    }
    static int NetIdOf(Component c)
    {
        switch (c)
        {
            case EnemyController e: return e.NetId;
            case WildBossBase b: return b.NetId;
            case DragonController d: return d.NetId;
            case MajinController m: return m.NetId;
        }
        return 0;
    }
    public static bool Routes(Component c) => Active && c != null && IsPuppet(c);

    // ---------------------------------------------------------------- JOIN: 送る
    static readonly Dictionary<(int, byte), int> pending = new Dictionary<(int, byte), int>();
    static float flushAt;

    public static void Quiet(Component puppet, int dmg, ElementType element)
    {
        int id = NetIdOf(puppet);
        if (id == 0 || dmg <= 0) return;
        var k = (id, (byte)element);
        pending.TryGetValue(k, out int v);
        pending[k] = v + dmg;
    }

    // NetCombat.LateUpdate(JOIN)から: 0.1 秒ごとにまとめて送る
    public static void Tick()
    {
        if (pending.Count == 0 || Time.unscaledTime < flushAt) return;
        flushAt = Time.unscaledTime + 0.1f;
        foreach (var kv in pending)
        {
            if (NetCombat.RequestQuiet(kv.Key.Item1, kv.Value, kv.Key.Item2)) { QuietSent++; QuietDamageSent += kv.Value; }
            else SkippedDead++;
        }
        pending.Clear();
    }

    // 同じ敵・同じ種類は 0.25 秒に 1 回まで(時間/強さが前より大きい時は送る)
    static readonly Dictionary<(int, byte), (float at, float slow, float sec)> lastControl = new Dictionary<(int, byte), (float, float, float)>();
    public static void SendControl(Component puppet, Control kind, float slow, float seconds)
    {
        int id = NetIdOf(puppet);
        if (id == 0 || seconds <= 0f) return;
        var k = (id, (byte)kind);
        float now = Time.time;
        if (lastControl.TryGetValue(k, out var lc) && now - lc.at < 0.25f && slow <= lc.slow + 0.01f && seconds <= lc.sec - (now - lc.at) + 0.05f) return;
        if (lastControl.Count > 256) lastControl.Clear();
        lastControl[k] = (now, slow, seconds);
        if (NetCombat.RequestControl(id, (byte)kind, slow, seconds)) ControlSent++; else SkippedDead++;
    }

    public static void Push(Component puppet, float dx)
    {
        int id = NetIdOf(puppet);
        if (id == 0 || Mathf.Abs(dx) < 0.02f) return;
        if (NetCombat.RequestPush(id, dx)) PushSent++; else SkippedDead++;
    }

    // ---------------------------------------------------------------- HOST: 掛ける(NetCombat.OnHitRequest から。送った人は確認済み)
    public static void HostApplyQuiet(Component real, int attacker, int dmg, ElementType element)
    {
        if (real == null || !ElementSystem.IsAlive(real)) { HostRejected++; return; }
        HostQuiet++; HostQuietDamage += dmg;
        NetCombat.BeginQuietAttacker(attacker);
        try { ElementSystem.DealQuietCore(real, dmg, element); }
        finally { NetCombat.EndQuietAttacker(); }
    }

    public static void HostApplyControl(Component real, byte kind, float slow, float seconds)
    {
        if (real == null || !ElementSystem.IsAlive(real) || !NetSecurity.Finite(slow) || !NetSecurity.Finite(seconds)) { HostRejected++; return; }
        if ((Control)kind == Control.Stagger)
        {
            if (real is EnemyController) { HostRejected++; return; }
            ElementSystem.AddCardStagger(real, Mathf.Clamp(slow, 0f, MaxCardStagger)); HostStagger++; HostControl++;
            return;
        }
        var st = ElementStatus.For(real);
        if (st == null) { HostRejected++; return; }
        switch ((Control)kind)
        {
            case Control.Chill: st.ApplyRemoteChill(Mathf.Clamp(slow, 0f, MaxChillSlow), Mathf.Clamp(seconds, 0f, MaxChillSeconds)); break;
            case Control.Freeze: st.ApplyRemoteFreeze(Mathf.Clamp(seconds, 0f, MaxFreezeSeconds)); break;
            case Control.Shock: st.AddShock(Mathf.Clamp(seconds, 0f, MaxShockSeconds)); break;
            default: HostRejected++; return;
        }
        HostControl++;
    }

    public static void HostApplyPush(Component real, float dx)
    {
        if (!(real is EnemyController e) || !ElementSystem.IsAlive(e) || !NetSecurity.Finite(dx)) { HostRejected++; return; }
        if (e.bonus != null || e.WantedBounty > 0 || !e.hitKnockbackEnabled || e.GetComponent<DecisionEnemy>() != null) { HostRejected++; return; } // イベント/押されない敵(1人用と同じ)
        e.transform.position += new Vector3(Mathf.Clamp(dx, -MaxPushPerRequest, MaxPushPerRequest), 0f, 0f);
        HostPush++;
    }

    public static string Summary() =>
        $"join[quiet={QuietSent}/{QuietDamageSent} control={ControlSent} push={PushSent} erase={EraseSent} skippedDead={SkippedDead}] host[quiet={HostQuiet}/{HostQuietDamage} control={HostControl} push={HostPush} erase={HostErase} rejected={HostRejected} stale={HostStale} fromDown={HostFromDown}] enabled={Enabled}";
}
