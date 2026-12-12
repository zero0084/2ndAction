using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class GameManager : MonoBehaviour
{
    public enum DamageResult { Ignored, Hit, GameOver }

    public static GameManager Instance { get; private set; }

    const string GameTitle = "One More Mile";

    public const string BestDistanceKey = "BestDistance";
    public const string BestTimeKey = "BestTime";
    const string OrientationKey = "PreferredOrientation";
    const string InvincibleKey = "InvincibleMode";
    const string DebugModeKey = "DebugMode";
    const string DeckKey = "DeckCardIds";
    public const string TotalMileKey = "TotalOwnedMile";
    const string CharacterCardSlotsKey = "CharacterCardSlots";
    // キャラクター選択画面(2026-09-12) - 「選択キャラクター=次回NEW RUNで
    // 使用するキャラクター」の永続化キー。CharacterCardSlotsKeyと同じ
    // 「単純なPlayerPrefs文字列1つ」パターン(SetSelectedCharacterの
    // コメント参照)。Active Run/Checkpoint(RunCheckpoint.cs)側にはこの
    // 概念自体が存在しない - Continueは常にそのRunが始まった時点の状態を
    // そのまま復元するだけで、ここを勝手に読み書きすることはない。
    const string SelectedCharacterKey = "SelectedCharacterId";
    // ステージ選択導線追加(2026-09-12) - 「選択ステージ=次回NEW RUNで
    // 出発するステージ」の永続化キー。SelectedCharacterKeyと全く同じ
    // パターン。
    const string SelectedStageKey = "SelectedStageId";

    // The deck the player has built out of their (currently: always-owned -
    // there's no unlock/collection system yet) cards - TriggerLevelUpChoice
    // draws its 3-of-N pool from this. Persisted across runs as a
    // comma-separated list of CardDefinition.cardId strings. DeckEditUI's
    // "owned cards" list is just CardDatabase.AllCards.
    public const int DeckCapacity = 12; // 2026-10-07: 10 → 12(旧デッキはそのまま読み、ホームで1回だけ案内)
    readonly List<string> deckCards = new List<string>();
    public IReadOnlyList<string> DeckCards => deckCards;

    void LoadDeck()
    {
        deckCards.Clear();
        // HasKey (not "did anything actually resolve") is what tells a
        // genuine first run apart from a player who deliberately emptied
        // their deck (DeckEditUI's "全て外す") and had that 0-card deck
        // saved - SaveDeck() always writes the key, even for an empty
        // deck, so a returning player's empty deck must NOT re-trigger the
        // first-run default fill below (0/10 is a valid, persisted choice).
        bool hasSavedDeck = SaveStore.HasKey(DeckKey);
        string saved = SaveStore.GetString(DeckKey, "");
        if (!string.IsNullOrEmpty(saved))
        {
            foreach (string id in saved.Split(','))
            {
                // CardDatabase.FindById filters out any id that no longer
                // exists (e.g. a card removed from the database after this
                // deck was saved), so a stale save can't wedge the deck.
                // 2026-10-30(マスター依頼): 1デッキに同じカード(主カードID。Lv/合成の中身が違っても同じ)は1枚まで。
                //  前の版で入れた重複は、最初の1枚だけ残して2枚目以降を外す(所持カードは消さない。空いた枠は空欄のまま)。
                //  読み込むたびに同じ結果になる(最初の1枚を残すだけ)ので、何度起動してもデッキは変わらない。外した時は1回だけ保存して案内する
                if (!string.IsNullOrEmpty(id) && CardDatabase.FindById(id) != null)
                {
                    int same = DeckIndexOfKind(id);
                    if (same >= 0) { DeckDuplicatesDropped++; Debug.Log($"[Deck] duplicate of the same card removed from the deck: {id} (kept {deckCards[same]})"); }
                    else if (deckCards.Count < DeckCapacity) deckCards.Add(id);
                    else DeckOverflowDropped++; // 上限を超えた分はデッキから外す(カードは所持一覧に残る)
                }
            }
        }

        if (!hasSavedDeck)
        {
            // Genuine first run - defaults to the first DeckCapacity
            // unlocked cards by sortOrder. Unlocked-only so a distance-
            // gated card can't end up in a brand new player's starting
            // deck before they've ever earned it.
            //
            // Home Room UI reconstruction pass, item 8 - Deck can no longer
            // hold more copies of a card than the player actually owns (see
            // AddToDeck/SetDeck below), so this one-time starter fill also
            // grants a matching Lv.1 owned copy for each card it seeds the
            // deck with - otherwise a brand new player's own starting deck
            // would immediately violate that invariant.
            // 初期状態の定義は DefaultSave にまとめてある(2026-10-01)
            foreach (string id in DefaultSave.StartingDeck(DeckCapacity))
            {
                deckCards.Add(id);
                CardInventory.AddCard(id, 1, 1);
            }
            // 2026-10-02 不具合修正: 初期デッキを保存しないままだと、シーンを読み直す(ホームへ戻る)たびにここを通って
            // 初期カードをもう1枚ずつ渡していた(新規インストール/進行の初期化の後、デッキを編集するまで)。1回だけにする。
            SaveDeck();
        }
        DeckPresets.Load(deckCards); // 2026-10-31: デッキのプリセット(初回は今のデッキをプリセット 1 へ)
        DeckCapacityNotice.Check(this, hasSavedDeck);
    }

    public int DeckOverflowDropped { get; private set; } // 読み込みで上限を超えて外した枚数(案内を出す)
    public int DeckDuplicatesDropped { get; private set; } // 読み込みで外した重複(同じカードの2枚目以降)の枚数(案内を出す)

    // 2026-10-30: デッキの「同じカード」= 主カードID。v2キー(Lv/レア度/引き継いだ能力つき)も主カードIDで同じ種類として扱う
    public static string DeckKindOf(string key)
    {
        if (string.IsNullOrEmpty(key)) return key;
        string id = CardMastery.BaseIdOf(key);
        int plus = id.IndexOf('+'); // 旧形式の複合ID("主+副")。通常は起動時の変換で残っていない
        return plus > 0 ? id.Substring(0, plus) : id;
    }
    // デッキの中の同じ種類の位置(無ければ -1)
    public int DeckIndexOfKind(string key)
    {
        string kind = DeckKindOf(key);
        if (string.IsNullOrEmpty(kind)) return -1;
        for (int i = 0; i < deckCards.Count; i++) if (DeckKindOf(deckCards[i]) == kind) return i;
        return -1;
    }
    public bool DeckHasKind(string key) => DeckIndexOfKind(key) >= 0;

    public enum DeckAddResult { Added, Invalid, SameCardInDeck, Full, NoFreeCopy }
    public DeckAddResult LastDeckAddResult { get; private set; } // デッキ編集の案内用(最後の AddToDeck の結果)

    void SaveDeck()
    {
        if (DebugRun.BlocksSave("DeckCardIds")) return;
        SaveStore.SetString(DeckKey, string.Join(",", deckCards));
        DeckPresets.SyncActive(deckCards); // 2026-10-31: 使用中のプリセットも同じ保存で
        SaveStore.Save();
    }

    // 2026-10-30(マスター依頼): 同じカード(主カードIDが同じ。Lv違い/合成違いも含む)は1デッキに1枚まで。
    // もうデッキにあれば入れない(勝手に入れ替えもしない)。入れ替えたい時はデッキの方を外してから入れ直す。
    // 所持枚数/合成素材/カードLv/保管には関係しない(デッキの12枠の中だけの決まり)。ラン中の同じカードの重ね取り(Lvアップ)は別。
    // (2026-09 の「同じカードを複数回デッキに入れられる」仕様はここで廃止)
    // Home Room UI reconstruction pass, item 8 - "実際に所有しているカー
    // ド数を超えて編成できないようにしてください": capacity is no longer
    // the only limit - a card can't be added past however many copies are
    // actually owned (across every level - Deck itself doesn't track
    // level), counting BOTH current Deck slots and Character Card slots
    // using that same cardId as already "spent" against that total (see
    // GetTotalUsedCount).
    public bool AddToDeck(string cardId)
    {
        if (string.IsNullOrEmpty(cardId)) { LastDeckAddResult = DeckAddResult.Invalid; return false; }
        if (DeckHasKind(cardId)) { LastDeckAddResult = DeckAddResult.SameCardInDeck; return false; }
        if (deckCards.Count >= DeckCapacity) { LastDeckAddResult = DeckAddResult.Full; return false; }
        if (GetTotalUsedCount(cardId) >= CardInventory.GetTotalCount(cardId)) { LastDeckAddResult = DeckAddResult.NoFreeCopy; return false; }
        deckCards.Add(cardId);
        LastDeckAddResult = DeckAddResult.Added;
        SaveDeck();
        return true;
    }

    // How many copies of cardId are currently "spent" across Deck and
    // Character Card slots combined - the number AddToDeck/EquipCharacterCard
    // compare against CardInventory.GetTotalCount(cardId) to decide whether
    // one more copy is available.
    public int GetTotalUsedCount(string cardId)
    {
        int count = 0;
        for (int d = 0; d < deckCards.Count; d++) if (deckCards[d] == cardId) count++;
        return count + MaxCharacterSlotUses(cardId, -1);
    }

    // Replaces the whole deck in one shot (DeckEditUI's "おすすめ編成" and
    // "全て外す") - a single SaveDeck() call instead of looping
    // AddToDeck/RemoveFromDeck one at a time. Same invariants AddToDeck
    // enforces one at a time (capped at DeckCapacity, ownership-limited,
    // one copy per card kind - 2026-10-30); an empty cardIds is exactly how "全て
    // 外す" clears the deck to 0/12.
    public void SetDeck(IEnumerable<string> cardIds)
    {
        deckCards.Clear();
        var perCardCount = new Dictionary<string, int>();
        foreach (string id in cardIds)
        {
            if (string.IsNullOrEmpty(id) || deckCards.Count >= DeckCapacity) continue;
            int owned = CardInventory.GetTotalCount(id);
            int charCardUses = MaxCharacterSlotUses(id, -1);
            perCardCount.TryGetValue(id, out int already);
            if (already + charCardUses >= owned) continue; // no more copies of this card left to spend
            if (DeckHasKind(id)) { SetDeckDuplicatesSkipped++; continue; } // 2026-10-30: 同じカードは1デッキに1枚まで(先に来た方を残す)
            perCardCount[id] = already + 1;
            deckCards.Add(id);
        }
        SaveDeck();
    }

    // A 0-card deck is an allowed, explicit player choice (see "0枚デッキ")
    // - TriggerLevelUpChoice already handles an empty pool safely (no card
    // choice screen, run keeps going), so nothing here needs to keep a
    // minimum count anymore.
    public static int SetDeckDuplicatesSkipped; // 確認用: SetDeck(おすすめ編成など)で重複として入れなかった数

    public bool RemoveFromDeck(string cardId)
    {
        bool removed = deckCards.Remove(cardId);
        if (removed) SaveDeck();
        return removed;
    }

    // Home Room UI reconstruction pass, item 11 - the Fusion screen must
    // show EVERY owned stack, including ones partly or fully "spent" on
    // Deck/Character Card slots, with enough info to mark them locked
    // rather than just hiding them. Deck doesn't track level, so its
    // aggregate per-cardId usage is allocated across that cardId's owned
    // stacks in ascending level order (spend the "basic" Lv.1 copies into
    // the Deck first, leaving higher-level copies free for Fusion/Convert/
    // Character Card use) - a simple, deterministic rule rather than exact
    // tracking, since Deck fundamentally doesn't know which specific level
    // it's holding.
    public int GetDeckLockedCountForStack(string cardId, int level)
    {
        int deckCount = 0;
        for (int d = 0; d < deckCards.Count; d++) if (deckCards[d] == cardId) deckCount++;
        // 2026-10-31: 使用中でないプリセットに入っているカードも 1 枚ぶん守る(プリセットは同時に使わないので最大の 1 枚。キャラカード枠と同じ考え方)
        if (deckCount <= 0 && DeckPresets.InInactivePreset(cardId)) deckCount = 1;
        if (deckCount <= 0) return 0;

        var levels = new List<int>();
        foreach (CardInventory.Stack s in CardInventory.Stacks) if (s.cardId == cardId) levels.Add(s.level);
        levels.Sort();

        int remaining = deckCount;
        foreach (int lv in levels)
        {
            int stackCount = CardInventory.GetCount(cardId, lv);
            int consume = Mathf.Min(remaining, stackCount);
            if (lv == level) return consume;
            remaining -= consume;
            if (remaining <= 0) break;
        }
        return 0;
    }

    // Character Card slots reference an exact (cardId, level) pair, so this
    // one is a direct count (no allocation needed, unlike Deck above).
    // キャラカード枠が使っている枚数(どのキャラの枠で使っていても、合成/デッキからは使えない)。
    // キャラ同士は同時に出ないので、キャラごとの使用数の最大(同じ1枚を何人のキャラにも付けられる)。
    public int GetCharacterCardLockedCountForStack(string cardId, int level) => MaxCharacterSlotUses(cardId, level);

    // 今編集/使用しているキャラ(CharacterCardOwnerId)の枠だけの使用数
    public int GetOwnerCharacterCardCountForStack(string cardId, int level)
    {
        int n = 0;
        for (int i = 0; i < CharacterCardSlotCount; i++) if (characterCardIds[i] == cardId && characterCardLevels[i] == level) n++;
        return n;
    }

    // level<0 = Lvを問わない
    int MaxCharacterSlotUses(string cardId, int level)
    {
        int best = 0;
        foreach (var kv in AllCharacterSlots())
        {
            int n = 0;
            for (int i = 0; i < CharacterCardSlotCount; i++)
                if (kv.Value.ids[i] == cardId && (level < 0 || kv.Value.levels[i] == level)) n++;
            best = Mathf.Max(best, n);
        }
        return best;
    }

    // How many copies of this exact (cardId, level) stack are free to
    // Fuse/Convert right now - the stack's owned count minus whatever's
    // locked into Deck/Character Card slots. Clamped at 0 (never negative)
    // even if the two locks together exceed the owned count due to some
    // edge-case desync, so a caller can always trust this as a safe cap.
    public int GetAvailableCountForStack(string cardId, int level)
    {
        int owned = CardInventory.GetCount(cardId, level);
        int locked = GetDeckLockedCountForStack(cardId, level) + GetCharacterCardLockedCountForStack(cardId, level);
        return Mathf.Max(0, owned - locked);
    }

    // ===== Reward/Card Ownership/Gacha/Fusion System Ver.1 - MILE wallet ===== //
    // Persisted total, separate from a run's own provisional total below
    // (RunDistanceMile/RunEnemyMile/RunBossMile/RunMile) per the brief's
    // "できれば今のうちにRunMileとTotalOwnedMileを分けておいてください" -
    // FINISH/ONE MORE MILE isn't implemented yet, so every run's MILE is
    // awarded in full and unconditionally at FinishRun (see its own
    // comment), but the split is already in place for when that changes.
    public int TotalOwnedMile { get; private set; }

    void LoadMile()
    {
        TotalOwnedMile = SaveStore.GetInt(TotalMileKey, 0);
    }

    void SaveMile()
    {
        if (DebugRun.BlocksSave("TotalOwnedMile")) return;
        SaveStore.SetInt(TotalMileKey, TotalOwnedMile);
        SaveStore.Save();
    }

    // カード合成の確定処理用 - 値だけ変えてPlayerPrefsへ書き、Save()は呼び出し側が
    // 所持カードと一緒に1回だけ行う(CardFusionLogic.Execute)。
    public void AddMileWithoutFlush(int amount)
    {
        if (amount == 0) return;
        TotalOwnedMile = Mathf.Max(0, TotalOwnedMile + amount);
        if (DebugRun.BlocksSave("TotalOwnedMile")) return;
        SaveStore.SetInt(TotalMileKey, TotalOwnedMile);
    }

    public void AddMile(int amount)
    {
        if (amount == 0) return;
        TotalOwnedMile = Mathf.Max(0, TotalOwnedMile + amount);
        SaveMile();
    }

    public bool TrySpendMile(int amount)
    {
        if (amount <= 0 || TotalOwnedMile < amount) return false;
        TotalOwnedMile -= amount;
        SaveMile();
        return true;
    }

    // This run's provisional MILE breakdown - DISTANCE finalizes at
    // FinishRun (see its own comment), ENEMIES/BOSSES accumulate live as
    // RegisterEnemyKill/RegisterBossDefeat fire. RunMile is their sum -
    // what the Result screen shows as "+N MILE", and what gets banked into
    // TotalOwnedMile once (also at FinishRun).
    public int RunDistanceMile { get; private set; }
    public int RunEnemyMile { get; private set; }
    public int RunBossMile { get; private set; }
    // BONUS ZONE(2026-09-29): ボーナス区画の報酬Enemy(宝運びゴブリン/ミミック)から得たMILE。
    // 他の分類と同じく「Run中の仮取得」で、FINISH/脱出の時だけ持ち帰る(GAME OVERなら失う)。
    public int RunBonusMile { get; private set; }
    public int RunMile => RunDistanceMile + RunEnemyMile + RunBossMile + RunBonusMile + RunRingMile; // RunRingMile = 疾走出発のリングの代替報酬(2026-10-06)

    // ===== Run Continuation/Checkpoint Ver.1 ===== //
    // Item 12 - the furthest distance genuinely reached this Run's whole
    // lifetime, independent of any later CONTINUE-triggered rewalk of
    // already-covered ground. Distance MILE at FinishRun uses
    // Max(MaxDistance, HighestReachedDistance) so a shorter post-continue
    // segment can never reduce it, and re-crossing already-covered ground
    // can never grant it twice (see ReportDistance/FinishRun).
    public float HighestReachedDistance { get; private set; }

    // Item 1/2 - a real Run can only be ended by FINISH (successful 3s
    // escape) or GAME OVER (HP 0). Kept as the Boss Gate's own first
    // milestone distance (BossManager's schedule already starts here
    // independently) - no longer read by EscapeAvailable itself, see
    // escapeUnlocked below.
    public float escapeMinDistance = 1000f;
    // Bugfix 2026-09-06 - "ESCAPE解禁を1000m到達からBoss撃破後へ変更".
    // EscapeAvailable used to be a pure function of MaxDistance (true the
    // instant 1000m was crossed, even mid-fight against the first Boss).
    // escapeUnlocked is now a one-way Run-lifetime flag, set true only once
    // - by GameManager exactly where the FIRST Boss Reward finishes
    // resolving (see the wasBossReward branches in ApplyUpgradeByCardId/
    // RunBossRewardChoice's empty-pool path) - and restored from
    // RunCheckpoint on CONTINUE so an already-earned Escape survives an
    // interruption. Never reset back to false within the same Run; a new
    // Run (GAME OVER/FINISH) always gets a fresh GameManager instance where
    // this defaults to false again.
    bool escapeUnlocked;
    public bool EscapeAvailable => HasStarted && !IsGameOver && escapeUnlocked && !EscapeBlocked;
    // ラストダンジョンのエンディング(2026-09-30)。どれもシーンの読み直しで既定へ戻る(LastDungeonFlowが開始時に戻す)。
    //  EscapeBlocked … 長押しの帰還を出さない(静寂区間〜ONE MORE MILE?。BEYONDでは再び使える)
    //  BlockExpGain  … 経験値もレベルアップも止める(三姉妹を倒した後のエンドロール/選択エリアで選択画面を出さない)
    public static bool EscapeBlocked;
    public static bool BlockExpGain;
    // 「NO」を選んで自分の意思で止まった: 正常終了(MILE確定/BEST更新/CONTINUE消去)をしてResultを出さずにホームへ戻る。
    public bool QuietFinish { get; private set; }
    public void FinishByChoice()
    {
        if (IsGameOver || !HasStarted) return;
        QuietFinish = true;
        IsWin = true;
        EscapeLog("finished by choice (NO) -> commit");
        FinishRun();
        Debug.Log($"[LastDungeon] finished by choice (NO) at {MaxDistance:F0}m - no result screen, back to HOME");
        RetryWithTransition();
    }
    // 三姉妹を倒した瞬間: 後回しになっていたレベルアップ/ボス報酬の選択を捨てる(エンドロールの途中で選択画面を出さない)。
    public void DropPendingChoicesForFinale()
    {
        pendingLevelUpCount = 0;
        levelUpDeferredTimer = -1f;
        bossRewardDeferredPending = false;
        bossRewardDeferredExtra = 0;
    }

    // 状態遷移ログ用(2026-10-02): フリーズ/二重遷移の調査で「最後にどの状態だったか」を1行で
    public string DebugStateLine()
    {
        var bm = BossManager.Instance; var pc = PlayerController.Instance;
        return $"started={HasStarted} over={IsGameOver} win={IsWin} ts={Time.timeScale:F2} pause=[{TimeControl.DescribeActiveReasons()}] levelUp={levelUpPending} choiceSeq={IsRewardSequenceRunning}"
            + $" boss={(bm != null && bm.IsBossPhase)}/{(bm != null && bm.HoldsRun)} lives={Lives}/{maxLives} d={MaxDistance:F0}"
            + (pc != null ? $" autoRun={pc.autoRunEnabled} v={pc.CurrentAutoRunSpeed:F1} idle={pc.IsStandingIdle} finishing={pc.IsFinishing}" : " pc=none")
            + $" escapeBlocked={EscapeBlocked} expBlocked={BlockExpGain}";
    }

    // 変化した時だけログに出す用(数値の細かい変化を含めない)
    public string DebugStateLineCoarse()
    {
        var bm = BossManager.Instance; var pc = PlayerController.Instance;
        string ts = Time.timeScale <= 0.001f ? "0" : Time.timeScale >= 0.999f ? "1" : "slow";
        return $"started={HasStarted} over={IsGameOver} win={IsWin} ts={ts} levelUp={levelUpPending} choiceSeq={IsRewardSequenceRunning} boss={(bm != null && bm.IsBossPhase)}/{(bm != null && bm.HoldsRun)}"
            + (pc != null ? $" autoRun={pc.autoRunEnabled} idle={pc.IsStandingIdle} finishing={pc.IsFinishing}" : "")
            + $" escapeBlocked={EscapeBlocked} expBlocked={BlockExpGain}";
    }

    // Item 3 - one-shot "ESCAPE AVAILABLE" banner the first time
    // EscapeAvailable flips true this Run (see Update()/DrawEscapeUI).
    bool escapeAvailableAnnounced;
    float escapeAvailableBannerTimer;
    public float escapeAvailableBannerDuration = 2.2f;

    // Item 14 - "Checkpoint -> Player出現 -> 短い安全な走行区間 -> 通常生成
    // 開始": suppresses new Enemy/Formation/Wall spawning (NOT HP/
    // invincibility - "ゲーム上有利になる必要はありません") for a short
    // distance right after a CONTINUE, so a reload can't drop the player
    // directly into an unavoidable hit. TerrainManager/EnemyWallManager
    // both check this (see IsInSafeZone).
    public float safeZoneLength = 15f;
    float safeZoneEndDistance = -1f;
    public bool IsInSafeZone => safeZoneEndDistance > 0f && MaxDistance < safeZoneEndDistance;
    // マルチ Phase 3.1: 任意の距離(最前のプレイヤーの距離など)が開始直後の安全区間か
    public bool IsDistanceInSafeZone(float distance) => safeZoneEndDistance > 0f && distance < safeZoneEndDistance;

    // Item 6/7 - Boss Reward reuses the exact same pending-choice machinery
    // as a normal Level Up (pendingChoices/levelUpPending/RewardCardSequence)
    // so only ONE card-choice screen can ever be in flight at a time,
    // rather than risking two independent systems trying to show/pause
    // concurrently. This just tags which one is currently in flight, so
    // ApplyUpgradeByCardId knows whether to also SaveCheckpoint() (Boss
    // Reward only - a normal mid-run Level Up is not a checkpoint moment)
    // and RewardCardSequence knows which announcement text to show.
    // Bugfix 2026-09-08 (Bug #001 診断フェーズ) - widened from private to
    // public purely so BossDiagnostics (a separate class) can read/report
    // this in its Freeze Snapshot without GameManager needing to expose a
    // duplicate string-typed accessor - no other behavior change.
    public enum PendingChoiceKind { LevelUp, BossReward }
    PendingChoiceKind pendingChoiceKind = PendingChoiceKind.LevelUp;

    // Presentation Priority pass, extended - same deferred-until-Boss-
    // Presentation-finishes pattern levelUpDeferredPending already uses
    // (see TriggerLevelUpChoice/UpdateDeferredLevelUp), just for Boss
    // Reward instead. The two also defer to EACH OTHER via levelUpPending
    // (shared field) so they can never show concurrently.
    bool bossRewardDeferredPending;
    // 2026-10-21 追加調査: 後回しの間にもう1体のボスが倒された分(以前は後回しが「ある/ない」の1つだけで、2体目の報酬の選択が消えていた。
    //  150km/h で CPU の仲間が次の関門のボスをすぐ倒した時に起きた)。後回しの選択を1つ出すたびに1つずつ次へ回す
    int bossRewardDeferredExtra;
    public int BossRewardDeferredExtra => bossRewardDeferredExtra; // 確認用
    public static int BossRewardsQueuedExtra; // 確認用(自動テスト)
    public static bool QaLegacyRewardMerge; // 確認用(自動テストの比較だけ): 改修前と同じく、後回しの間の2回目以降を数えない
    float bossRewardDeferredTimer = -1f;

    // Item 9 - small in-Gameplay Pause/Menu (RESUME / RETURN TO HOME).
    bool showPauseMenu;
    bool showReturnHomeConfirm;
    // Item 13 - confirm before discarding an Active Run to start fresh.
    bool showNewRunConfirm;

    // ===== Character Card slots (item 5) ===== //
    // A new, separate-from-Deck slot type: always active from the moment a
    // run starts (see ApplyCharacterCardEffects, called from StartGame),
    // max 3, duplicates across slots allowed. Stores which OWNED (cardId,
    // level) stack is equipped in each slot - level matters here (unlike
    // Deck, which doesn't track levels at all) since a fused, leveled-up
    // card is exactly the kind of thing worth dedicating a Character Card
    // slot to.
    public const int CharacterCardSlotCount = 3;
    // 2026-10-02: キャラカード枠はキャラごと(PlayerPrefs "CharacterCardSlots.<characterId>")。
    // characterCardIds/Levels は「今編集/使用しているキャラ」(CharacterCardOwnerId)の3枠。Run開始時はRunのキャラへ切り替える。
    public const string CharacterCardSlotsPrefix = "CharacterCardSlots.";
    readonly string[] characterCardIds = new string[CharacterCardSlotCount];
    readonly int[] characterCardLevels = new int[CharacterCardSlotCount];
    public string CharacterCardOwnerId { get; private set; }
    readonly Dictionary<string, (string[] ids, int[] levels)> slotCache = new Dictionary<string, (string[] ids, int[] levels)>();
    public IReadOnlyList<string> CharacterCardIds => characterCardIds;
    public int GetCharacterCardLevel(int slot) => (slot >= 0 && slot < CharacterCardSlotCount) ? Mathf.Max(1, characterCardLevels[slot]) : 1;

    // ===== キャラクター選択(2026-09-12) ===== //
    // 「どの主人公を使うか」の永続化 - Homeでいつでも変更できる「次回
    // NEW RUNの既定値」。プレイアブル主人公追加(2026-09-12、お嬢様騎士)
    // 以降は実際の戦闘性能にも反映されるが、あくまで"次回"の既定値であり、
    // 既にActiveなRun自身のキャラクター(RunCheckpoint.Data.characterId/
    // activeRunCharacterId)には一切影響しない。
    public string SelectedCharacterId { get; private set; }

    // Run開始時(StartGame)にSelectedCharacterIdのスナップショットとして
    // 記録し、以後そのRunがずっと使い続けるキャラクターID。Continueでは
    // RunCheckpoint.Data.characterId(保存済みのRunが実際に使っていた値)
    // から復元する - SelectedCharacterIdをそのまま使わないのは、Continue
    // より前にHomeでCharacter Selectの選択を変えてしまった場合にRunの
    // キャラクターが差し替わってしまうのを防ぐため(マスターの明示要件)。
    string activeRunCharacterId;

    // ステージ選択導線追加(2026-09-12) - activeRunCharacterIdと全く同じ
    // 理由・同じ役割。Run開始時にSelectedStageIdをスナップショットし、
    // Continueでは必ずRunCheckpoint.Data.stageId(保存済みのRunが実際に
    // 出発したステージ)から復元する - Homeで選択ステージを変えても既に
    // Activeなrunには影響しない。
    string activeRunStageId;
    // ObstacleSpawner等、「今このRunがどのステージなのか」をゲームプレイ
    // ロジック側から参照する必要がある場所向けの読み取り専用アクセサ。
    public string ActiveRunStageId => activeRunStageId;

    // プレイアブル主人公追加(2026-09-12、お嬢様騎士) - Run開始時
    // (StartGame/BeginContinuedRunの両方、ApplyCharacterCardEffectsより
    // 前)に一度だけ呼ばれ、選択中/保存済みキャラクターのベース性能を
    // maxLives/Lives、およびPlayerController側の各種性能へ適用する。
    // defがnull(未知のcharacterId等の異常系)の場合は何もせず、Awake()で
    // 既に設定済みの既定値のまま進む(安全側 - 黒剣士相当のまま)。
    void ApplyCharacterBaseStats(CharacterDefinition def)
    {
        if (def == null) return;
        maxLives = def.baseMaxLives;
        Lives = def.baseLives;
        ResetCardStatsForRun(def); // カードバランス v3(2026-10-03): このランのカードLv/封印/復活などを初期化
        if (PlayerController.Instance != null)
        {
            PlayerController.Instance.ApplyCharacterBaseStats(def);
            // キャラクター専用アニメーション差し替え(2026-09-13) - 見た目
            // (Sprite)側はPlayerAnimatorが別コンポーネントとして持つため、
            // ここでもう一段委譲する。
            PlayerAnimator animator = PlayerController.Instance.GetComponent<PlayerAnimator>();
            if (animator != null) animator.ApplyCharacterAnimationSet(def);
        }
    }

    void LoadSelectedCharacter()
    {
        string saved = SaveStore.GetString(SelectedCharacterKey, "");
        // 未保存(初回起動)、または保存値がデータベースに存在しない(アセ
        // ットが削除された等)場合は、CharacterDatabaseの先頭(=黒剣士、
        // CharacterDatabaseBuilder.Specsのswordsman、sortOrder=0)へ安全に
        // フォールバックする。現在の黒剣士の戦闘性能・スプライトはこの値
        // に一切影響を受けないため、フォールバックしても実際のプレイには
        // 何の影響もない。
        if (!string.IsNullOrEmpty(saved) && CharacterDatabase.FindById(saved) != null && UnlockRules.IsCharacterUnlocked(saved))
        {
            SelectedCharacterId = saved;
            return;
        }
        var all = CharacterDatabase.AllCharacters;
        SelectedCharacterId = DefaultSave.StartingCharacterId(); // 初期状態の定義は DefaultSave(2026-10-01)
    }

    // Character Select画面のSELECTからのみ呼ばれる。「選択キャラクター=
    // 次回NEW RUNで使用するキャラクター」という仕様どおり、Active Run/
    // Checkpoint(RunCheckpoint.cs)には一切触れない - RunCheckpointはそもそ
    // も「どのキャラクターで走っているか」という概念自体を持たないため、
    // Continue中のRunがこの変更で差し替わることは構造的に起こり得ない。
    public void SetSelectedCharacter(string characterId)
    {
        if (string.IsNullOrEmpty(characterId) || CharacterDatabase.FindById(characterId) == null) return;
        // 未解放のキャラは選べない(闘技場の試用/練習は書き込まないので可、2026-10-07)
        if (!UnlockRules.IsCharacterUnlocked(characterId) && !DebugRun.WritesBlocked) { Debug.Log($"[Unlock] {characterId} is locked - not selected"); return; }
        SelectedCharacterId = characterId;
        SetCharacterCardOwner(characterId); // キャラカード枠もそのキャラの物へ(2026-10-02)
        if (DebugRun.BlocksSave("SelectedCharacterId")) return; // 闘技場/Debug Run: 試したキャラを「選択中」として保存しない
        SaveStore.SetString(SelectedCharacterKey, characterId);
        SaveStore.Save();
    }

    // ===== ステージ選択(2026-09-12) ===== //
    // 「どのステージへ出発するか」の永続化 - Homeでいつでも変更できる
    // 「次回NEW RUNの既定値」。SelectedCharacterIdと全く同じ設計、CONTINUE
    // には一切影響しない(RunCheckpoint.Data.stageIdがそのRun自身の値を
    // 別途保持する - activeRunStageIdのコメント参照)。
    public string SelectedStageId { get; private set; }

    void LoadSelectedStage()
    {
        string saved = SaveStore.GetString(SelectedStageKey, "");
        StageDefinition savedDef = StageDatabase.FindById(saved);
        if (!string.IsNullOrEmpty(saved) && savedDef != null && StageDatabase.IsAvailable(savedDef))
        {
            SelectedStageId = saved;
            return;
        }
        // 未保存、保存値が存在しない、または保存値が(その後ロックされた
        // 等で)未開放の場合は、開放済みの先頭ステージへ安全にフォール
        // バックする(sortOrder順、CharacterDatabase.LoadSelectedCharacter
        // と同じ考え方)。
        foreach (StageDefinition def in StageDatabase.AllStages)
        {
            if (StageDatabase.IsAvailable(def)) { SelectedStageId = def.stageId; return; }
        }
        SelectedStageId = null;
    }

    // Stage Select画面のDepartFromStageSelectからのみ呼ばれる。「選択
    // ステージ=次回NEW RUNで出発するステージ」という仕様どおり、Active
    // Run/Checkpoint(RunCheckpoint.cs)には一切触れない。
    public void SetSelectedStage(string stageId)
    {
        StageDefinition def = StageDatabase.FindById(stageId);
        if (def == null || !StageDatabase.IsAvailable(def)) return;
        SelectedStageId = stageId;
        // 2026-11-04(実機の不具合「出発前に選んだデッキがランに反映されない」): 以前はここで「このマップで前回使ったプリセット」へ
        //  切り替えていたが、この関数は出発の瞬間(DepartFromStageSelect / 疾走出発)に呼ばれるため、直前にホームで選んだデッキを
        //  前回の番号で上書きしていた(デッキ2を選んでもデッキ1で走る)。ソロは「今使っているデッキ = 最後に選んだデッキ」で出発する。
        //  マルチの部屋は部屋に入った時に前回の番号を出し、その画面の◀▶で選び直せるので今までどおり(NetDebugUI)。
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (QaDeckDepartLegacy) ApplyRememberedPreset(stageId); // 前後比較の試験だけ(-deckDepartLegacy 1 = 直す前の動き)
#endif
        if (DebugRun.BlocksSave("SelectedStageId")) return;
        SaveStore.SetString(SelectedStageKey, stageId);
        SaveStore.Save();
    }

    void LoadCharacterCards()
    {
        MigrateSharedCharacterCards();
        slotCache.Clear();
        CharacterCardOwnerId = null;
        SetCharacterCardOwner(!string.IsNullOrEmpty(SelectedCharacterId) ? SelectedCharacterId : (CharacterDatabase.AllCharacters.Count > 0 ? CharacterDatabase.AllCharacters[0].characterId : "swordsman"));
    }

    // 旧: 全キャラ共通の3枠(CharacterCardSlots) → 今選んでいるキャラの枠へ移す(他のキャラは空から)。1回だけ
    void MigrateSharedCharacterCards()
    {
        if (!SaveStore.HasKey(CharacterCardSlotsKey)) return;
        string shared = SaveStore.GetString(CharacterCardSlotsKey, "");
        string owner = !string.IsNullOrEmpty(SelectedCharacterId) ? SelectedCharacterId : "swordsman";
        if (!string.IsNullOrEmpty(shared.Replace(",", "")) && !SaveStore.HasKey(CharacterCardSlotsPrefix + owner))
            SaveStore.SetString(CharacterCardSlotsPrefix + owner, shared);
        SaveStore.DeleteKey(CharacterCardSlotsKey);
        SaveStore.Save();
        Debug.Log($"[CharacterCards] shared slots moved to {owner}: '{shared}'");
    }

    (string[] ids, int[] levels) ReadSlots(string characterId)
    {
        var ids = new string[CharacterCardSlotCount];
        var levels = new int[CharacterCardSlotCount];
        string[] entries = SaveStore.GetString(CharacterCardSlotsPrefix + characterId, "").Split(',');
        for (int i = 0; i < CharacterCardSlotCount; i++)
        {
            levels[i] = 1;
            if (i >= entries.Length || string.IsNullOrEmpty(entries[i])) continue;
            string[] parts = entries[i].Split(':');
            string id = parts[0];
            if (string.IsNullOrEmpty(id) || CardDatabase.FindById(id) == null) continue;
            int level = 1;
            if (parts.Length > 1) int.TryParse(parts[1], out level);
            ids[i] = id;
            levels[i] = Mathf.Max(1, level);
        }
        return (ids, levels);
    }

    // 全キャラの枠(今のキャラは編集中の値)
    IEnumerable<KeyValuePair<string, (string[] ids, int[] levels)>> AllCharacterSlots()
    {
        foreach (var def in CharacterDatabase.AllCharacters)
        {
            if (def == null) continue;
            string id = def.characterId;
            if (id == CharacterCardOwnerId) { yield return new KeyValuePair<string, (string[] ids, int[] levels)>(id, (characterCardIds, characterCardLevels)); continue; }
            if (!slotCache.TryGetValue(id, out var s)) { s = ReadSlots(id); slotCache[id] = s; }
            yield return new KeyValuePair<string, (string[] ids, int[] levels)>(id, s);
        }
    }

    // 編集/使用するキャラの枠へ切り替える
    public void SetCharacterCardOwner(string characterId)
    {
        if (string.IsNullOrEmpty(characterId) || characterId == CharacterCardOwnerId) return;
        var s = ReadSlots(characterId);
        for (int i = 0; i < CharacterCardSlotCount; i++) { characterCardIds[i] = s.ids[i]; characterCardLevels[i] = s.levels[i]; }
        CharacterCardOwnerId = characterId;
    }

    // 別のキャラの枠を見るだけ(切り替えない)。キャラ選択の表示用
    public (string[] ids, int[] levels) GetCharacterCardsOf(string characterId)
    {
        if (characterId == CharacterCardOwnerId) return ((string[])characterCardIds.Clone(), (int[])characterCardLevels.Clone());
        return ReadSlots(characterId);
    }

    void SaveCharacterCards()
    {
        if (string.IsNullOrEmpty(CharacterCardOwnerId)) return;
        if (DebugRun.BlocksSave("CharacterCardSlots")) return; // 闘技場/Debug Run では保存しない
        string[] entries = new string[CharacterCardSlotCount];
        for (int i = 0; i < CharacterCardSlotCount; i++)
        {
            entries[i] = string.IsNullOrEmpty(characterCardIds[i]) ? "" : $"{characterCardIds[i]}:{characterCardLevels[i]}";
        }
        SaveStore.SetString(CharacterCardSlotsPrefix + CharacterCardOwnerId, string.Join(",", entries));
        SaveStore.Save();
        slotCache.Remove(CharacterCardOwnerId);
    }

    // Only allowed to equip a card the player actually owns at least one
    // copy of (any level) - cardId null/empty unequips that slot instead.
    public bool EquipCharacterCard(int slot, string cardId, int level)
    {
        if (slot < 0 || slot >= CharacterCardSlotCount) return false;
        if (string.IsNullOrEmpty(cardId))
        {
            characterCardIds[slot] = null;
            characterCardLevels[slot] = 1;
            SaveCharacterCards();
            return true;
        }
        if (CardDatabase.FindById(cardId) == null) return false;
        // Home Room UI reconstruction pass - re-selecting the exact stack
        // already equipped in this slot is always allowed regardless of
        // availability (it's a no-op, not a new "use" of the pool); any
        // other stack must have at least 1 copy free after Deck/other
        // Character Card slots' own locks (see GetAvailableCountForStack).
        bool sameAsCurrent = characterCardIds[slot] == cardId && characterCardLevels[slot] == level;
        int freeForOwner = CardInventory.GetCount(cardId, level) - GetDeckLockedCountForStack(cardId, level) - GetOwnerCharacterCardCountForStack(cardId, level);
        LastEquipMessage = "";
        if (!sameAsCurrent && freeForOwner <= 0) { LastEquipMessage = "このカードは他で使われています"; return false; }
        // カードバランス v3(2026-10-03): 同じ能力はキャラカード+ラン中の取得の合計で Lv9 まで。
        // 1つの能力だけのカードは、他の枠と合わせて Lv9 を超えるなら装備しない(2枚目が丸ごと効かない状態を作らない)。
        // 合成カード(能力が複数)は装備できる(効く能力だけ効く)。超える能力は伝える。
        int over = CharacterCardOverflow(slot, cardId, level, out string overName, out bool single);
        if (!sameAsCurrent && over > 0)
        {
            if (single) { LastEquipMessage = $"{overName} は他のキャラカードと合わせて Lv{MaxRunCardLevel} を超えるため装備できません"; return false; }
            LastEquipMessage = $"注意: {overName}はキャラカードの合計でLv{MaxRunCardLevel}を超えます(超える{over}Lv分は効きません)";
        }
        characterCardIds[slot] = cardId;
        characterCardLevels[slot] = Mathf.Max(1, level);
        SaveCharacterCards();
        return true;
    }

    // Item 14 safety guard - "現在キャラクターカードとして装備中、または
    // デッキに入っているカードは合成/MILE化できない". Deliberately name-
    // based (not owned-copy-based) - Deck's pool is the separate distance-
    // unlock system, not CardInventory, so this is the simple, conservative
    // "is this card name doing anything active right now" check rather than
    // trying to reconcile two independent ownership concepts.
    public bool IsCardInUse(string cardId)
    {
        if (string.IsNullOrEmpty(cardId)) return false;
        if (MaxCharacterSlotUses(cardId, -1) > 0) return true;
        return deckCards.Contains(cardId);
    }

    // "常時有効" - applied once, right as a run actually begins (both
    // StartGame code paths call this immediately after HasStarted flips
    // true), via ApplyCardEffectsStacked below - Card Level Ver.1's
    // "Lv.N = N回取得相当" rule applied verbatim (see that method's own
    // comment). Run-time Level Up picks of the same card (ApplyUpgradeByCardId
    // -> ApplyCardEffects, unchanged) then stack additively on top of
    // whatever this already applied, exactly as specified (item 3).
    void ApplyCharacterCardEffects()
    {
        for (int i = 0; i < CharacterCardSlotCount; i++)
        {
            string id = characterCardIds[i];
            if (string.IsNullOrEmpty(id)) continue;
            CardDefinition card = CardDatabase.FindById(id);
            if (card == null) continue;
            // カード合成改修(2026-09-26) - 合成カード(v2キー)は能力ごとの強化量が
            // 定義(effects)に既に含まれているので1回だけ適用する(合成Lvを掛けると
            // 二重適用になる)。素のカードIDは常にLv.1=1回。
            int stacks = CardVariant.IsVariantKey(id) ? 1 : Mathf.Max(1, characterCardLevels[i]);
            // 2026-10-03: 能力ごとのLv9上限を守って適用(GameManager.CardCap.cs)。枠の順に、空きのある分だけ効く
            ApplyRunCardCapped(card, stacks, $"CharacterCard slot {i}");
            // Bugfix 2026-09-05, item 4 - "Card Lv表示だけ増えて実Effectが
            // 1回しか適用されていないケースがないか". Code review found the
            // stacking path itself (ApplyCardEffectsStacked -> N calls to
            // ApplyCardEffects, each Add*/+= accumulating on PlayerController/
            // GameManager fields) structurally correct, but this log lets it
            // be confirmed for real on-device rather than by review alone.
            if (DebugMode) Debug.Log($"[CardStack] CharacterCard slot {i}: {card.cardName} equippedLv={stacks} -> ApplyCardEffects called {stacks}x at Run start (runStackSoFar={GetCurrentRunStack(card.cardId)})");
        }
        SnapshotRunStartAbilities(); // カード長期育成(2026-10-04): ランの開始時点の能力Lv(Final Evolution の資格の判定用)
        ElementDevLoadout.ApplyAtRunStart(this); // 開発版だけ: 属性の確認用(-elemLoadout)
    }

    public float retryDelayAfterGameOver = 3f;

    [Header("Lives")]
    // 2026-10-02: HPは10倍のスケール(ハート1つ=10)。CombatScale参照
    public int startingLives = 30;
    public int maxLives = 50;
    public int maxLivesCap = 100;

    [Header("Leveling")]
    // EXP trickles in from distance covered, plus lump sums from kills -
    // tuned so a level-up happens every few hundred meters early on, sooner
    // if the player's also fighting, and gradually less often as the
    // per-level cost grows.
    public float expPerMeter = 1f;
    public float enemyKillExp = 15f;
    public float bossKillExp = 100f;
    public float expBaseForLevel2 = 150f;
    public float expGrowthPerLevel = 60f;

    // Every card's actual magnitudes now live on its CardDefinition asset
    // (Assets/Resources/Cards/*.asset) instead of fixed fields here - see
    // ApplyCardEffects. Accumulated from EXP UP / VAMPIRE / GREED cards;
    // start at their "no effect" values.
    float expGainMultiplier = 1f;
    float lifestealChance;
    float lifestealAmount;
    public float EnemySpawnRateMultiplier { get; private set; } = 1f;
    // Card Expansion/Gacha Evolution Ver.1 - High Risk card family
    // (Tough/Fast/Elite Enemies, Hell Mode, Boss Challenge/Rush,
    // Pandemonium, etc.) - see DistanceTierManager.EnemyHpFor/
    // BossManager.EffectiveBossMaxHp/RegisterEnemyKill/RegisterBossDefeat
    // for where each of these is actually read.
    public float EnemyHpMultiplier { get; private set; } = 1f;
    public float BossHpMultiplier { get; private set; } = 1f;
    public float MileGainMultiplier { get; private set; } = 1f;
    public float BossMileGainMultiplier { get; private set; } = 1f;

    [Header("Top Screen")]
    public Texture2D titleLogo;
    public Texture2D topBackground;
    public Texture2D topCloud;
    // 環境アニメーション構造修正依頼(2026-09-18) - カーテン単体の透過素材
    // (DrawCurtainSway参照)。topBackground自体は既にカーテンを消した版。
    public Texture2D homeCurtain;
    // Decorative navy+gold+blue-accent frame (Assets/Art/UI/OrnateFrame.png)
    // for START/DECK/BEST - see OrnateUi, assigned to its static field in
    // Awake().
    public Texture2D ornateFrame;

    // TOP screen intro fade - counts up from 0 every time this component
    // wakes up fresh (Awake/scene load), only while still on the title
    // screen (see Update) - no explicit "returned to title" reset needed
    // since the only way back to a fresh title screen is Retry(), which
    // reloads the whole scene. Logo/START+DECK/BEST each read a windowed
    // slice of this in OnGUI to fade in staggered, once, on first showing.
    float titleIntroTimer;
    // A brief brightness flash on START right when it's tapped ("軽い発光" -
    // see DrawStyledButton's ornateFlashAlpha param) - set to
    // startPressFlashDuration the moment StartGame() fires, ticks back down
    // to 0 in Update().
    public float startPressFlashDuration = 0.25f;
    float startPressFlashTimer;

    // ===== Home Room UI reconstruction pass ===== //
    // The exact on-screen Rect the room background was last drawn into
    // (see OnGUI) - every tap hotspot below is defined as a fraction of
    // THIS rect (not raw Screen.width/height) so they stay aligned with
    // the actual painted room objects regardless of device aspect ratio.
    Rect bgRoomRect;

    // Home画面改善依頼⑦(2026-09-16), item 8 - doorRect(下のOnGUI内で
    // FracRect(bgRoomRect, 0.40f, 0.14f, 0.565f, 0.65f)として定義)のx0/x1
    // の中点をそのまま定数化したもの。ロゴ・NEXT STAGEの中心をこの値へ
    // 揃えることで「扉の中心を基準に縦軸を揃える」を実現する。doorRectの
    // フラクションを変える場合は、この値も必ず一緒に更新すること。
    const float DoorCenterFrac = (0.40f + 0.565f) / 2f;

    // "少し光る" tap feedback - each hotspot gets its own brief flash timer,
    // same decay pattern as startPressFlashTimer above (ticks down in
    // Update(), unscaled).
    public float roomHotspotFlashDuration = 0.22f;
    float doorHotspotFlashTimer;
    float bedHotspotFlashTimer;
    float bookHotspotFlashTimer;
    float deskHotspotFlashTimer;
    // キャラクター選択画面(2026-09-12) - Home左上の新規ホットスポット用。
    float characterHotspotFlashTimer;

    // Desk "CARD GACHA" machine prop, drawn directly onto the room scene
    // (not its own screen/canvas) - see SceneBuilder for the import.
    public Texture2D gachaMachineTexture;
    // Home画面 / Stage Select改善依頼(2026-09-16), item2 - Characterの肖像画
    // (壁に飾られた額縁)用のフレーム画像(ChatGPT生成、透明中央窓+木/金の
    // 縁)。DrawCharacterHotspot参照 - フレーム自身のアスペクト比を保った
    // まま表示し、その内側の透明窓(実測、フレーム自身の幅80.2%×高さ
    // 79.5%・x=9.85%~90.06%/y=13.02%~92.51%)へ選択中キャラのポートレート
    // を重ねる。
    public Texture2D portraitFrameTexture;
    // Home画面改善依頼⑨(2026-09-17), item1 - 「壁に長く飾られた装飾画」に
    // 寄せるための紙/キャンバス質感の経年風オーバーレイ(ChatGPT生成予定、
    // 未生成の間はnullのまま安全にスキップ - DrawCharacterHotspot参照)。
    public Texture2D portraitAgingOverlayTexture;
    // Home環境アニメーション強化+肖像画背景追加依頼(2026-09-17) -
    // キャラportraitテクスチャ自身が透明背景の切り抜きなので、額縁の窓
    // いっぱいにこの共通背景(暗い油彩風、ChatGPT生成)を先に敷いてから
    // portraitを重ねる - 「切り抜きを貼った」感を減らし、額縁の中で1枚の
    // 絵として成立させる。全キャラ共通(キャラごとに用意しない)。
    public Texture2D portraitBackdropTexture;

    // Home待機演出(2026-09-21) - HomeIdleFx.cs参照。扉の葉/開口部の奥の光/
    // ベッド上のカード(A,B,C,D,E,G,H)は背景から分離した独立の透過素材。
    // 背景(topBackground)側は、これらを除去して補完済みの版。
    public Texture2D homeDoorLeaf;
    public Texture2D homeDoorBackdrop;
    public Texture2D[] homeIdleCards;
    // 待ち時間/揺れ幅/動作時間/発光量/コイン出現率/粒子数などの調整値。
    public HomeIdleSettings homeIdle = new HomeIdleSettings();
    HomeIdleFx idleFx;

    HomeIdleFx GetIdleFx()
    {
        if (idleFx == null) idleFx = new HomeIdleFx(homeIdle);
        idleFx.S = homeIdle;
        idleFx.doorLeaf = homeDoorLeaf;
        idleFx.doorBackdrop = homeDoorBackdrop;
        idleFx.cards = homeIdleCards;
        return idleFx;
    }
    // Ver.1 finishing pass, item 8 - "短いSE" tap feedback for the room's
    // hotspots (door/bed/book/desk). Reuses the existing Card Select SE
    // (already imported for RewardCardSequence) rather than adding new
    // audio - a plain UI-tap-shaped sound fits this just as well.
    public AudioClip roomTapSe;
    public const int GachaCostMile = 500;
    // Brief shake+glow before the result actually reveals - purely a delay/
    // feedback window, the MILE spend and card grant already happened the
    // instant the machine was tapped (see OnGachaMachineTapped).
    public float gachaMachineShakeDuration = 0.5f;
    float gachaMachineShakeTimer;
    CardDefinition pendingGachaCard;
    bool gachaResultOpen;
    // Card Expansion/Gacha Evolution Ver.1, item 14/15 - keeping the whole
    // CardDefinition (instead of just name/icon strings) lets the Result
    // popup read .rarity/.RarityStars directly for the star display and
    // the stronger ★4/★5 reveal below, with no new duplicate fields.
    CardDefinition gachaResultCard;
    int gachaResultOwnedCount;
    // Item 14 - "★4/★5は少し強めのReveal" - a brief extra glow pulse timer,
    // separate from gachaMachineShakeTimer (which ends before the Result
    // popup even opens) so it can animate independently once the popup is
    // showing, without extending the shake/crank itself.
    float gachaResultRevealTimer;
    const float GachaResultRevealDuration = 0.8f;
    // "NOT ENOUGH MILE" brief toast (item 5) - no screen/dialog needed.
    public float gachaInsufficientMessageDuration = 1.4f;
    float gachaInsufficientMessageTimer;

    [Header("Reward Card Sequence")]
    // The card-draw presentation for level-up choices (deck -> draw -> flip
    // -> select -> confirm) - see RewardCardSequence. Purely presentational;
    // it only ever gets fed data built from MakeCardData and hands back the
    // chosen card's id to ApplyUpgradeByCardId.
    public RewardCardSequence rewardCardSequence;

    [Header("Deck Edit")]
    public DeckEditUI deckEditUI;
    // While true, the TOP screen's own IMGUI (background/START/RESET
    // SCORE/orientation/BGM/SE/etc.) is skipped so it can't be clicked
    // through the Deck Edit canvas sitting on top of it.
    bool deckEditOpen;

    public void OpenDeckEdit()
    {
        if (deckEditUI == null) return;
        // Presentation pass - TOP->DECK now goes through the shared wipe
        // (see ScreenTransitionManager); deckEditOpen/deckEditUI.Open() only
        // fire once the screen is 100% covered, so the DECK canvas building
        // itself is never visible mid-flight. Falls back to the old instant
        // open if a scene was built before this manager existed.
        if (ScreenTransitionManager.Instance != null)
        {
            if (ScreenTransitionManager.Instance.IsTransitioning) return;
            ScreenTransitionManager.Instance.PlayTransition(() =>
            {
                deckEditOpen = true;
                deckEditUI.Open();
            });
            return;
        }
        deckEditOpen = true;
        deckEditUI.Open();
    }

    public void CloseDeckEdit()
    {
        deckEditOpen = false;
        // 編集で他のキャラの枠を見ていた: 選んでいるキャラの枠へ戻す
        if (!string.IsNullOrEmpty(SelectedCharacterId)) SetCharacterCardOwner(SelectedCharacterId);
        // キャラ選択の「カード設定」から来た: キャラ選択へ戻る(画面を覆っている間に呼ばれる)
        if (returnToCharacterSelect && characterSelectUI != null)
        {
            returnToCharacterSelect = false;
            characterSelectOpen = true;
            characterSelectUI.OpenAt(returnCharacterId);
        }
    }

    bool returnToCharacterSelect; string returnCharacterId;
    // キャラ選択 →(画面切り替え)→ デッキ編集のキャラカード枠(そのキャラ)。閉じるとキャラ選択へ戻る
    public void OpenCharacterCardsFromSelect(string characterId)
    {
        if (deckEditUI == null || characterSelectUI == null) return;
        if (ScreenTransitionManager.Instance != null && ScreenTransitionManager.Instance.IsTransitioning) return;
        System.Action go = () =>
        {
            characterSelectUI.HideImmediate();
            characterSelectOpen = false;
            returnToCharacterSelect = true; returnCharacterId = characterId;
            deckEditOpen = true;
            deckEditUI.OpenForCharacter(characterId);
        };
        if (ScreenTransitionManager.Instance != null) ScreenTransitionManager.Instance.PlayTransition(() => go());
        else go();
    }

    // Home Room UI reconstruction pass - renamed from the old combined
    // "CardMenuUI" (Gacha+CharacterCard+Fuse+Convert in one screen) to
    // CardFusionUI, now Fusion-only (item 10, "ここは独立画面でOK") -
    // Gacha moved inline onto the TOP room (see OnGachaMachineTapped
    // below), Character Cards/Convert moved into the Card Edit screen
    // (DeckEditUI). Opened the same way DECK is (shared Gold Slash wipe,
    // same "TOP's own IMGUI must not be clickable through the canvas
    // sitting on top of it" reasoning - see AnyOverlayOpen below).
    public CardFusionUI cardFusionUI;
    bool cardFusionOpen;

    // キャラクター選択画面(2026-09-12) - DeckEdit/CardFusionと全く同じ
    // 「ScreenTransitionManagerのGold Slash Wipeが完全に覆ってから開く」
    // 開閉パターン(OpenDeckEdit/OpenCardFusionのコメント参照)。
    public CharacterSelectUI characterSelectUI;
    bool characterSelectOpen;

    // ステージ選択導線追加(2026-09-12) - CharacterSelectと全く同じ
    // 開閉パターン。
    public StageSelectUI stageSelectUI;
    bool stageSelectOpen;

    // Every OnGUI guard that used to check "!deckEditOpen" alone now also
    // needs to hide while the Card Fusion overlay is open - folded into
    // one helper so those call sites don't need two separate negated
    // conditions each.
    bool AnyOverlayOpen => deckEditOpen || cardFusionOpen || characterSelectOpen || stageSelectOpen;
    public bool IsOverlayOpen => AnyOverlayOpen;

    public void OpenCharacterSelect()
    {
        if (characterSelectUI == null) return;
        if (ScreenTransitionManager.Instance != null)
        {
            if (ScreenTransitionManager.Instance.IsTransitioning) return;
            ScreenTransitionManager.Instance.PlayTransition(() =>
            {
                characterSelectOpen = true;
                characterSelectUI.Open();
            });
            return;
        }
        characterSelectOpen = true;
        characterSelectUI.Open();
    }

    public void CloseCharacterSelect()
    {
        characterSelectOpen = false;
    }

    public void OpenStageSelect()
    {
        if (stageSelectUI == null) return;
        if (ScreenTransitionManager.Instance != null)
        {
            if (ScreenTransitionManager.Instance.IsTransitioning) return;
            ScreenTransitionManager.Instance.PlayTransition(() =>
            {
                stageSelectOpen = true;
                stageSelectUI.Open();
            });
            return;
        }
        stageSelectOpen = true;
        stageSelectUI.Open();
    }

    public void CloseStageSelect()
    {
        stageSelectOpen = false;
    }

    public void OpenCardFusion()
    {
        if (cardFusionUI == null) return;
        if (ScreenTransitionManager.Instance != null)
        {
            if (ScreenTransitionManager.Instance.IsTransitioning) return;
            ScreenTransitionManager.Instance.PlayTransition(() =>
            {
                cardFusionOpen = true;
                cardFusionUI.Open();
            });
            return;
        }
        cardFusionOpen = true;
        cardFusionUI.Open();
    }

    public void CloseCardFusion()
    {
        cardFusionOpen = false;
    }

    // ===== Home Room - inline Gacha (item 4) ===== //
    // Called every frame while !HasStarted (see Update()) - decays every
    // hotspot's flash timer and drives the Gacha machine's brief shake-then-
    // reveal sequence (MILE spend/card grant already happened synchronously
    // the instant the machine was tapped; this is purely the presentation
    // delay before the Result popup actually opens).
    void UpdateHomeRoom()
    {
        if (doorHotspotFlashTimer > 0f) doorHotspotFlashTimer -= Time.unscaledDeltaTime;
        if (bedHotspotFlashTimer > 0f) bedHotspotFlashTimer -= Time.unscaledDeltaTime;
        if (bookHotspotFlashTimer > 0f) bookHotspotFlashTimer -= Time.unscaledDeltaTime;
        if (deskHotspotFlashTimer > 0f) deskHotspotFlashTimer -= Time.unscaledDeltaTime;
        // 不具合修正(2026-09-12、ステージ選択導線追加のついでに発見) -
        // characterHotspotFlashTimerがこの減衰リストに元々含まれておらず、
        // Characterホットスポットをタップした後、金色のタップフラッシュが
        // 消えずに表示され続けたままになる不具合があった(前回パスの
        // 見落とし)。
        if (characterHotspotFlashTimer > 0f) characterHotspotFlashTimer -= Time.unscaledDeltaTime;
        if (gachaInsufficientMessageTimer > 0f) gachaInsufficientMessageTimer -= Time.unscaledDeltaTime;

        UpdateGachaReveal(); // 2026-10-07: 連続で引いた分を順番に見せる(GameManager.Gacha.cs)
    }

    // Tapping the desk machine directly runs the Gacha (item 4) - no
    // dedicated Gacha screen/button. "AvailableCardPool" - CardDatabase.
    // AllCards uniformly for Ver.1 (no rarity/weighting, no distance gate
    // yet - a future distance-based pool expansion slots in right here
    // without touching anything else).
    // Card Expansion/Gacha Evolution Ver.1, item 10/17 - the Gacha's
    // "which cards can appear at all" filter (GachaStage.IsCardEligible) and
    // "how likely is each Rarity" weighting (gachaRarityWeights) are two
    // separate, independently-tunable steps - see BuildGachaPool/
    // DrawFromGachaPool below.
    public float[] gachaRarityWeights = { 50f, 30f, 15f, 4f, 1f };
    public int CurrentGachaStage => GachaStage.StageForDistance(BestDistance);

    // Item 13 - Gacha Visual Evolution placeholder tint, applied on top of
    // the existing tap-glow lerp in the Home Room's machine drawing code.
    // Stage1 OLD/BATTERED (dull/desaturated) -> Stage2 REPAIRED (neutral
    // white, i.e. the machine's original look) -> Stage3 MECHANICAL (cyan
    // light) -> Stage4 MAGICAL (gold energy) -> StageMAX DEATH-TOUCHED
    // (dark metal + purple). Swap any case to Color.white once real
    // per-stage art exists - nothing else needs to change.
    // 2026-10-23(エステルさんと相談): 段階ごとの正式な絵(Resources/UI/GachaMachine/stage<2..5>.png、同じ機械に部品を足した絵)。
    // 5段階とも同じ1枚の一覧から切り出した絵(段階1も描き方をそろえるため一覧の絵)。正式な絵がある時は色を変えない(GachaMachineStageTint は白)
    static readonly Texture2D[] gachaStageArt = new Texture2D[6];
    static bool gachaStageArtLoaded;
    Texture2D GachaMachineArt
    {
        get
        {
            EnsureGachaStageArt();
            int st = Mathf.Clamp(CurrentGachaStage, 1, 5);
            return gachaStageArt[st] != null ? gachaStageArt[st] : gachaMachineTexture; // 5段階とも同じ描き方の絵(エステル)。無ければ元の絵
        }
    }
    static void EnsureGachaStageArt() { if (gachaStageArtLoaded) return; gachaStageArtLoaded = true; for (int i = 1; i <= 5; i++) gachaStageArt[i] = Resources.Load<Texture2D>("UI/GachaMachine/stage" + i); }
    static bool GachaStageArtReady { get { EnsureGachaStageArt(); return gachaStageArt[2] != null; } }
    static Color GachaMachineStageTint(int stage)
    {
        if (GachaStageArtReady) return Color.white;
        switch (stage)
        {
            case 1: return new Color(0.8f, 0.74f, 0.62f);
            case 2: return Color.white;
            case 3: return new Color(0.72f, 0.95f, 1f);
            case 4: return new Color(1f, 0.88f, 0.5f);
            default: return new Color(0.55f, 0.45f, 0.7f);
        }
    }

    List<CardDefinition> BuildGachaPool()
    {
        var pool = new List<CardDefinition>();
        int stage = CurrentGachaStage;
        foreach (CardDefinition card in CardDatabase.AllCards)
        {
            if (GachaStage.IsCardEligible(card, BestDistance, stage)) pool.Add(card);
        }
        return pool;
    }

    // Item 17 - "UnlockされていないRarity/Cardは抽選対象に入れない": 対象に無いレア度は引かない。
    // 2026-11-14 マスター決定: レア度の確率は GachaRarityOdds(GameManager.GachaCategory.cs)の表で決める
    //  (無いレア度の分はその対象の一番低いレア度へ。他のレア度は重みどおり)。表示/資料/試験も同じ表を読む。
    //  レア度を表で選んでから、そのレア度の中で等しい確率で1枚
    public static string DevForceGachaCard; // 確認用(開発版の自動テストだけ): 次に引くカードを決める
    CardDefinition DrawFromGachaPool(List<CardDefinition> pool) => DrawFromGachaPool(pool, Random.value, Random.value);
    CardDefinition DrawFromGachaPool(List<CardDefinition> pool, float rarityRoll, float cardRoll)
    {
        if (Debug.isDebugBuild && !string.IsNullOrEmpty(DevForceGachaCard)) { var f = pool.Find(c => c != null && c.cardId == DevForceGachaCard); if (f != null) return f; }
        if (pool == null || pool.Count == 0) return null;
        float[] odds = GachaRarityOdds(pool, gachaRarityWeights);
        int r = PickGachaRarity(odds, rarityRoll);
        var bucket = new List<CardDefinition>();
        foreach (CardDefinition card in pool) if (card != null && GachaRarityOf(card) == r) bucket.Add(card);
        if (bucket.Count == 0) return pool[Mathf.Clamp((int)(cardRoll * pool.Count), 0, pool.Count - 1)]; // 表が組めない時(起きない)だけ
        return bucket[Mathf.Clamp((int)(cardRoll * bucket.Count), 0, bucket.Count - 1)];
    }

    // ガチャ本体のタップ: GameManager.Gacha.cs(2026-10-07 連続操作)

    public bool HasStarted { get; private set; }
    public bool IsGameOver { get; private set; }
    public bool IsWin { get; private set; }
    public float MaxDistance { get; private set; }
    public float BestDistance { get; private set; }

    // ===== マップ別BEST(2026-09-22) =====
    // 保存キーは表示名ではなく安定したステージIDで分ける("BestDistance_v2_<stageId>")。値は倍精度をinvariantな文字列で保存。
    // 旧・共通のBestDistance(float)は「どのマップの記録か」を示す情報が無いので、どのマップにも割り当てず、
    // 解放/ガチャ進行の全体最高距離としてのみ従来どおり使う。旧値は初回起動時に別キーへ退避して保持する。
    const string StageBestKeyPrefix = "BestDistance_v2_";
    const string LegacyBestBackupKey = "BestDistance_legacyBackup";
    readonly System.Collections.Generic.Dictionary<string, double> stageBestCache = new System.Collections.Generic.Dictionary<string, double>();

    public double GetStageBest(string stageId)
    {
        if (string.IsNullOrEmpty(stageId)) return 0.0;
        if (stageBestCache.TryGetValue(stageId, out double v)) return v;
        string s = SaveStore.GetString(StageBestKeyPrefix + stageId, "");
        double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v);
        stageBestCache[stageId] = v;
        return v;
    }

    // 2026-10-08: 確定(RunLedger.CommitSuccess)から使う静的な入口。GameManager が無い時(テスト)は保存値を直接読む/書く
    public static double ReadStageBest(string stageId)
    {
        if (Instance != null) return Instance.GetStageBest(stageId);
        return ProgressStats.ReadDouble(StageBestKeyPrefix + stageId);
    }
    public static void WriteStageBest(string stageId, double value)
    {
        if (Instance != null) { Instance.SetStageBest(stageId, value); return; }
        if (!string.IsNullOrEmpty(stageId) && !DebugRun.BlocksSave("StageBest " + stageId)) SaveStore.SetString(StageBestKeyPrefix + stageId, value.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
    }

    void SetStageBest(string stageId, double value)
    {
        if (string.IsNullOrEmpty(stageId)) return;
        if (DebugRun.BlocksSave("StageBest " + stageId)) return; // 記録対象外のラン: キャッシュも変えない(HUDのBESTも元のまま)
        stageBestCache[stageId] = value;
        SaveStore.SetString(StageBestKeyPrefix + stageId, value.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
    }

    // HUD/タイトルに出すBEST対象のステージ: ラン中はそのランのステージ、タイトルでは次に出発する選択中ステージ。
    string BestDisplayStageId => HasStarted && !string.IsNullOrEmpty(activeRunStageId) ? activeRunStageId : SelectedStageId;
    double BestDisplayValue => GetStageBest(BestDisplayStageId);
    public float BestTime { get; private set; }
    public float RunTime { get; private set; }
    public bool InvincibleMode { get; private set; }
    public bool DebugMode { get; private set; }
    public int Lives { get; private set; }
    public int MaxLives => maxLives;
    // マルチプレイPhase 2.5: この端末でカード選択(レベルアップ/ボス報酬)を開いているか。
    public bool IsLocalChoiceOpen => levelUpPending;
    // 画面の DISTANCE(2026-11-24): 疾走中は疾走の距離 / 協力のマルチは HOST が決めるチーム走行距離(TeamDistance)/ それ以外は自分の距離
    public double HudDistanceExact => SprintActive && SprintRunner.Instance != null ? SprintRunner.Instance.DistanceNow : TeamDistance.Active ? TeamDistance.Display
        : NetMatch.VersusDistanceActive ? NetMatch.VersusOfficialDistance(MaxDistanceExact) : MaxDistanceExact; // 2026-12-03 依頼G: VERSUS は順位表と同じ正式な距離
    // RESULT の大きな距離(VERSUS は順位表と同じ正式な距離。SOLO/CO-OP は今まで通りの個人の距離)
    double ResultDistanceExact => NetMatch.VersusDistanceActive ? NetMatch.VersusOfficialDistance(MaxDistance) : MaxDistance;
    // 2026-11-24: マルチでこの端末のプレイヤーだけを止める状態 = カード選択 + 一時停止のメニュー(マルチでは時間を止めない。止めると HOST の世界ごと全員が止まった)
    public bool IsLocalNetHoldOpen => levelUpPending || (MpRun.PauseOnlyMe && showPauseMenu);
    public int Level { get; private set; } = 1;
    public float Exp { get; private set; }
    public float ExpToNext { get; private set; }
    public int EnemyKillCount { get; private set; }
    public int BossKillCount { get; private set; }
    public float TotalExpEarned { get; private set; }
    public int UpgradeCount => upgradeHistory.Count;
    public bool IsNewBestDistance { get; private set; }
    public bool IsNewBestTime { get; private set; }

    ScreenOrientation preferredOrientation;
    float gameOverTime;
    // ===== 死亡の流れ(2026-10-01、死神接触の後に止まる件) =====
    // 結果画面の「Tap to Retry」までの待ちは実時間で数える(何かが時間を止めていても結果画面から先へ進める)。
    float gameOverRealtime;
    public float SecondsSinceGameOver => !IsGameOver ? 0f : QaLegacyDeathBehaviour ? Time.time - gameOverTime : Time.realtimeSinceStartup - gameOverRealtime;
    public bool RetryAllowedNow => IsGameOver && !QuietFinish && ResultRevealed && SecondsSinceGameOver >= retryDelayAfterGameOver;
    // 2026-10-25: FAILED の結果画面は、倒れるアニメ(death のコマ)を最後まで見せてから出す(以前はとどめの直後に結果画面が中央を覆い、
    // 倒れる絵がほぼ見えなかった)。待ちは倒れるコマの長さ+少しの間(上限 2秒)。成功の時は待たない(暗転の後に出る)。
    // 確定(報酬/記録)と Tap to Retry の時間(retryDelayAfterGameOver)は今までどおり FinishRun の時点から
    public float ResultRevealDelay { get; private set; }
    public bool ResultRevealed => IsWin || QaLegacyDeathBehaviour || SecondsSinceGameOver >= ResultRevealDelay;
    float DeathPoseRevealSeconds()
    {
        var pc = PlayerController.Instance;
        var anim = pc != null ? pc.GetComponent<PlayerAnimator>() : null;
        if (anim == null || anim.deathFrames == null || anim.deathFrames.Length == 0) return 0.6f; // 倒れる絵が無いキャラは消える演出(約0.6秒)
        return Mathf.Min(2f, anim.deathFrames.Length / Mathf.Max(0.5f, anim.deathFps) + 0.35f);
    }
    public string DeathReason { get; private set; } = "";
    public int FinishRunCalls { get; private set; }        // 自動テスト用: 1回だけのはず
    public int DamageAfterDeathIgnored { get; private set; } // 死亡後に来て無視したダメージ/即死の要求
    public bool ResultShown { get; private set; }
    float gameOverPausedTimer;
    public static int GameOverUnpauseCount;
    // 確認用(-qaReaperDeath): 修正前の死亡の流れ(Time.timeで待つ/死神を止めない/時間停止の見張り無し/FinishRunの二重呼び出しを通す)。通常は常にfalse
    public static bool QaLegacyDeathBehaviour;
    float runStartTime;

    bool levelUpPending;
    CardDefinition[] pendingChoices;
    // 高速走行中のフリーズ/ワープ調査(2026-09-22) - Time.timeScaleへの
    // 直接書き込みをTimeControl(理由付き参照カウント)へ一本化する際の
    // owner。Level Up/Boss Reward選択は同じlevelUpPendingフラグで排他制御
    // されている(同時に両方Pendingにはならない)ため、共通の1つでよい。
    static readonly object pendingChoiceTimeOwner = new object();
    static readonly object pauseMenuTimeOwner = new object();
    // Diagnostic only - see TriggerLevelUpChoice.
    string lastLevelUpDiagnostic = "";
    // Every card picked this run, in order - drives the "obtained so far"
    // display on both the level-up choice screen and the results screen.
    readonly List<CardDefinition> upgradeHistory = new List<CardDefinition>();

    // Debug-mode-only live speed readout (see UpdateDebugSpeedTracking),
    // for visually confirming whether the dragon's on-screen movement is
    // actually keeping pace with the player's.
    float lastPlayerX;
    bool havePrevPlayerX;
    float measuredPlayerSpeed;
    DragonController debugDragon;
    float lastDragonX;
    bool havePrevDragonX;
    float measuredDragonSpeed;

    void Awake()
    {
        UnlockRules.ClearRunFlags(); // 新しいシーン = ランの外(前のランの「飛ばした」印を持ち越さない)
        Instance = this;
        PadNav.ScreenKey = () => Instance != null ? Instance.ScreenKeyNow() : null; // 2026-10-31: 画面ごとのフォーカスの記憶
        PadNav.DefaultFocus = key => Instance != null ? Instance.DefaultFocusFor(key) : null;
        // RUN BUILD HUD(2026-09-29): ラン中の取得カード一覧。このRunのカード状態を表示するだけのView
        // (GameManagerと同じObjectに付くので、シーン再読込=次Run/Homeで一緒に作り直される)。
        if (GetComponent<RunBuildHud>() == null) gameObject.AddComponent<RunBuildHud>();
        // BONUS ZONE(2026-09-29): 全ステージ共通のボーナス区画(このRunの間だけ、シーン再読込で作り直す)
        if (GetComponent<BonusZone>() == null) gameObject.AddComponent<BonusZone>();
        // OrnateUi is a static helper (see its class comment) - this is the
        // one place its shared frame texture gets assigned, from the field
        // SceneBuilder already populated on this component.
        OrnateUi.FrameTexture = ornateFrame;
        BestDistance = SaveStore.GetFloat(BestDistanceKey, 0f);
        if (!SaveStore.HasKey(LegacyBestBackupKey) && SaveStore.HasKey(BestDistanceKey))
            SaveStore.SetFloat(LegacyBestBackupKey, BestDistance); // 元データを保持(マップへの割り当ては行わない)
        BestTime = SaveStore.GetFloat(BestTimeKey, 0f);
        // 2026-10-01: 開発版だけの機能。リリース版では保存値が残っていても有効にしない(表示も起動経路も無い)。
        InvincibleMode = Debug.isDebugBuild && SaveStore.GetInt(InvincibleKey, 0) != 0;
        DebugMode = Debug.isDebugBuild && SaveStore.GetInt(DebugModeKey, 0) != 0;
        Lives = startingLives;
        ExpToNext = expBaseForLevel2;
        ClearResumeGate(); // 前のシーンの再開待ちの停止理由/慣らしを残さない(2026-10-03)
        ElementSystem.ResetCounters(); // 属性の発動回数(確認用)はランごと

        preferredOrientation = (ScreenOrientation)SaveStore.GetInt(OrientationKey, (int)ScreenOrientation.LandscapeLeft);
        OrientationControl.Apply(preferredOrientation); // 2026-10-08: 横は左右どちらの横持ちにも回る

        // Must happen before LoadDeck() - its default-deck fallback (and
        // CardDatabase.AllCards callers in general) needs unlock state to
        // already be correct. Backfills anything BestDistance already
        // qualifies for silently (no announcement - see UnlockManager).
        UnlockManager.Initialize(BestDistance);
        // カード合成改修(2026-09-26) - 旧形式の所持カード/デッキ/キャラカードを
        // 能力一式を持つ新形式へ一度だけ変換(以降は何もしない)。
        CardDataMigration.RunIfNeeded();
        LoadDeck();
        LoadMile();
        LoadSelectedCharacter();
        LoadCharacterCards(); // キャラごとの枠(2026-10-02): 選択中のキャラが決まってから
        LoadSelectedStage();

        // Bug #001 診断フェーズ (2026-09-08) - Application.logMessageReceived
        // フックは一度だけ登録すれば十分(static event、二重登録防止は
        // EnsureHooked自身が行う)。
        BossDiagnostics.EnsureHooked();

        // 高速走行中のフリーズ/ワープ調査(2026-09-22) - Unityの既定値
        // (Maximum Allowed Timestep=0.333秒、ProjectSettings/TimeManager.
        // asset)のままだと、GC/アセット読み込み等で実時間0.3秒級のヒッチが
        // 起きた際、その1フレームのTime.deltaTimeがそのまま0.333秒に
        // クランプされて渡ってしまう。高速走行中(基礎速度の倍率が上がって
        // いる状態)はこの1フレームだけでプレイヤーが数十ユニット分まとめて
        // 進んでしまい、「画面が一瞬止まって、再開時に位置が飛んだように
        // 見える」不具合の主要因の1つになっていた(ヒッチ自体をゼロには
        // できないが、1フレームが表せる移動量の上限を下げることで見た目の
        // 飛びを大幅に軽減できる)。これはスローモーション演出の追加では
        // なく、既存の実効速度計算(PlayerController.Move等、Time.deltaTime
        // ベース)に対する上限のクランプのみ - 通常フレーム(1/60秒前後)の
        // 挙動には一切影響しない。
        Time.maximumDeltaTime = 0.1f;
    }

    // Item 11 - "強制終了による逃げ対策": mobile OSes suspend/kill a
    // backgrounded app without any further callbacks, so this is the last
    // reliable chance to persist HP/build/MILE before that happens.
    // OnApplicationQuit covers an explicit in-app exit; OnApplicationPause
    // fires when the app is backgrounded (Home button, app switch, a phone
    // call) - both no-op harmlessly via SaveInterruptState's own
    // !HasStarted/IsGameOver guard while on the Home Room screen or after
    // the run has already ended.
    void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus) ProgressStats.Flush(true); // 累計走行距離/遭遇を失わない(2026-10-01)
        if (pauseStatus) SaveInterruptState();
        if (pauseStatus) OnResumeGateAppInterrupted("app paused"); // 再開のカウントダウン中なら準備画面へ戻す(2026-10-03)
        else FreezeDiagnostics.NoteAppResumed(); // 復帰直後の長いフレームは処理落ちではない
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus) FreezeDiagnostics.NoteAppResumed();
        else OnResumeGateAppInterrupted("focus lost");
    }

    void OnApplicationQuit()
    {
        ProgressStats.Flush(true);
        SaveInterruptState();
    }

    void Update() { using (FrameCost.Scope("GM")) UpdateMeasured(); }
    // 2026-10-14: ボスの声(BossVoice)は、ポーズ / ゲームオーバーになったら止める(短い音でも残らないように)
    bool bossVoiceHushed;
    void OnDestroy() { if (bossVoiceHushed || HasStarted) BossVoice.StopAll(); } // ホームへ戻る/読み直しで残さない
    void UpdateMeasured()
    {
        EnsureStartCheckpoint(); // 2026-10-15 第2弾: 始めの 0m のチェックポイント(中断の保存はチェックポイントの状態を書き換えない)
        FlushHeldBossExp(); // 2026-10-15: カード選択中に預かったボスの EXP を、選び終えてから入れる
        bool hush = showPauseMenu || IsGameOver;
        if (hush != bossVoiceHushed) { bossVoiceHushed = hush; if (hush) BossVoice.StopAll(); }
        HandleBackButton();
        UpdateCountdownSe();
        UpdateResumeGate(); // 中断セーブからの再開の準備時間(2026-10-03)
        UpdateResumeCountdownSe();
        if (HasStarted && !IsGameOver) using (FrameCost.Scope("GM.Cards")) { UpdateCardRunState(); ChallengeSystem.Tick(); WorldEffects.Tick(); } // カードバランス v3(LAST CHANCE の再発動 / WANTED)
        if (HasStarted && !IsGameOver)
        {
            if (!EscapeConfirmed) RunLedger.Tick(Time.deltaTime); // 走っていた時間(止まっている間は 0。脱出の確定後の演出は数えない)
            if (InvincibleMode) RunLedger.MarkDebug("invincible"); // 2026-10-08: 無敵(開発版)を使ったランは対象外のまま
        }
        if (!HasStarted)
        {
            // Starting now happens only via the on-screen START button (see
            // OnGUI) - Space is kept as an Editor-testing convenience.
#if UNITY_EDITOR
            if (Input.GetKeyDown(KeyCode.Space)) StartGame(); // 2026-10-25: 製品版でホームの Space がランを直接始めていた → Editor だけ
#endif

            // Drives the title screen's one-shot intro fade (logo -> START/
            // DECK -> BEST) - unscaled since nothing pauses time here, and
            // simply counts up from 0 every time this component wakes up
            // fresh (scene load), no explicit reset needed (see
            // titleIntroTimer's own comment).
            titleIntroTimer += Time.unscaledDeltaTime;
            if (startPressFlashTimer > 0f) startPressFlashTimer -= Time.unscaledDeltaTime;
            UpdateHomeRoom();
            return;
        }

        UpdateGameOverGuard();
        UpdateQueuedRetry();
        using (FrameCost.Scope("GM.Save")) UpdateDeferredInterruptSave();
        // 2026-10-06: Result(FAILED/CLEAR)の入力は Gameplay 側の状態(パネルを閉じた指のラッチ/ボス/Encounter/補助)に左右されない
        // 専用の判定(ResultTapThisFrame)。受け付けなかった時は理由を残す(実機で「Tap to Retry が効かない」を追えるように)。
        if (IsGameOver && ResultTapThisFrame(out string tapBlock))
        {
            if (!string.IsNullOrEmpty(tapBlock)) { ResultTapsIgnored++; LastResultTapBlock = tapBlock; DeathLog($"Result tap ignored: {tapBlock}"); }
            else if (!RetryAllowedNow) { ResultTapsIgnored++; LastResultTapBlock = QuietFinish ? "quiet finish" : $"too early ({SecondsSinceGameOver:F1}s)"; }
            else
            {
                ResultTapsAccepted++;
                DeathLog($"Result tap detected -> Retry requested (taps ignored before: {ResultTapsIgnored}{(ResultTapsIgnored > 0 ? ", last: " + LastResultTapBlock : "")})");
                LeaveResult(); // 条件がそろえば強制広告 → ホーム(2026-10-10)
            }
        }

        if (DebugMode) UpdateDebugSpeedTracking();

        UpdateUnlockAnnouncement();
        EnforceNetChoicePriority();
        using (FrameCost.Scope("GM.LevelUp")) UpdateDeferredLevelUp();
        using (FrameCost.Scope("GM.BossReward")) UpdateDeferredBossReward();
        UpdatePendingChoiceWatchdog();
        using (FrameCost.Scope("GM.StallGuards")) UpdateStallGuards();

        if (heartDamageFlashTimer > 0f) heartDamageFlashTimer -= Time.deltaTime;
        // Level Up Presentation pass - unscaledDeltaTime (not deltaTime)
        // since this flash is triggered right as Time.timeScale drops to 0
        // for the level-up pause (see RewardCardSequence.
        // PlayLevelUpAnnouncement) - a scaled timer would just freeze
        // mid-flash the instant the pause takes effect.
        if (expBarFlashTimer > 0f) expBarFlashTimer -= Time.unscaledDeltaTime;

        // Item 3 - one-shot "ESCAPE AVAILABLE" banner countdown.
        if (escapeAvailableBannerTimer > 0f && !CardChoiceShowing) escapeAvailableBannerTimer -= Time.unscaledDeltaTime; // 2026-10-14: カード選択の間は止める(閉じた後に残りを出す)

        // Bug #001 診断フェーズ (2026-09-08) - 毎フレーム末尾で呼ぶ(この
        // フレーム中に他の処理が行った状態変化を全て反映した「最終状態」
        // を見るため)。両方とも監視/記録のみで、Gameplayには一切影響しない。
        BossDiagnostics.PollStateTransitions();
        BossDiagnostics.UpdateFreezeWatchdog();
        // 高速走行中のフリーズ/ワープ調査(2026-09-22) - Boss Phase専用の
        // 上2つとは別に、通常時(Level Up/被弾/HitStop絡み)も含めて毎フレーム
        // 記録する。DebugModeの有無に関わらず常時軽量に記録し、異常時だけ
        // 詳細を書き出す(FreezeDiagnostics自身のコメント参照)。
        using (FrameCost.Scope("GM.Diag")) FreezeDiagnostics.Tick();
    }

    // Distance-unlock system - shows a brief "NEW UNLOCK" toast the first
    // time each UnlockDefinition's condition is met (queued by
    // UnlockManager.CheckUnlocks in ReportDistance), then moves on to the
    // next queued one if several unlocked in quick succession (e.g. a big
    // EXP/distance jump crossing two thresholds at once).
    [Header("Unlock Announcement (tunable)")]
    public float unlockToastDuration = 3f;

    readonly Queue<UnlockDefinition> unlockAnnounceQueue = new Queue<UnlockDefinition>();
    UnlockDefinition currentUnlockAnnouncement;
    float unlockAnnounceTimer;

    void UpdateUnlockAnnouncement()
    {
        List<UnlockDefinition> newlyUnlocked = UnlockManager.DrainNewlyUnlocked();
        if (newlyUnlocked != null)
        {
            foreach (UnlockDefinition def in newlyUnlocked) unlockAnnounceQueue.Enqueue(def);
        }

        if (currentUnlockAnnouncement == null)
        {
            if (unlockAnnounceQueue.Count == 0) return;
            currentUnlockAnnouncement = unlockAnnounceQueue.Dequeue();
            unlockAnnounceTimer = unlockToastDuration;
        }

        unlockAnnounceTimer -= Time.deltaTime;
        if (unlockAnnounceTimer <= 0f) currentUnlockAnnouncement = null;
    }

    void DrawUnlockAnnouncement()
    {
        if (currentUnlockAnnouncement == null || IsGameOver) return; // 2026-10-13: 結果画面の上には出さない(ラン中の仮のお知らせ)
        if (CardChoiceShowing) return; // 2026-10-14: カード選択(uGUI)の上に重なっていた(縦画面で1枚目の見出しを隠す)→ 選んだ後に出す(時間はラン中だけ進む)
        if (Event.current.type == EventType.Repaint) LastUnlockToastFrame = Time.frameCount; // 確認用

        // Fades in/out over the first and last 0.3s of the hold rather
        // than popping in and cutting off abruptly.
        float fadeWindow = Mathf.Min(0.3f, unlockToastDuration * 0.5f);
        float alpha = Mathf.Clamp01(Mathf.Min(unlockToastDuration - unlockAnnounceTimer, unlockAnnounceTimer) / Mathf.Max(0.001f, fadeWindow));
        if (alpha <= 0.01f) return; // 出始め(時間が止まっている間も)は描かない

        // 2026-10-13: ラン中は仮(確定はランを無事に終えた時。CommitSuccess)
        string text = Loc.F("解放条件達成: {0}", Loc.Auto(currentUnlockAnnouncement.displayName)) + "\n" + Loc.T("ランを無事に終えると確定します");
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 22;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = new Color(1f, 0.93f, 0.75f, alpha);

        // 2026-10-10(全体点検): 縦画面では左の列(BEST/距離/速度)に重なっていた → 左の列の下へ。幅が足りない時は折り返す
        string shown = text; // 上で訳し済み
        float maxW = Screen.width - SafeLeft() - SafeRight() - 24f;
        Vector2 size = style.CalcSize(new GUIContent(shown));
        float w = Mathf.Min(size.x + 40f, maxW);
        if (size.x + 40f > maxW) style.wordWrap = true;
        float h = style.wordWrap ? style.CalcHeight(new GUIContent(shown), w - 40f) + 16f : size.y + 16f;
        float y = Screen.height * 0.22f;
        if (HudStacked) y = Mathf.Max(y, HudLeftColumnBottom + 12f);
        Rect rect = new Rect(Screen.width / 2f - w / 2f, y, w, h);
        UiBackdrop.Draw(rect, 0.85f * alpha);
        GUI.Label(new Rect(rect.x + 20f, rect.y, rect.width - 40f, rect.height), shown, style);
    }

    // Measures each one's actual frame-to-frame X movement (not just the
    // "commanded" speed value, which both the player and the dragon derive
    // from the same source and would always match trivially) - this is
    // what can actually reveal a real-world discrepancy between how far
    // the player visibly moves and how far the dragon's rendered position
    // keeps up, e.g. if something is silently holding the dragon back.
    void UpdateDebugSpeedTracking()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (PlayerController.Instance != null)
        {
            float x = PlayerController.Instance.transform.position.x;
            if (havePrevPlayerX) measuredPlayerSpeed = (x - lastPlayerX) / dt;
            lastPlayerX = x;
            havePrevPlayerX = true;
        }

        if (debugDragon == null || debugDragon.IsDead)
        {
            debugDragon = FindFirstObjectByType<DragonController>();
            havePrevDragonX = false;
        }

        if (debugDragon != null)
        {
            float x = debugDragon.transform.position.x;
            if (havePrevDragonX) measuredDragonSpeed = (x - lastDragonX) / dt;
            lastDragonX = x;
            havePrevDragonX = true;
        }
        else
        {
            measuredDragonSpeed = 0f;
        }
    }

    // Polish Pass 1 - short cross-fade-through-navy instead of an instant
    // cut, so pressing START reads as "the adventure began" rather than
    // just swapping which IMGUI block draws. Tunable; total time is
    // fadeOut+fadeIn (defaults to ~0.5s, within the 0.5-1s target - no
    // loading/movie, HasStarted flips (and the player starts running)
    // right at the midpoint, hidden under the fully-opaque overlay.
    [Header("Polish Pass 1 - Start Transition (tunable)")]
    public float startTransitionFadeOutDuration = 0.22f;
    public float startTransitionFadeInDuration = 0.24f;

    bool startTransitioning;
    float startTransitionOverlayAlpha;

    // Run開始の瞬間に確定させる値・副作用をまとめたもの。StartGame()と
    // DepartFromStageSelect()の両方から、それぞれの画面遷移が完全に画面を
    // 覆った瞬間(onFullyCovered/フェード最深部)に一度だけ呼ばれる - 2箇所
    // に全く同じ処理を書いていた重複を解消した共通ヘルパー。
    void ApplyGameStart(string stageIdOverride = null)
    {
        HasStarted = true;
        UnlockRules.RunSkipped = false;
        ClearGachaPresentation(); // ガチャの見せる分の残り(カードは引いた時点で所持済み、2026-10-07)
        runStartTime = Time.time;
        activeRunCharacterId = SelectedCharacterId;
        activeRunStageId = stageIdOverride ?? SelectedStageId;
        NoteGachaDeparture(activeRunStageId); // 2026-11-14: ガチャの対象 = 最後に出発したマップ(成功/敗北に関係なく出発の時点で)
        // 2026-10-08: このランの途中の数値(確定は成功の時だけ)。闘技場/練習も作るが確定はしない(WritesBlocked)
        RunLedger.BeginNew(activeRunStageId, activeRunCharacterId, NetRunLauncher.IsMultiplayerRun);
        UnlockManager.ClearRun(); // 2026-10-13: 前のランの仮の解放を持ち越さない
        DeckPresets.Remember(DeckPresets.ModeNow(), activeRunStageId); // 2026-10-31: このモード/マップで使ったプリセット(闘技場/DEBUG RUN は書かない)
        if (TerrainManager.Instance != null) TerrainManager.Instance.ApplyStageTheme(activeRunStageId);
        ApplyCharacterBaseStats(CharacterDatabase.FindById(activeRunCharacterId));
        SetCharacterCardOwner(activeRunCharacterId); // そのキャラのキャラカード枠(2026-10-02)
        ApplyCharacterCardEffects();
        CpuParty.BeginRun(); // CPU サポート(2026-10-14): 出発の前に選んだ仲間(0人なら何もしない)
        checkpointSnapshotThisRun = false;
        DecideMileShare(); // 2026-10-15: 獲得 MILE の分配の人数(ランの始めの編成/参加人数)
        ParticipantAura.AttachLocalPlayer(); // 識別用オーラ: 仲間/マルチの時だけ(ソロは従来の見た目)
        if (AudioManager.Instance != null) AudioManager.Instance.PlayGameplayBgm();
        if (skipStartCountdown) { skipStartCountdown = false; CountdownActive = false; CountdownLabel = ""; return; } // 闘技場(2026-10-07): 開始の 3・2・1 を出さない
        if (!TryStartSprintInsteadOfCountdown()) StartCoroutine(RunStartCountdownRoutine()); // 疾走出発(2026-10-05)は演出の後に到着地点から
    }

    // Stage01地形挙動修整(2026-09-17), item4 - 全ステージ共通のRun開始
    // カウントダウン。HasStarted自体は(Home画面⇔ゲーム画面のOnGUI分岐や
    // HUD表示を従来どおり保つため)このApplyGameStart呼び出し時点で即座に
    // trueへ切り替える - ゲーム画面/HUDはすぐ表示される。プレイヤー操作/
    // 敵の湧き/距離加算だけを、別途のCountdownActiveで止める
    // (PlayerController.Update、ObstacleSpawner、EnemyWallManager、
    // UpperRouteEnemySpawnerの各早期returnに追記)。BossManagerは意図的に
    // 変更しない - Run開始直後(距離0)でBoss開始条件を満たすことはないため
    // 無関係であり、誤ってBoss開始処理にもカウントダウンを適用してしまう
    // リスクを避けるため既存の!HasStartedガードのみで済ませる。
    // 「New Run」経由(StartGame/DepartFromStageSelect)のみが対象 -
    // Continue(BeginContinuedRun)は中断データの続きから即再開する既存
    // 挙動を維持し、対象外とした(再開時に敵が近くに既に存在し得るため、
    // カウントダウン中に凍結しきれない可能性がある - スコープ外として
    // 意図的に見送り)。
    // マルチプレイ(2026-09-28): マルチRunではHOSTが決めたRunStateがRunningになった瞬間に解除する
    // (NetRunLauncher.ReleasedForRun)。各端末のコルーチンの進み具合に左右されない。
    bool countdownActive;
    bool skipStartCountdown; // 闘技場: 開始のカウントダウンを出さない(ArenaStartRun)
    public bool CountdownActive
    {
        get => countdownActive && !NetRunLauncher.ReleasedForRun;
        private set => countdownActive = value;
    }
    public string CountdownLabel { get; private set; } = "";
    // カウントダウンの音(3/2/1=短い音、GO!=スタートの音)。表示の文字が変わった時だけ鳴らす(マルチも同じ)。
    string countdownSeLabel = "";
    void UpdateCountdownSe()
    {
        if (CountdownLabel == countdownSeLabel) return;
        countdownSeLabel = CountdownLabel;
        if (AudioManager.Instance == null || string.IsNullOrEmpty(CountdownLabel) || CountdownLabel == "READY") return;
        AudioManager.Instance.PlaySe(CountdownLabel == "GO!" ? SeId.RunStart : SeId.CountdownTick);
    }

    [Header("Stage01地形挙動修整(2026-09-17) - Run開始カウントダウン")]
    public float countdownStepDuration = 0.8f;
    public float countdownGoDuration = 0.6f;

    // マルチプレイ対応Phase 1(2026-09-25) - NetRunLauncherがシーンを読み込み直した直後に
    // 呼ぶRun開始口。ステージはHOSTが選んだものを直接使う(この端末で未解放でも同じ
    // ステージを走れるよう、SetSelectedStageの解放チェックを通さない)。
    public void BeginMultiplayerRun(string stageId)
    {
        if (HasStarted) return;
        stageSelectOpen = false;
        if (stageSelectUI != null) stageSelectUI.gameObject.SetActive(false);
        ApplyGameStart(StageDatabase.FindById(stageId) != null ? stageId : null);
    }

    public string ActiveRunCharacterId => activeRunCharacterId;

    IEnumerator RunStartCountdownRoutine()
    {
        CountdownActive = true;
        // マルチプレイ(2026-09-28): 全員の準備完了→HOSTが決めた共通のGO!の時刻から表示を求める。
        if (NetRunLauncher.IsMultiplayerRun)
        {
            yield return MultiplayerCountdownRoutine();
            yield break;
        }
        while (ScreenTransitionManager.Instance != null && ScreenTransitionManager.Instance.IsTransitioning) yield return null;
        CountdownLabel = "3";
        yield return new WaitForSecondsRealtime(countdownStepDuration);
        CountdownLabel = "2";
        yield return new WaitForSecondsRealtime(countdownStepDuration);
        CountdownLabel = "1";
        yield return new WaitForSecondsRealtime(countdownStepDuration);
        CountdownLabel = "GO!";
        yield return new WaitForSecondsRealtime(countdownGoDuration);
        CountdownLabel = "";
        CountdownActive = false;
    }

    // マルチRunのカウントダウン: 待ち時間を積み上げず、毎フレーム「GO!の時刻 - 今のサーバー時刻」から
    // READY/3/2/1を決める。RunStateがRunningになった瞬間(NetRunLauncher)に操作/前進/距離/湧きが
    // 全端末で同時に解放される(CountdownActiveの解除条件)。GO!の文字はその後の表示だけ。
    IEnumerator MultiplayerCountdownRoutine()
    {
        while (NetRunLauncher.RunState < NetRunState.Running && NetRunLauncher.IsMultiplayerRun)
        {
            if (NetRunLauncher.RunState == NetRunState.Countdown)
            {
                double remain = NetRunLauncher.SecondsToGo;
                int step = remain > countdownStepDuration * 3f ? 0 : Mathf.Clamp(Mathf.CeilToInt((float)(remain / countdownStepDuration)), 1, 3);
                CountdownLabel = step == 0 ? "READY" : step.ToString();
            }
            else CountdownLabel = "READY"; // WaitingForPlayers: 全員の準備完了待ち
            yield return null;
        }
        CountdownActive = false;
        CountdownLabel = "GO!";
        yield return new WaitForSecondsRealtime(countdownGoDuration);
        CountdownLabel = "";
    }

    void DrawRunStartCountdown()
    {
        if (string.IsNullOrEmpty(CountdownLabel)) return;

        bool isGo = CountdownLabel == "GO!";
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = isGo ? 96 : 120;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = isGo ? new Color(0.65f, 0.9f, 1f) : new Color(0.95f, 0.83f, 0.45f);

        Rect rect = new Rect(0f, Screen.height * 0.5f - 90f, Screen.width, 180f);

        GUIStyle shadowStyle = new GUIStyle(style);
        shadowStyle.normal.textColor = new Color(0.04f, 0.06f, 0.14f, 0.85f);
        Rect shadowRect = new Rect(rect.x + 4f, rect.y + 4f, rect.width, rect.height);
        LocGUI.Label(shadowRect, CountdownLabel, shadowStyle);
        LocGUI.Label(rect, CountdownLabel, style);
    }

    void StartGame()
    {
        if (startTransitioning || HasStarted) return;
        BossVoice.ResetRun(); // 2026-10-14: ボスごとの「もう吠えた」等の記録はランごと
        if (NetRunLauncher.InterceptDepart(SelectedStageId)) return; // DepartFromStageSelectと同じ(マルチプレイ時のみ)
        // Presentation pass - TOP->GAME now goes through the shared wipe
        // (see ScreenTransitionManager) instead of this file's own plain
        // navy fade below; HasStarted only flips once the screen is 100%
        // covered. StartGameTransition() (the old plain fade) is kept as a
        // fallback for a scene built before this manager existed.
        if (ScreenTransitionManager.Instance != null)
        {
            if (ScreenTransitionManager.Instance.IsTransitioning) return;
            startTransitioning = true;
            ScreenTransitionManager.Instance.PlayTransition(() =>
            {
                ApplyGameStart();
                startTransitioning = false;
            }, ScreenTransitionManager.Style.DoorLight);
            return;
        }
        StartCoroutine(StartGameTransition());
    }

    // Home画面 / Stage Select改善依頼(2026-09-16), item5/9/10 - Stage
    // Selectの「出発」ボタン専用の入口。従来はStage Select側でステージを
    // 確定してHomeへ戻り、改めて扉をタップしてRunを開始する二段階だった
    // (「Stage Selectは出発時だけの専用画面」という今回の方針とは、Home
    // へ一度戻る一手間がある点で噛み合わない)。ステージ確定→Stage Select
    // を閉じる→Run開始を、ScreenTransitionManagerの1回の被覆(onFullyCovered)
    // の中でまとめて行うことで、二重にPlayTransitionを呼ぶことによる
    // デッドロック(内側のStartGame()がIsTransitioning==trueで即return
    // してしまい、画面が覆われたまま何も始まらない不具合)を避けている。
    public void DepartFromStageSelect(string stageId)
    {
        if (startTransitioning || HasStarted) return;
        // マルチプレイ対応Phase 1(2026-09-25) - セッション接続中はHOSTの出発で全員同時に
        // 開始する(NetRunLauncher)。セッションが無ければ何もせずfalseが返り、従来どおり。
        if (NetRunLauncher.InterceptDepart(stageId)) return;
        StageDefinition def = StageDatabase.FindById(stageId);
        if (def == null || !StageDatabase.IsAvailable(def)) return;
        if (ScreenTransitionManager.Instance == null || ScreenTransitionManager.Instance.IsTransitioning) return;

        SetSelectedStage(stageId);
        startTransitioning = true;
        ScreenTransitionManager.Instance.PlayTransition(() =>
        {
            stageSelectOpen = false;
            if (stageSelectUI != null) stageSelectUI.gameObject.SetActive(false);
            ApplyGameStart();
            startTransitioning = false;
        }, ScreenTransitionManager.Style.DoorLight);
    }

    IEnumerator StartGameTransition()
    {
        startTransitioning = true;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.001f, startTransitionFadeOutDuration);
            startTransitionOverlayAlpha = Mathf.Clamp01(t);
            yield return null;
        }

        ApplyGameStart();

        t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.001f, startTransitionFadeInDuration);
            startTransitionOverlayAlpha = 1f - Mathf.Clamp01(t);
            yield return null;
        }
        startTransitionOverlayAlpha = 0f;
        startTransitioning = false;
    }

    // Clears both persisted best-of records, in the run's memory too -
    // used by the TOP-screen "RESET HIGH SCORE" button.
    void ResetHighScores()
    {
        foreach (string k in new System.Collections.Generic.List<string>(stageBestCache.Keys)) SaveStore.DeleteKey(StageBestKeyPrefix + k);
        stageBestCache.Clear();
        if (StageDatabase.AllStages != null) foreach (var st in StageDatabase.AllStages) SaveStore.DeleteKey(StageBestKeyPrefix + st.stageId);
        BestDistance = 0f;
        BestTime = 0f;
        SaveStore.DeleteKey(BestDistanceKey);
        SaveStore.DeleteKey(BestTimeKey);
        SaveStore.Save();
    }

    // Keeps UI elements inside the device's safe area (avoids notches/rounded
    // corners) with a comfortable margin, instead of hugging the raw screen edge.
    const float UiMargin = 28f;

    // HUD の配置の記録(2026-10-10): 同じ画面サイズ/向きなのに位置が変わったら、理由を追えるように [HUD] で出す
    string lastHudSig;
    void NoteHudLayout()
    {
        Rect a = GetBestPanelRect(), b = GetLevelExpPanelRect(), c = GetHeartsPanelRect();
        string sig = $"{Screen.width}x{Screen.height} best({a.x:F0},{a.y:F0}) lv({b.x:F0},{b.y:F0}) hp({c.x:F0},{c.y:F0})";
        if (sig == lastHudSig) return;
        StableSafeArea.Note($"[HUD] {sig} raw={Screen.safeArea} used={StableSafeArea.Rect} orient={Screen.orientation} stacked={HudStacked} choice={levelUpPending} overlay={AnyOverlayOpen} reason={StableSafeArea.LastReason}");
        lastHudSig = sig;
    }

    float SafeTop()
    {
        Rect safe = StableSafeArea.Rect;
        return Screen.height - (safe.y + safe.height);
    }

    float SafeRight()
    {
        Rect safe = StableSafeArea.Rect;
        return Screen.width - (safe.x + safe.width);
    }

    float SafeLeft() => StableSafeArea.Rect.x;
    float SafeBottom() => StableSafeArea.Rect.y;

    // ===== HUD design system (Visual Style Ver.1) =====
    // One shared strip across the top: BEST/DISTANCE (left), Lv/EXP
    // (center), HP (right) - all the same panel height and top offset, so
    // they read as one aligned HUD instead of separately-placed boxes.
    // Every size/color/font constant any panel below uses lives here, so
    // TOP/DECK/HUD can't quietly drift apart from each other over time.
    const float HudPanelHeight = 54f;
    const float HudPanelGap = 8f;
    const int HudLabelFontSize = 13;
    const int HudValueFontSize = 22;
    static readonly Color HudLabelColor = new Color(0.85f, 0.85f, 0.92f, 0.85f);
    static readonly Color HudValueColor = Color.white;
    static Color HudGoldColor => UiTheme.Mile; // 2026-10-22: UiTheme に(値は同じ)

    // 縦画面(2026-10-08、依頼E-1): 狭い幅では BEST / Lv / HP の3つが1段に入らず重なる → 1段目 = Lv/EXP(左)+HP(右)、
    // BEST → 距離 → 速度 は2段目から左の列に積む(右の列はデッキの表示)。横画面は今までどおり
    public static bool HudStacked => Screen.height > Screen.width && StableSafeArea.Rect.width / HudK < (HudPrefs.Legacy ? 168f + 380f + HeartsPanelWidth + UiMargin * 2f + 24f : 220f + LvChipW + HeartsPanelWidth + HudStyle.Margin * 2f + 24f);

    // ===== ラン中の HUD の大きさ(2026-10-10、全体点検) =====
    // HUD(BEST/距離/速度/Lv/HP/歯車/II)は画素で固定の大きさだったため、高解像度のスマホ(短辺 1080)では 720 の時の 2/3 に見え、
    // 文字が 1.3mm ほどしかなかった → 短辺 720 を基準に k 倍(1〜1.8)。配置は「720 の時の配置(設計の単位)」を k 倍した実際の画素で返す
    // (タッチの判定は今までどおり実際の画素の矩形で行える)。描く時だけ GUI.matrix を k 倍にして設計の単位の矩形で描く(BeginHud/EndHud)。
    // PC の 720p では k = 1(今までと同じ)
    // 2026-10-31: ラン中は設定「HUD の大きさ」(75/100/125%)も掛ける(ホームの画面には掛けない)
    public static float HudK => HudKBase * RunHudScale;
    static Rect HudReal(float x, float y, float w, float h) { float k = HudK; return new Rect(x * k, y * k, w * k, h * k); }
    float VSafeLeft => SafeLeft() / HudK;
    float VSafeTop => SafeTop() / HudK;
    float VSafeRight => SafeRight() / HudK;
    float VSafeBottom => SafeBottom() / HudK;
    float VW => Screen.width / HudK;
    float VH => Screen.height / HudK;
    Matrix4x4 hudKeepMatrix; float hudScopeK = 1f; int hudScopeDepth;
    void BeginHud() { if (hudScopeDepth++ > 0) return; hudKeepMatrix = GUI.matrix; hudScopeK = HudK; GUI.matrix = hudKeepMatrix * Matrix4x4.Scale(new Vector3(hudScopeK, hudScopeK, 1f)); }
    void EndHud() { if (--hudScopeDepth > 0) return; hudScopeDepth = 0; GUI.matrix = hudKeepMatrix; hudScopeK = 1f; }
    Rect V(Rect r) => hudScopeK == 1f ? r : new Rect(r.x / hudScopeK, r.y / hudScopeK, r.width / hudScopeK, r.height / hudScopeK);
    float VBestY => VSafeTop + UiMargin + (HudStacked ? HudPanelHeight + HudPanelGap : 0f);
    Rect GetBestPanelRect() => HudReal(VSafeLeft + UiMargin, VBestY, HudDistanceWidth(), HudPanelHeight);
    Rect GetDistancePanelRect() => HudReal(VSafeLeft + UiMargin, VBestY + HudPanelHeight + HudPanelGap, HudDistanceWidth(), HudPanelHeight);
    // 高速走行の視認性補正(2026-09-22) - 現在のAuto Run速度を基礎速度に対する倍率で常時表示する小さなHUD。
    // 既存の速度値(PlayerController.SpeedRatio)を参照して表示するだけで、移動速度の計算には影響しない。
    Rect GetSpeedPanelRect() => HudReal(VSafeLeft + UiMargin, VBestY + (HudPanelHeight + HudPanelGap) * 2f, HudDistanceWidth(), 30f);
    int speedHudStep = -1;
    float speedUpShownAt = -100f;
    float speedUpShownKmh;
    const float SpeedUpNoticeSeconds = 1.6f;
    [Tooltip("速度の通知を出す間隔(km/h)")] public float speedNoticeStepKmh = 20f;

    void DrawSpeedHud()
    {
        var pc = PlayerController.Instance;
        if (pc == null) return;
        float ratio = pc.SpeedRatio; // 色の判定だけに使う(表示は km/h)
        float kmh = SpeedKmh(pc.AbilityRunSpeed); // 能力としての速さ(ボス戦の停止戦でも変わらない)
        // 2026-09-30: 自然加速の上限が100km/hになったので、倍率0.25刻み(約18回)→ speedNoticeStepKmh ごとの通知に。初回描画では鳴らさない。
        int step = Mathf.FloorToInt(kmh / Mathf.Max(1f, speedNoticeStepKmh) + 0.0001f);
        if (Event.current.type == EventType.Repaint)
        {
            if (speedHudStep >= 0 && step > speedHudStep)
            {
                speedUpShownAt = Time.unscaledTime;
                speedUpShownKmh = kmh;
            }
            speedHudStep = step;
        }

        Rect r = V(GetSpeedPanelRect());
        UiBackdrop.Draw(r, 0.6f);
        // 2026-11-06: 高速時の事故ダメージの段階(100km/h 以上 = 2、130 以上 = 3 ハート)を、速度の欄の細い縁で軽く知らせる(AUTO の水色の文字とは別)
        if (AccidentDamage.Enabled)
        {
            int at = AccidentDamage.TierAt(kmh);
            if (at > 0)
            {
                Color ec = at >= 2 ? new Color(1f, 0.38f, 0.22f, 0.9f) : new Color(1f, 0.7f, 0.25f, 0.75f);
                if (at >= 2) ec.a *= 0.75f + 0.25f * Mathf.PingPong(Time.unscaledTime * 1.5f, 1f);
                float bw = at >= 2 ? 2f : 1.5f;
                UiKit.Fill(new Rect(r.x, r.y, r.width, bw), ec); UiKit.Fill(new Rect(r.x, r.yMax - bw, r.width, bw), ec);
                UiKit.Fill(new Rect(r.x, r.y, bw, r.height), ec); UiKit.Fill(new Rect(r.xMax - bw, r.y, bw, r.height), ec);
            }
        }
        var labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
        labelStyle.normal.textColor = HudLabelColor;
        // 2026-11-03(テスター「途中から勝手にジャンプしていた」): オートモードが働いている間は SPEED の代わりに AUTO(水色)。
        //  設定の「操作 → オートモード」で切れる(初期設定は ON、開始 100km/h)
        bool autoNow = HighSpeedAssist.Instance != null && HighSpeedAssist.Instance.Engaged;
        if (autoNow) labelStyle.normal.textColor = new Color(0.45f, 0.9f, 1f);
        LocGUI.Label(new Rect(r.x + 12f, r.y, 70f, r.height), autoNow ? "AUTO" : "SPEED", labelStyle);
        var valueStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
        valueStyle.normal.textColor = ratio >= 1.01f ? HudGoldColor : HudValueColor;
        LocGUI.Label(new Rect(r.x + 60f, r.y, r.width - 72f, r.height), kmh.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km/h", valueStyle);

        float since = Time.unscaledTime - speedUpShownAt;
        if (since >= 0f && since < SpeedUpNoticeSeconds)
        {
            float a = since < 0.2f ? since / 0.2f : Mathf.Clamp01((SpeedUpNoticeSeconds - since) / 0.5f);
            var nStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            Color c = HudGoldColor; c.a = a;
            nStyle.normal.textColor = c;
            float ny = ShowTakeHomeHud ? V(GetMilePanelRect()).yMax : r.yMax;
            LocGUI.Label(new Rect(r.x + 4f, ny + 2f, 220f, 22f), "SPEED UP! " + speedUpShownKmh.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km/h", nStyle);
        }
    }

    Rect GetLevelExpPanelRect() => !HudPrefs.Legacy ? GetLvChipRect() : HudStacked
        ? HudReal(VSafeLeft + UiMargin, VSafeTop + UiMargin, VW - VSafeLeft - VSafeRight - UiMargin * 2f - HeartsPanelWidth - 10f, HudPanelHeight)
        : HudReal(VW / 2f - 190f, VSafeTop + UiMargin, 380f, HudPanelHeight);
    // 2026-10-01: 幅は固定(最大HPが増えても枠を広げない)。中身は DrawHeartsPanel が枠に収まるように描く。
    const float HeartsPanelWidth = 220f;
    Rect GetHeartsPanelRect()
    {
        if (!HudPrefs.Legacy) return GetHpRectV2();
        return HudReal(VW - VSafeRight - UiMargin - HeartsPanelWidth, VSafeTop + UiMargin, HeartsPanelWidth, HudPanelHeight);
    }

    Rect GetGearButtonRect() => HudReal(VSafeLeft + UiMargin, VH - VSafeBottom - UiMargin - 52f, 52f, 52f);
    // ホーム右上(2026-10-01): 所持MILE → その下に「設定」「マルチ」を横並び(互いに重ならない、セーフエリアの内側)。
    // ボタンの高さは画面の高さに比例(スマホでも押しやすい大きさ、最小/最大あり)。
    float HomeButtonHeight => Mathf.Clamp(Screen.height * 0.075f, 46f, 100f);
    Rect GetHomeMileRect() => HomePortrait
        ? new Rect(Screen.width - SafeRight() - 16f - 190f, PortraitHome().statsY, 190f, 72f)
        : HudReal(VW - VSafeRight - UiMargin - 190f, VSafeTop + UiMargin, 190f, 72f); // 横: HUD と同じ倍率(高解像度で小さくならない)
    // 横画面の 設定/マルチ/ランキング/闘技場(2026-10-23): 所持MILE の下に1列で縦に並べる(縦画面の並びと同じ順)。
    // 以前は 2×2 で、左の列の下の段(ランキング)がガチャ機械の看板に重なっていた。右端の1列なら機械(部屋の 0.78〜0.88)と横に重ならない。
    // 出していないボタン(マルチ無し/部屋に入っている間/闘技場が未解放)の分は詰める(列に穴を空けない)
    Rect HomeChromeColumn(int kind)
    {
        int idx = 0;
        if (kind == HomeProfileKind) idx = 1;                                   // 2026-11-07 プロフィール(設定の下)
        else
        {
        if (kind >= 1) idx += 2;                                                // 設定・プロフィールの下
        if (kind >= 2 && Platform.Online.LanMultiplayer) idx++;                 // マルチ
        if (kind >= 3 && !NetSession.IsActive) idx++;                           // ランキング
        if (kind >= 4 && UnlockRules.IsArenaUnlocked && !NetSession.IsActive) idx++; // 闘技場(2026-10-31: その下に終了/端末のホームへ)
        }
        float h = HomeButtonHeight, w = h * 1.9f, gap = 8f;
        float right = Screen.width - SafeRight() - UiMargin;
        // ガチャ機械(押せる範囲)の右端より右に収める。足りない画面(4:3 など)では、ボタンの幅だけ少し狭める(字は列で1つの大きさに縮む)
        Rect mh = lastGachaMachineHitRect;
        if (mh.width > 0f && right - w < mh.xMax + 2f) w = Mathf.Max(h * 1.3f, right - (mh.xMax + 2f)); // 実際に重なる時だけ狭める
        float x = right - w;
        float y0 = GetHomeMileRect().yMax + 10f;
        // 2026-10-31: 列の下端が、下にある札(ガチャ など)や画面の下に重ならないよう、ボタンの高さを詰める(5つ並ぶ時)
        int n = 3 + (Platform.Online.LanMultiplayer ? 1 : 0) + (!NetSession.IsActive ? 1 : 0) + (UnlockRules.IsArenaUnlocked && !NetSession.IsActive ? 1 : 0) - (AppExit.HasExitButton ? 0 : 1);
        float limit = Screen.height - SafeBottom() - UiMargin;
        foreach (var sr in prevHomeSignHitRects) if (sr.width > 0f && sr.xMax > x && sr.x < x + w && sr.y > y0 + h) limit = Mathf.Min(limit, sr.y - gap);
        float fitH = (limit - y0 - gap * (n - 1)) / Mathf.Max(1, n);
        if (fitH < h) { h = Mathf.Max(h * 0.62f, fitH); gap = Mathf.Min(gap, 6f); }
        return new Rect(x, y0 + idx * (h + gap), w, h);
    }
    Rect GetHomeSettingsButtonRect() => HomePortrait ? PortraitChromeSlot(0) : HomeChromeColumn(0);
    // 2026-11-07 プロフィール: 設定の次(横画面は右の列の2番目、縦画面は下の行の2番目)。番号は既存の物と重ならない 5
    const int HomeProfileKind = 5;
    Rect GetHomeProfileButtonRect() => HomePortrait ? PortraitChromeSlot(HomeProfileKind) : HomeChromeColumn(HomeProfileKind);
    public Rect DebugHomeProfileButtonRect => GetHomeProfileButtonRect(); // 確認用(画面の画素)
    Rect GetHomeMultiButtonRect() => HomePortrait ? PortraitChromeSlot(1) : HomeChromeColumn(1);
    Rect GetHomeRankingButtonRect() => HomePortrait ? PortraitChromeSlot(2) : HomeChromeColumn(2);
    Rect GetHomeArenaButtonRect() => HomePortrait ? PortraitChromeSlot(3) : HomeChromeColumn(3);
    public Rect DebugHomeExitButtonRect => GetHomeExitButtonRect(); // 確認用(画面の画素)
    Rect GetHomeExitButtonRect() => HomePortrait ? PortraitChromeSlot(4) : HomeChromeColumn(4); // 2026-10-31: ゲーム終了(PC)/ 端末のホームへ(Android)
    // 開発版のDEBUG: 部屋の操作対象(扉/ベッド/本/肖像画/ガチャ)と重ならない、扉と本の間の床の上(画面下)。
    Rect GetHomeDebugButtonRect()
    {
        if (HomePortrait) { var pl = PortraitHome(); float dh = Mathf.Round(pl.chrome.height * 0.5f); return new Rect(pl.chrome.xMax - dh * 2.4f, pl.room.y + 8f, dh * 2.4f, dh); } // 縦: 部屋の絵の右上の角(押せる物が無い所)
        float h = Mathf.Clamp(Screen.height * 0.06f, 40f, 80f), w = h * 2.6f;
        var r = new Rect(Screen.width * 0.6f - w * 0.5f, Screen.height - SafeBottom() - UiMargin - h, w, h);
        // 2026-10-14: 扉の下の「続きから」「はじめから」(長い言語では横に広い)に重ならないよう、右へずらす
        for (int i = 4; i <= 5; i++) { Rect s = LastHomeSignHitRects[i]; if (s.width > 0 && s.Overlaps(r)) r.x = s.xMax + 12f; }
        return r;
    }

    // ---- 縦画面のホーム(2026-10-08、依頼E-2)
    // 横向きの部屋の絵を縦の画面に「覆う」で広げると扉しか見えなかった。縦では上から
    //   ロゴ → BEST / MILE → 部屋の絵(縦横比はそのまま、横の 8 割ほどを見せる) → 施設のボタン(キャラ/デッキ/合成/ガチャ) → 設定/マルチ/ランキング/闘技場
    // の順に積む。絵の上下の余りは同じ絵を暗くして埋める。部屋の物(扉/肖像画/ベッド/本/ガチャ)は今までどおり絵の上で押せ、
    // 小さくなる分は下の施設のボタンでも開ける。横画面は今までどおり
    bool HomePortrait => Screen.height > Screen.width;
    const float HomePortraitMaxVisibleFrac = 0.86f, HomePortraitMinVisibleFrac = 0.7f, HomePortraitCenterFrac = 0.53f;
    struct PortraitHomeLayout { public Rect logo, room, facility, chrome; public float statsY; }
    PortraitHomeLayout PortraitHome()
    {
        var o = new PortraitHomeLayout();
        float L = SafeLeft() + 16f, R = Screen.width - SafeRight() - 16f, T = SafeTop() + 10f;
        float B = Screen.height - SafeBottom() - 30f; // 一番下の行はビルドの表示の上
        float aw = R - L;
        float logoW = titleLogo != null ? Mathf.Min(aw * 0.8f, titleLogo.width) : aw;
        float logoH = titleLogo != null ? logoW * (titleLogo.height / (float)titleLogo.width) : 64f;
        o.logo = new Rect((Screen.width - logoW) * 0.5f, T, logoW, logoH);
        o.statsY = o.logo.yMax + 6f;
        float bh = Mathf.Clamp(Screen.height * 0.058f, 44f, 84f);
        o.chrome = new Rect(L, B - bh, aw, bh);
        float fh = Mathf.Round(bh * 1.2f);
        o.facility = new Rect(L, o.chrome.y - 10f - fh, aw, fh);
        float top = o.statsY + 72f + 10f, bottom = o.facility.y - 14f;
        float aspect = topBackground != null ? topBackground.height / (float)Mathf.Max(1, topBackground.width) : 1f / 1.5f;
        // 空いている高さいっぱいまで大きく(ただし絵の横は 7 割以上見せる。狭い画面でも 86% 以上は縮めない)
        float rh = Mathf.Max(80f, bottom - top), rw = rh / aspect;
        rw = Mathf.Clamp(rw, Screen.width / HomePortraitMaxVisibleFrac, Screen.width / HomePortraitMinVisibleFrac); rh = rw * aspect;
        if (rh > bottom - top) { rh = Mathf.Max(80f, bottom - top); rw = rh / aspect; }
        o.room = new Rect(Screen.width * 0.5f - rw * HomePortraitCenterFrac, top + Mathf.Max(0f, (bottom - top - rh) * 0.5f), rw, rh);
        return o;
    }
    // 下の行: 設定/マルチ/ランキング/闘技場(出ている物だけで幅を分ける)
    Rect PortraitChromeSlot(int slot)
    {
        var pl = PortraitHome();
        int n = 0, idx = -1;
        // 2026-11-07 プロフィール: 並びは 設定 / プロフィール / マルチ / ランキング / 闘技場 / 終了(slot の番号は今までどおり。プロフィールは HomeProfileKind = 5)
        bool[] shown = { true, Platform.Online.LanMultiplayer, !NetSession.IsActive, UnlockRules.IsArenaUnlocked && !NetSession.IsActive, AppExit.HasExitButton, true };
        int[] order = { 0, HomeProfileKind, 1, 2, 3, 4 };
        foreach (int i in order) { if (i == slot) idx = n; if (shown[i]) n++; }
        if (idx < 0 || !shown[slot]) idx = n; // 出ていない物の場所(呼ばれても画面内のどこか)
        n = Mathf.Max(1, n);
        float gap = 8f, w = (pl.chrome.width - gap * (n - 1)) / n;
        return new Rect(pl.chrome.x + Mathf.Min(idx, n - 1) * (w + gap), pl.chrome.y, w, pl.chrome.height);
    }
    // 施設のボタン(部屋の物と同じ動き)
    void DrawPortraitFacilityButtons(bool interactable, float fade)
    {
        if (!HomePortrait || fade < 0.5f) return;
        var pl = PortraitHome();
        string[] labels = { HomeSignLabels[0], HomeSignLabels[1], HomeSignLabels[2], HomeSignLabels[3] }; // 部屋の札と同じ名前(2026-10-11)
        float gap = 8f, w = (pl.facility.width - gap * 3f) / 4f;
        float fs = Mathf.Round(Mathf.Min(pl.facility.height * 0.34f, w * 0.2f));
        var rowPlan = new System.Collections.Generic.List<(Rect, string)>();
        for (int i = 0; i < 4; i++) rowPlan.Add((new Rect(pl.facility.x + i * (w + gap), pl.facility.y, w, pl.facility.height), labels[i]));
        HomeIconPlan plan = PlanHomeIconRow(rowPlan, fs);
        // 2026-11-15 縦画面(案B): ガチャのボタンの列の上に、対象の帯 + 「提供割合」
        if (!gachaResultOpen && fade > 0.05f)
            DrawGachaInfoStrip(new Rect(pl.facility.x + 3f * (w + gap), pl.facility.y, w, pl.facility.height), fade, interactable);
        for (int i = 0; i < 4; i++)
        {
            Rect b = new Rect(pl.facility.x + i * (w + gap), pl.facility.y, w, pl.facility.height);
            bool ok = i == 3 ? (interactable || (gachaResultOpen && !showNewRunConfirm && !NetDebugUI.BlocksHomeInput && !UiInputGate.Blocked)) : interactable;
            if (i == 3 && gachaResultOpen) continue; // 確認中は本体を押す(下の窓と重ねない)
            bool hit = DrawHomeIconButton(b, UiIcons.Home(HomeSignIcons[i]), labels[i], plan, primary: i == 0); // 2026-10-22: 部屋の札と同じアイコン
            if (i == 3) DimIfGachaEmpty(b, fade); // 対象のカードが無い分類: 「引けない」見た目(押しても引かず、何も使わない)
            if (!hit || !ok || fade <= 0.99f) continue;
            if (i == 0) OpenCharacterSelect();
            else if (i == 1) OpenDeckEdit();
            else if (i == 2) OpenCardFusion();
            else OnGachaMachineTapped();
        }
        if (!gachaResultOpen) DrawAdGachaButton(new Rect(pl.facility.x + 3f * (w + gap), pl.facility.y, w, pl.facility.height), interactable, fade); // 広告で1回引く(2026-10-10)
    }
    // ホームのアイコン付きボタン(2026-10-22 画面側の完成度向上): 右上の 設定/マルチ/ランキング/闘技場 と縦画面の入口の列を同じ決まりに。
    //  ・1行に「アイコン+名前」。アイコンは字の高さに合わせた大きさ(字の 1.3 倍、ボタンの高さの 52% まで)。まとまりはボタンの中央
    //  ・字の大きさは「列ごと」に1つ(PlanHomeIconRow: 列の中で一番入りにくい名前に合わせる)。同じ列で大きさがばらばらにならない
    //  ・どうしても字が小さくなりすぎる(0.55 倍未満)長い言語では、その列は字だけ(名前の方がアイコンより大事)
    struct HomeIconPlan { public bool icons, stacked; public float font; }
    const float HomeIconPerFont = 1.3f, HomeIconGap = 6f;
    float HomeIconFont(Rect r, string label, float fs)
    {
        float avail = OrnateTextW(r) - HomeIconGap;
        if (fitFontStyle == null) fitFontStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false };
        fitFontStyle.fontSize = Mathf.RoundToInt(fs);
        float k = fitFontStyle.CalcSize(new GUIContent(Loc.Auto(label))).x / Mathf.Max(1f, fs);
        float f = avail / Mathf.Max(0.01f, k + HomeIconPerFont); // 字の幅 k*f + アイコン 1.3f が入る大きさ
        return Mathf.Min(fs, Mathf.Floor(f));
    }
    HomeIconPlan PlanHomeIconRow(System.Collections.Generic.List<(Rect r, string label)> row, float fs)
    {
        float f = fs;
        foreach (var b in row) f = Mathf.Min(f, HomeIconFont(b.r, b.label, fs));
        // 2026-10-31: 横に並べると字が元の 85% より小さくなり、上下に積める高さがあるボタンは、アイコンを上・名前を下に
        if (f < fs * 0.85f && row.Count > 0 && row[0].r.height >= 44f)
        {
            float s = fs * 0.82f;
            foreach (var b in row) s = Mathf.Min(s, FitFont(b.label, OrnateTextW(b.r), fs * 0.82f));
            if (s > f) return new HomeIconPlan { icons = true, stacked = true, font = s };
        }
        if (f >= fs * 0.55f) return new HomeIconPlan { icons = true, font = f };
        float t = fs;
        foreach (var b in row) t = Mathf.Min(t, FitFont(b.label, OrnateTextW(b.r), fs));
        return new HomeIconPlan { icons = false, font = t };
    }
    bool DrawHomeIconButton(Rect r, Texture2D icon, string label, HomeIconPlan plan, bool primary)
    {
        if (icon != null && plan.stacked)
        {
            // 2026-10-31(UI 全体の改善): 狭いボタン(横画面の右の列)はアイコンを上・名前を下に(横に並べると字が小さくなりすぎた)
            bool hit2 = DrawStyledButton(r, "", plan.font, primary: primary, ornate: true);
            var st2 = UiKit.Label(plan.font, TextAnchor.MiddleCenter, true, Color.white);
            float iconS2 = Mathf.Round(r.height * 0.36f), lineH = plan.font * 1.25f;
            float top = r.y + (r.height - iconS2 - lineH) * 0.5f;
            UiIcons.Draw(new Rect(r.center.x - iconS2 * 0.5f, top, iconS2, iconS2), icon);
            LocGUI.Label(new Rect(r.x, top + iconS2 - plan.font * 0.05f, r.width, lineH), label, st2);
            return hit2;
        }
        if (icon == null || !plan.icons)
            return DrawStyledButton(r, label, Mathf.Min(plan.font, FitFont(label, OrnateTextW(r), plan.font)), primary: primary, ornate: true);
        bool hit = DrawStyledButton(r, "", plan.font, primary: primary, ornate: true);
        var st = UiKit.Label(plan.font, TextAnchor.MiddleLeft, true, Color.white);
        float iconS = Mathf.Min(r.height * 0.52f, plan.font * HomeIconPerFont);
        float tw = st.CalcSize(new GUIContent(Loc.Auto(label))).x;
        float bx = r.center.x - (iconS + HomeIconGap + tw) * 0.5f;
        UiIcons.Draw(new Rect(bx, r.y + (r.height - iconS) * 0.5f, iconS, iconS), icon);
        LocGUI.Label(new Rect(bx + iconS + HomeIconGap, r.y, tw + 4f, r.height), label, st);
        return hit;
    }

    // ボタンの文字が幅に入らない時(長い言語/縦画面の狭いボタン)だけ字を小さく(2026-10-08)
    GUIStyle fitFontStyle;
    // 2026-10-14(エステルの指摘): 飾り枠のボタンは四隅の飾りに字が掛かっていた(縦画面の Fusão de cartas など)→ 字は内側の 78% に収める
    static float OrnateTextW(Rect r) => r.width * 0.78f;
    // 2026-10-14: 折り返す文の、行の数が変わらない一番狭い幅(中央揃えで行の長さが揃い、最後の1語だけの行ができにくい)
    static float BalancedWrapWidth(string text, GUIStyle st, float maxW)
    {
        var c = new GUIContent(text);
        float h = st.CalcHeight(c, maxW), one = st.CalcHeight(new GUIContent("A"), maxW);
        if (h <= one * 1.5f) return maxW; // 1行に収まる
        float lo = maxW * 0.45f, hi = maxW;
        for (int i = 0; i < 12; i++) { float mid = (lo + hi) * 0.5f; if (st.CalcHeight(c, mid) <= h + 0.5f) hi = mid; else lo = mid; }
        return Mathf.Min(maxW, hi + 2f);
    }
    float FitFont(string text, float maxW, float fs)
    {
        if (fitFontStyle == null) fitFontStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false };
        fitFontStyle.fontSize = Mathf.RoundToInt(fs);
        float w = fitFontStyle.CalcSize(new GUIContent(Loc.Auto(text))).x;
        return w > maxW && w > 0f ? Mathf.Max(10f, Mathf.Floor(fs * maxW / w)) : fs;
    }
    Rect HomeLogoRect()
    {
        if (HomePortrait) return PortraitHome().logo;
        float lcx = bgRoomRect.width > 0f ? bgRoomRect.x + bgRoomRect.width * DoorCenterFrac : Screen.width / 2f;
        float lw = Mathf.Min(Screen.width * 0.46f, titleLogo.width);
        float lh = lw * (titleLogo.height / (float)titleLogo.width);
        return new Rect(lcx - lw / 2f, Screen.height * 0.015f, lw, lh);
    }
    public bool PreferPortrait => preferredOrientation == ScreenOrientation.Portrait;
    public void SetPreferredOrientation(bool portrait) => SetOrientationMode(portrait ? OrientationControl.Mode.Portrait : OrientationControl.Mode.Landscape);
    // 2026-10-09(依頼G): 横 / 縦 / 自動(端末の回転に従う)
    public OrientationControl.Mode OrientationMode => OrientationControl.FromSaved(preferredOrientation);
    public void SetOrientationMode(OrientationControl.Mode m)
    {
        if (OrientationMode == m) { OrientationControl.Apply(m); return; }
        preferredOrientation = OrientationControl.ToSaved(m);
        OrientationControl.Apply(m);
        SaveStore.SetInt(OrientationKey, (int)preferredOrientation);
        SaveStore.Save();
    }

#if UNITY_EDITOR
    public void DebugSetInvincible(bool on) { InvincibleMode = on; Lives = 999; }
    public void DebugSetLives(int n) { Lives = n; NetMatch.RequestDebugSetHp(n); }
#endif

    void ToggleInvincible()
    {
        InvincibleMode = !InvincibleMode;
        SaveStore.SetInt(InvincibleKey, InvincibleMode ? 1 : 0);
        SaveStore.Save();
    }

    void ToggleDebugMode()
    {
        DebugMode = !DebugMode;
        // DEBUGをOFFにしたら、見えないまま速度倍率が残らないよう必ず等倍へ戻す。
        if (!DebugMode) PlayerController.DebugSpeedScale = 1f;
        SaveStore.SetInt(DebugModeKey, DebugMode ? 1 : 0);
        SaveStore.Save();
    }

    void ToggleOrientation() => SetOrientationMode(PreferPortrait ? OrientationControl.Mode.Landscape : OrientationControl.Mode.Portrait);

    // Any tap/click starts the game or retries, EXCEPT one landing on a
    // settings button (those handle themselves via OnGUI).
    // ===== Result の入力(2026-10-06): GameOver/クリア後は Gameplay の入力より優先 =====
    public int ResultTapsAccepted { get; private set; }
    public int ResultTapsIgnored { get; private set; }
    public string LastResultTapBlock { get; private set; } = "";
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static bool DebugResultTapPending; // 自動テスト: 実際のタップと同じ判定を1回通す
#endif
    // 新しい指の押し下げ(どの指でも)/クリック/R キー。受け付けない時は why に理由(空 = 受け付ける)。
    // ・設定パネル/パネルを閉じた指のラッチ(UiInputGate)は見ない: 結果画面は新しいタップだけを見る(ラッチが実機で外れないと進めなくなる)。
    // ・画面の切り替え(遷移)中だけは待つ(二重の読み直しを防ぐ)。遷移が詰まった時は ScreenTransitionManager の見張りが外す。
    bool ResultTapThisFrame(out string why)
    {
        why = "";
        bool down = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.R);
        if (!down && !PadNav.MenuActive && GameInput.Consume(GameAction.Confirm)) down = true; // ゲームパッドの A / Enter(2026-10-06)
        if (!down && resultHomeKeyPressed) down = true; // メニュー操作中に「ホームへ戻る」を選んで決定した(2026-10-31)
        resultHomeKeyPressed = false;
        if (!down && GameInput.MouseBackDown()) down = true; // 2026-10-31: マウスの戻るボタンも Esc と同じ
        if (!down && GameInput.Consume(GameAction.Cancel)) down = true; // 戻る(B / Esc)はボタンがあっても「ホームへ」(2026-10-10: MILE 2倍のボタンが選ばれていても戻れる)
        for (int i = 0; !down && i < Input.touchCount; i++) if (Input.GetTouch(i).phase == TouchPhase.Began) down = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (DebugResultTapPending) { DebugResultTapPending = false; down = true; }
#endif
        if (!down) return false;
        if (PointerOnResultButton()) return false; // MILE 2倍のボタン(ボタンが受け取る、2026-10-10)
        if (!PointerOnResultHome()) return false;  // 2026-10-22: 指/マウスは「ホームへ戻る」の上だけ(情報の上の誤タップ・カードのスクロールで戻らない)
        if (AdManager.Showing || leavingResult || doubleBusy) why = "ad showing";
        else if (ScreenTransitionManager.Instance != null && ScreenTransitionManager.Instance.IsTransitioning) why = "screen transition";
        else if (SettingsPanel.IsVisible) why = "settings panel open";
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        else if (UiInputGate.DebugPanelOpen) why = "debug panel open";
#endif
        return true;
    }

    bool WasTappedOrClicked()
    {
        // Input Lock - see ScreenTransitionManager's own class comment;
        // swallows every tap/click while a transition is mid-flight so a
        // hasty double-tap can't fire Retry (or anything else routed
        // through this) a second time.
        if (ScreenTransitionManager.Instance != null && ScreenTransitionManager.Instance.IsTransitioning) return false;

        Vector2 screenPos;
        if (Input.GetMouseButtonDown(0)) screenPos = Input.mousePosition;
        else if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) screenPos = Input.GetTouch(0).position;
        else return false;

        if (UiInputGate.Blocked) return false; // 設定パネルが開いている/閉じた時の指
        Vector2 guiPos = new Vector2(screenPos.x, Screen.height - screenPos.y);
        if (GetGearButtonRect().Contains(guiPos)) return false;
        return true;
    }

    // Bugfix 2026-09-06, item "Boss中Distanceの根本修正". The old design
    // only ever froze MaxDistance's own VALUE while IsBossPhase was true -
    // the raw incoming `distance` (Player.transform.x - startX) kept
    // climbing normally underneath that freeze the whole time (correctly -
    // Player/World must keep moving during a Boss fight), but nothing ever
    // compensated for that climb once the freeze lifted. The very next
    // ReportDistance call after Boss Reward completed would see a `distance`
    // value far ahead of the still-frozen MaxDistance, and the existing
    // "distance > MaxDistance" branch would treat that WHOLE Boss-fight
    // movement as legitimate new progress in one lump sum (a single large
    // GainExp/HighestReachedDistance/MILE jump instead of "resume exactly
    // from the checkpoint"). Fixed by tracking exactly how much raw
    // distance accumulated between Boss Gate lock and Boss Reward
    // completion (`distanceExclusionOffset`, updated by
    // BeginBossDistanceExclusion/EndBossDistanceExclusion below) and
    // permanently subtracting that from every future raw distance before
    // it ever reaches the comparison against MaxDistance - so Distance
    // truly resumes from the checkpoint with no catch-up jump, while the
    // Player's own on-screen position/movement during the fight is
    // completely unaffected (this offset only ever touches the Distance
    // bookkeeping, never transform.position itself).
    float distanceExclusionOffset;
    float lastRawDistanceSeen;
    float bossPhaseEntryRawDistance;
    // cm単位表示用の倍精度の並行トラッキング(2026-09-22)。MaxDistance(float)は距離条件/ボス/報酬にそのまま使い、
    // こちらは表示と記録(BEST)専用。float(100,000m超で刻み0.008m以上)ではcm精度が保てないため。
    double distanceExclusionOffsetExact;
    double lastRawDistanceSeenExact;
    double bossPhaseEntryRawDistanceExact;
    public double MaxDistanceExact { get; private set; }

    // Called once, right when BossManager locks the Gate (immediately
    // after ClampMaxDistanceTo) - captures "what raw distance corresponds
    // to the moment Distance froze", the reference point EndBossDistance
    // Exclusion needs to compute how far the Player travelled during the
    // fight.
    bool bossExclusionBegun; // 2026-10-15 第4弾: 始めていない除外を終えない(マルチの JOIN はボス戦を始めないが、ボスの報酬を選び終えると End が呼ばれる)
    public int BossExclusionEndsIgnored { get; private set; }
    public void BeginBossDistanceExclusion()
    {
        // 2026-11-24: マルチではボス戦の距離の除外をしない(以前は HOST だけが除外し、JOIN は除外しない → ボスの後で端末ごとに距離がずれた)。
        //  マルチの距離は全員「実際に進んだ距離」(順位/結果が使う値と同じ)。協力の画面の距離は HOST が決めるチーム走行距離(TeamDistance)
        if (MpRun.On) { Debug.Log("[Distance] boss distance exclusion skipped (multiplayer)"); return; }
        bossExclusionBegun = true;
        bossPhaseEntryRawDistance = lastRawDistanceSeen;
        bossPhaseEntryRawDistanceExact = lastRawDistanceSeenExact;
        bossExclusionFolded = false;
    }

    // ボス戦の強化(2026-10-01): ボスが残ったままラン再開 - ここまでの戦闘中の移動を除外して、ここから距離を再び数える。
    // 遭遇の終わり(報酬の後)のEndBossDistanceExclusionでは二重に除外しない。
    bool bossExclusionFolded;
    // 2026-10-16 第6弾: 協力の復帰で置き直した距離(d)を距離の除外へ足す(距離の報酬/EXP/累計を新たに付けない)。
    // ボス戦で距離を止めている間(除外を始めて、まだ折りたたんでいない)は、その終わりの除外に含まれるので足さない
    public int WarpExclusions { get; private set; }
    public double WarpExcludedMeters { get; private set; } // 2026-11-24: 物差し(WorldRange)の補正用。置き直した分は距離の報酬からは除くが、位置の物差しからは除かない
    public void ExcludeWarpDistance(float d)
    {
        if (Mathf.Abs(d) < 0.001f) return;
        if (bossExclusionBegun && !bossExclusionFolded) { Debug.Log($"[Distance] warp {d:+0.0;-0.0}m during a held boss fight - covered by the fight's exclusion"); return; }
        float seg = MpSegPartOfWarp(d); // 2026-11-27: マルチのボス戦の区間を飛び越えた分は区間の側で除く(二重に除かない)
        if (Mathf.Abs(seg) > 0.001f) { Debug.Log($"[Distance] warp {d:+0.0;-0.0}m crosses {seg:F1}m of boss segments (excluded there)"); d -= seg; if (Mathf.Abs(d) < 0.001f) return; }
        distanceExclusionOffset += d;
        distanceExclusionOffsetExact += d;
        WarpExclusions++; WarpExcludedMeters += d;
        Debug.Log($"[Distance] warp {d:+0.0;-0.0}m excluded from the run distance (no distance MILE/EXP for it)");
    }

    public void ResumeBossDistance()
    {
        if (bossExclusionFolded || !bossExclusionBegun) return;
        distanceExclusionOffset += (lastRawDistanceSeen - bossPhaseEntryRawDistance);
        distanceExclusionOffsetExact += (lastRawDistanceSeenExact - bossPhaseEntryRawDistanceExact);
        bossExclusionFolded = true;
    }

    // Called once, right where GameManager already calls BossManager.
    // EndBossPhase() (Boss Reward completion) - folds the whole fight's
    // raw movement into the permanent exclusion offset.
    public void EndBossDistanceExclusion()
    {
        if (!bossExclusionBegun) { BossExclusionEndsIgnored++; Debug.Log("[Distance] EndBossDistanceExclusion without a begin - ignored (JOIN boss reward)"); return; }
        bossExclusionBegun = false;
        if (bossExclusionFolded) { bossExclusionFolded = false; return; } // ラン再開で除外済み
        distanceExclusionOffset += (lastRawDistanceSeen - bossPhaseEntryRawDistance);
        distanceExclusionOffsetExact += (lastRawDistanceSeenExact - bossPhaseEntryRawDistanceExact);
    }

    public void ReportDistance(float rawDistance) { ReportDistance(rawDistance, rawDistance); }

    public void ReportDistance(float rawDistance, double rawDistanceExact)
    {
        lastRawDistanceSeenExact = rawDistanceExact;
        // lastRawDistanceSeen updates unconditionally, every call, even
        // while IsBossPhase is freezing everything below this line - it's
        // what lets BeginBossDistanceExclusion/EndBossDistanceExclusion
        // above measure the fight's own raw movement independently of
        // whichever MonoBehaviour's Update() happens to run first this
        // frame.
        lastRawDistanceSeen = rawDistance;
        // 開発用の闘技場(2026-10-04): 距離は「距離条件」のまま止める(敵の強さにだけ使う。距離のイベント/EXP/解放/保存を起こさない)
        if (ArenaMode.Active || TutorialMode.Active) return; // 操作の練習(2026-10-07)も同じ
        if (EscapeFrozen) return; // 脱出の成功の確定後: 演出の減速で進んだ分は数えない(2026-10-24)
        if (NetMatch.TimeUpFrozen) return; // 2026-12-03 VERSUS の時間切れ: 結果(HOST の順位)が出るまでの数秒に走った分は数えない = 順位表・RESULT・MILE が同じ距離
        MpSegmentTick(); // 2026-11-27: マルチのボス戦の区間(関門〜止まる所)は誰の距離にも数えない(GameManager.BossSegments.cs)
        float distance = rawDistance - distanceExclusionOffset;

        // Distance Level Design Ver.1.1, item 1 - Boss Gate: while a Boss
        // checkpoint is active (BossManager.IsBossPhase - reused directly
        // as the gate flag rather than a second, easy-to-desync bool),
        // Distance itself stops advancing entirely, even though the
        // player's own transform.position.x (what `rawDistance` is computed
        // from) keeps climbing normally - Player/Auto Run/Ground Scroll/
        // Background Scroll/Enemy Battle/Player操作 are all completely
        // untouched by this, since none of them read GameManager.
        // MaxDistance at all. This early-return is the ENTIRE gate.
        if (BossManager.Instance != null && BossManager.Instance.HoldsRun && !MpRun.On) return; // ラン再開後はボスが残っていても距離が進む / 2026-11-24: マルチは止めない(上の除外と同じ理由)

        double distanceExact = rawDistanceExact - distanceExclusionOffsetExact;
        if (distanceExact > MaxDistanceExact) MaxDistanceExact = distanceExact;

        if (distance > MaxDistance)
        {
            float delta = distance - MaxDistance;
            // 累計走行距離(2026-10-01、100mごとに保存)。2026-10-07: CONTINUE で戻った区間(このランで既に走った所まで)は足さない。
            // ラスダンの距離は数えない(解放条件は通常3マップの合計)
            // 2026-10-15 第3弾: 再開でラン中の状態(HighestReachedDistance も)をチェックポイントへ戻すようになったので、
            // 「このランで実際に走った一番遠い所」は記録の控え(RunLedger.maxReached、中断でも戻さない)も見る(走り直しの区間を二重に足さない)
            double ledgerReached = RunLedger.Current != null ? RunLedger.Current.maxReached : 0.0;
            float newGround = distance - Mathf.Max(MaxDistance, Mathf.Max(HighestReachedDistance, (float)ledgerReached));
            RunLedger.OnDistance(distance, newGround > 0f ? newGround : 0f); // 2026-10-08: 累計は成功した時だけ確定(RunLedger.CommitSuccess)
            MaxDistance = distance;
            GainExp(delta * expPerMeter * ExpMultDistance); // カードの EXP(1つの枠 + 曲線、GameManager.CardStats)
            UnlockManager.CheckUnlocks(MaxDistance);

            // Item 12 - tracked unconditionally (not just past
            // escapeMinDistance), so it stays correct even for the very
            // first Boss Checkpoint.
            if (MaxDistance > HighestReachedDistance) HighestReachedDistance = MaxDistance;
            UnlockRules.OnRunDistance(activeRunStageId, MaxDistance); // 2026-10-08: ラン中は仮判定だけ(正式な解放は帰還した時)

            // Item 11 - "強制終了による逃げ対策": keeps the interrupt-state
            // save (HP/RunMile/build/HighestReachedDistance) reasonably
            // fresh without writing to disk every frame - once per 100m is
            // cheap and frequent enough that an app kill can't lose much.
            if (Mathf.FloorToInt(MaxDistance / 100f) > Mathf.FloorToInt((MaxDistance - delta) / 100f))
            {
                RequestInterruptSave(); // 2026-10-10: 戦闘中は間引いて保存(Android の保存は毎回 XML を書き直す)
            }
        }
    }

    // Distance Level Design Ver.1.1, item 1 - called once by BossManager at
    // the exact moment a Boss Gate locks, so the displayed/tracked Distance
    // snaps to EXACTLY the gate's own checkpoint value (e.g. 1000.0) rather
    // than whatever fractional overshoot (e.g. 1000.03) happened to trigger
    // it the same frame. Deliberately bypasses GainExp/UnlockManager -
    // this is a correction to an already-reported distance, not new
    // progress.
    public void ClampMaxDistanceTo(float value)
    {
        MaxDistance = value;
        MaxDistanceExact = value;
    }

    // Accumulates EXP and rolls over into as many level-ups as it covers
    // (in case a big lump sum, e.g. a boss kill, crosses more than one
    // threshold at once). Suspended while a level-up choice is already
    // pending - the game is paused then anyway, so nothing would visibly
    // change, and it avoids queuing up a second choice before the first is
    // resolved.
    void GainExp(float amount)
    {
        // マルチプレイPhase 2.5: マルチでは選択中も世界(=距離/撃破)が進むため、その間のEXPは捨てずに
        // 貯め、レベルアップは選択が終わってから順に出す(pendingLevelUpCountの既存の後回し処理)。
        if (amount <= 0f || (levelUpPending && !NetMatch.Active)) return;
        if (BlockExpGain || EscapeFrozen) return;

        // "EXP UP" cards raise expGainMultiplier above 1 - applied once
        // here so it covers every EXP source (distance, kills, bosses)
        // uniformly instead of needing a multiplier at each call site.
        amount *= expGainMultiplier;

        TotalExpEarned += amount;
        Exp += amount;
        while (Exp >= ExpToNext)
        {
            Exp -= ExpToNext;
            Level++;
            ApplyLevelHp(); // 2026-11-06 ラン中のレベルで最大HP(DifficultyTuning.levelHpEvery)
            ExpToNext = expBaseForLevel2 + expGrowthPerLevel * (Level - 1);
            CpuParty.OnLeaderLevelUp(); // CPU サポート: 仲間も1枚取る(止めない)
            TriggerLevelUpChoice();
        }
    }

    // Presentation Priority pass - Boss Spawn/Defeat outranks Level Up (see
    // the class-level priority list this pass introduced). If a Boss
    // Milestone Presentation is currently playing, the level-up itself
    // (HP refill, card draw, Time.timeScale pause, RewardCardSequence) is
    // deferred rather than started concurrently - see
    // levelUpDeferredPending/Update() for where it actually resumes.
    // Otherwise this is exactly the original TriggerLevelUpChoice, just
    // renamed to RunLevelUpChoice so the deferral wrapper below could reuse
    // its name at the call site (GainExp) without changing that caller.
    // Bugfix 2026-09-08 (Bug #001 - root cause confirmed via diagnostic
    // Freeze Snapshot) - "Boss Phase中はLevel Up Card Choiceを開始しない"。
    // 以前はBoss Presentation実行中/既存choice実行中のみdeferしており、
    // BossManager.IsBossPhase自体は見ていなかった - そのためBoss撃破時の
    // EXP付与(RegisterBossDefeat -> GainExp、Boss自身のFinalHitAndDie死亡
    // コルーチン内の、BossManager.OnDragonDefeated()/CheckEncounterComplete()
    // より前の行で呼ばれる)がLevel Up閾値を跨ぐと、**他のBossがまだ生存/
    // 戦闘中の複数Boss Encounterであっても**Level Up Card Choiceがその場
    // で即座に開始されてしまい、Boss Presentation/Combat/Defeat/Rewardの
    // Stateと衝突していた - 実際に「rewardCardSequence OK, starting
    // sequence...」表示中にBossがまだ生存しているFreeze Snapshotスクリー
    // ンショットで確認された、Bug #001の確定した根本原因の1つ。
    //
    // 同時に見つかったもう1つのバグも修正: levelUpDeferredPendingが単純な
    // boolだったため、GainExpのwhileループが1回のEXP付与で複数Levelを
    // 跨いだ場合(大きなEXPジャンプ、または複数Boss撃破分が積み重なった
    // 場合)、2回目以降のTriggerLevelUpChoice()呼び出しは同じboolを
    // 再度trueにするだけで、**1つ分のLevel Up Choiceしか実際には開始
    // されず、残りは静かに消失していた**。pendingLevelUpCountをカウンタ
    // 化し、呼ばれた回数だけ確実にインクリメント、実際に1つ開始した時だ
    // けデクリメントする形にしたので、N回同時にLevel Upしても必ずN回分の
    // Card Choiceが順番に(1つ解決してから次を開始)処理される。
    int pendingLevelUpCount;

    void TriggerLevelUpChoice()
    {
        pendingLevelUpCount++;
        TryStartNextPendingLevelUp();
    }

    // Boss Phase(Spawn Presentation/Combat/Defeat Presentation/Reward -
    // BossManager.IsBossPhaseがtrueである全期間)が、既存の2つのBoss
    // Presentationと同じ優先順位でLevel Upより優先される。呼ぶたびに
    // pendingLevelUpCountが1つ消化できたかどうかを返す - UpdateDeferredLevelUp
    // からも同じロジックをそのまま再利用する。
    bool TryStartNextPendingLevelUp()
    {
        if (pendingLevelUpCount <= 0) return false;
        if (IsNetChoiceBlocked(out _)) return false; // マルチ: Run終了/脱落/DOWN中は開かない(UpdateDeferredLevelUpが扱う)

        // 2026-10-15 第4弾: 各マップのラッシュのボスとボスの間は、後回しのレベルアップを出してよい(BossManager.RushChoiceWindow)
        bool bossPhaseActive = BossManager.Instance != null && BossManager.Instance.IsBossPhase && !BossManager.Instance.RushChoiceWindow;
        if (IsBossPresentationActive() || levelUpPending || bossPhaseActive || ChoiceUiBusy || UltimateArt.DefersChoices)
        {
            if (bossPhaseActive) LogBoss($"LevelUpDeferred(BossPhase, pending={pendingLevelUpCount})");
            Debug.Log($"[PresentationPriority] Level Up deferred (pending={pendingLevelUpCount}, bossPhaseActive={bossPhaseActive}) - Boss Presentation/Boss Reward/Boss Phase active");
            return false;
        }

        pendingLevelUpCount--;
        RunLevelUpChoice();
        return true;
    }

    // Presentation Priority pass - Boss Spawn/Defeat outranks Level Up.
    // Combines both Boss Presentations (Milestone entrance AND Defeat/
    // Clear) behind one check, used by TriggerLevelUpChoice and
    // UpdateDeferredLevelUp - in practice the two never overlap (a
    // milestone's own entrance presentation always finishes long before
    // that same boss is ever killed), but checking both keeps this correct
    // even if that ever changes.
    bool IsBossPresentationActive()
    {
        bool milestoneActive = BossMilestonePresentation.Instance != null && BossMilestonePresentation.Instance.IsRunning;
        bool defeatActive = BossDefeatPresentation.Instance != null && BossDefeatPresentation.Instance.IsRunning;
        return milestoneActive || defeatActive || BossFinish.AnyRunning; // BOSS FINISH の見た目の間はレベルアップ/報酬の選択を待つ
    }

    // Presentation Priority pass - fields backing the deferral above.
    // levelUpDeferredTimer counts down in real time (unscaled) once the
    // Boss Presentation/Boss Phase actually finishes, so "Boss Presentation
    // 終了 -> Gameplayを正常状態へ戻す -> 0.3〜0.5秒待つ -> Pending Level Up
    // があれば開始" holds even though gameplay itself has already resumed
    // at normal Time.timeScale by that point.
    float levelUpDeferredTimer = -1f;
    public float levelUpDeferredResumeDelay = 0.4f;

    // Presentation Priority pass - called every frame from Update()
    // (mid-run only, same as heartDamageFlashTimer/DebugMode above). Not
    // reached at all while pendingLevelUpCount is 0, so this is a no-op
    // the overwhelming majority of the time.
    void UpdateDeferredLevelUp()
    {
        if (pendingLevelUpCount <= 0) return;

        // マルチ(2026-09-28): Run終了/脱落なら残りを捨てる。CO-OPのDOWN中は復活まで出さずに待つ。
        if (IsNetChoiceBlocked(out bool dropQueued))
        {
            if (dropQueued)
            {
                Debug.Log($"[NET][CHOICE] {pendingLevelUpCount} queued Level Up(s) dropped - {NetChoiceBlockReason()}");
                pendingLevelUpCount = 0;
            }
            levelUpDeferredTimer = -1f;
            return;
        }

        // Presentation Priority pass - Player Death/Game Clear outranks
        // Level Up: if the run already ended while this was waiting
        // (e.g. the player died mid-boss-fight, after the Boss Presentation
        // itself finished but before this buffer ran out), drop every
        // remaining deferred level-up outright instead of popping the card
        // UI open on top of an already-finished run.
        if (IsGameOver)
        {
            Debug.Log($"[PresentationPriority] {pendingLevelUpCount} deferred Level Up(s) cancelled - run already ended");
            pendingLevelUpCount = 0;
            levelUpDeferredTimer = -1f;
            return;
        }

        bool bossPhaseActive = BossManager.Instance != null && BossManager.Instance.IsBossPhase && !BossManager.Instance.RushChoiceWindow; // 2026-10-15 第4弾
        if (IsBossPresentationActive() || levelUpPending || bossPhaseActive || ChoiceUiBusy || UltimateArt.DefersChoices)
        {
            levelUpDeferredTimer = -1f; // reset the buffer - only starts counting once every one of these actually clears
            return;
        }

        if (levelUpDeferredTimer < 0f) levelUpDeferredTimer = levelUpDeferredResumeDelay;
        levelUpDeferredTimer -= Time.unscaledDeltaTime;
        if (levelUpDeferredTimer <= 0f)
        {
            levelUpDeferredTimer = -1f;
            Debug.Log($"[PresentationPriority] Deferred Level Up starting now (pending before this={pendingLevelUpCount})");
            TryStartNextPendingLevelUp();
        }
    }

    // Item 6/7 - "既存Level Upの3択システムを可能な限り再利用" - triggered
    // by BossManager once a Boss encounter (all its bosses) is fully
    // cleared. Same Presentation-priority deferral as Level Up (waits for
    // the Boss Defeat Presentation banner to finish, then a short buffer).
    // Bugfix 2026-09-06 - "Boss撃破後にゲームが停止する", item 2 (根本原因
    // まで追跡するための状態ログ). Logs the exact set of flags the report
    // asked to track, at every named stage of the Boss Reward pipeline.
    // DebugMode-gated (existing project convention for diagnostic logs) -
    // enable Debug Mode before reproducing to capture the full trail via
    // logcat/Console. Deliberately reads every value fresh each call rather
    // than caching, since the whole point is to see it change (or fail to
    // change) across stages.
    public void LogBossRewardStage(string stage)
    {
        if (!DebugMode) return;
        bool? sequenceRunning = rewardCardSequence != null ? rewardCardSequence.IsRunning : (bool?)null;
        bool? sequenceWaiting = rewardCardSequence != null ? rewardCardSequence.IsWaitingForSelection : (bool?)null;
        Debug.Log($"[BossRewardTrace] {stage}: timeScale={Time.timeScale:F2}  IsBossPhase={(BossManager.Instance != null ? BossManager.Instance.IsBossPhase : (bool?)null)}  levelUpPending={levelUpPending}  pendingChoiceKind={pendingChoiceKind}  bossRewardDeferredPending={bossRewardDeferredPending}  RewardSequence.IsRunning={sequenceRunning}  RewardSequence.IsWaitingForSelection={sequenceWaiting}  HasStarted={HasStarted}  IsGameOver={IsGameOver}  MaxDistance={MaxDistance:F1}");
    }

    // Bugfix 2026-09-07 (Bug #001 - "Boss中/Boss撃破後にGameplayが停止する")
    // - the exact [BOSS] tag/field set the bug report itself asked for,
    // covering the WHOLE encounter flow end-to-end (PhaseStart -> ... ->
    // GameplayResume) verbatim against the report's own flow diagram. Kept
    // deliberately separate from LogBossRewardStage/[BossRewardTrace] above
    // (that one already covers the Boss Reward sub-pipeline in finer detail
    // with its own field set) rather than merging the two - both are
    // DebugMode-gated and harmless to leave in permanently.
    public void LogBoss(string tag)
    {
        RewardLedger.Note("Boss:" + tag, $"bossKills={BossKillCount} bossMile={RunBossMile}");
        // Bugfix 2026-09-08 (Bug #001 診断フェーズ) - fed into BossDiagnostics'
        // Ring Buffer unconditionally (NOT gated on DebugMode) - the whole
        // point of this diagnostic phase is catching an elusive freeze that
        // might happen during an ordinary play session where DebugMode was
        // never turned on, so the buffer that a freeze snapshot dumps must
        // already have real history in it regardless. Only the console
        // Debug.Log below (existing behavior) stays DebugMode-gated, so a
        // normal build's logcat isn't spammed by default.
        BossDiagnostics.LogEvent(tag);
        if (!DebugMode) return;
        Debug.Log($"[BOSS] {tag}  timeScale={Time.timeScale:F2}  IsBossPhase={(BossManager.Instance != null ? BossManager.Instance.IsBossPhase : (bool?)null)}  HasStarted={HasStarted}  levelUpPending={levelUpPending}  pendingChoice={pendingChoiceKind}  InputEnabled={Time.timeScale > 0f}  MaxDistance={MaxDistance:F1}");
    }

    // Bugfix 2026-09-08 (Bug #001 診断フェーズ) - narrow, read-only surface
    // purely for BossDiagnostics (a separate class - see its own comment for
    // why this lives outside GameManager) to read otherwise-private state
    // for its Freeze Snapshot/state-transition polling. None of these add
    // new behavior, they just expose what already exists.
    public bool LevelUpPending => levelUpPending;
    // 2026-10-14(実機の不具合: カード選択の上に天井の針の「!」が出ていた): ラン中に画面を開いている間(カード選択とその開閉の演出 / ポーズ /
    //   サブ画面 / 設定・確認などの共通の画面)。IMGUI は uGUI(カード選択)より必ず手前に描かれるので、世界に付いた表示
    //   (障害物の赤い縁・名前の札・警告・コンボ等)はこの間は描かない。RunScreenOpen は結果の画面(ゲームオーバー)も含む
    public bool RunMenuOpen => levelUpPending || IsRewardSequenceRunning || showPauseMenu || AnyOverlayOpen || UiInputGate.ModalOpen;
    public bool RunScreenOpen => IsGameOver || RunMenuOpen;
    bool CardChoiceShowing => levelUpPending || IsRewardSequenceRunning; // カード選択とその開閉の演出
    public int LastUnlockToastFrame { get; private set; } = -100; // 確認用(2026-10-14)
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public void DebugShowUnlockToast(UnlockDefinition def) { currentUnlockAnnouncement = def; unlockAnnounceTimer = 30f; } // 確認用: お知らせを出す(長めに)
#endif
    public bool LevelUpDeferredPending => pendingLevelUpCount > 0;
    public int PendingLevelUpCount => pendingLevelUpCount;
    public int BossRewardChoicesStarted { get; private set; }
    public bool BossRewardDeferredPending => bossRewardDeferredPending;
    public PendingChoiceKind CurrentPendingChoiceKind => pendingChoiceKind;
    public bool IsRewardSequenceRunning => rewardCardSequence != null && rewardCardSequence.IsRunning;
    public bool IsRewardSequenceWaitingForSelection => rewardCardSequence != null && rewardCardSequence.IsWaitingForSelection;
    public bool IsBossPresentationActivePublic => IsBossPresentationActive();

    public void TriggerBossRewardChoice()
    {
        LogBossRewardStage("BossRewardStart (TriggerBossRewardChoice entry)");
        // 開発用の闘技場: ボスの報酬のカード選択は出さない(遭遇を終えるだけ)
        if (ArenaMode.Active) { if (BossManager.Instance != null) BossManager.Instance.EndBossPhase(); return; }
        if (IsBossPresentationActive() || levelUpPending || ChoiceUiBusy || UltimateArt.DefersChoices)
        {
            if (bossRewardDeferredPending && !QaLegacyRewardMerge) { bossRewardDeferredExtra++; BossRewardsQueuedExtra++; }
            bossRewardDeferredPending = true;
            LogBossRewardStage("BossRewardStart -> deferred (Presentation/LevelUp active)");
            return;
        }
        // Bug #001 診断フェーズ (2026-09-08), 項目8 - "DisableBossRewardSequence"
        // 比較Toggle。ONの間はカード選択UI自体を丸ごとスキップし、Boss撃破
        // →Checkpoint→EndBossPhase→Gameplay Resumeだけを即座に行う -
        // RewardCardSequence側がFreeze原因候補かどうかを切り分けるための
        // 診断専用の分岐(本仕様として削除するものではない)。
        if (BossDiagnostics.DisableBossRewardSequence)
        {
            SkipBossRewardChoice();
            return;
        }
        RunBossRewardChoice();
    }

    // Bug #001 診断フェーズ - RunBossRewardChoiceの空プール分岐と全く同じ
    // 「カードは出さないが、Boss Reward処理としては正常完了」の後始末を、
    // DisableBossRewardSequence診断Toggle専用にもう一度呼べる形にしたもの。
    void SkipBossRewardChoice()
    {
        LogBossRewardStage("RunBossRewardChoice: DisableBossRewardSequence -> skip straight to SaveCheckpoint");
        LogBoss("RewardStart (skipped by DisableBossRewardSequence)");
        try
        {
            SaveCheckpoint();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[BossReward] SaveCheckpoint threw (DisableBossRewardSequence path) - continuing the resume regardless: " + e);
        }
        LogBoss("CheckpointSaved");
        if (BossManager.Instance != null) BossManager.Instance.EndBossPhase();
        EndBossDistanceExclusion();
        LogBoss("EndBossPhase");
        UnlockEscape();
        LogBossRewardStage("GameplayResume/InputResume/DistanceResume (DisableBossRewardSequence path)");
        LogBoss("GameplayResume");
        LogBoss("RewardEnd");
    }

    float bossRewardDeferredResumeDelay = 0.4f;
    // Bugfix 2026-09-06 - "Boss撃破後にゲームが停止する". This deferral wait
    // (for IsBossPresentationActive()/levelUpPending to clear) had NO
    // timeout at all - if either Presentation's IsRunning ever got stuck
    // true (an uncaught exception mid-coroutine leaves it exactly like
    // that; Unity just logs the error and abandons the routine, it doesn't
    // crash), RunBossRewardChoice() would simply never fire. Since
    // IsBossPhase now only clears once Boss Reward actually completes (the
    // Boss戦中Distance停止 fix from the previous pass), that stuck wait
    // ALSO meant Distance/Enemy Spawn stayed frozen forever - a
    // previously-invisible edge case (the old code unfroze Distance at the
    // boss's own death, before this wait even began) turned newly visible
    // by that same fix. bossRewardStuckTimer accumulates ONLY while
    // genuinely stuck waiting on a Presentation (reset the instant it
    // isn't), and forces the reward through after a duration no legitimate
    // Presentation should ever take.
    float bossRewardStuckTimer;
    const float BossRewardStuckTimeoutSeconds = 12f;

    void UpdateDeferredBossReward()
    {
        if (!bossRewardDeferredPending) return;

        if (IsGameOver)
        {
            bossRewardDeferredPending = false;
            bossRewardDeferredExtra = 0;
            bossRewardDeferredTimer = -1f;
            bossRewardStuckTimer = 0f;
            return;
        }

        if (IsBossPresentationActive() || levelUpPending || ChoiceUiBusy || UltimateArt.DefersChoices)
        {
            bossRewardDeferredTimer = -1f;
            // 2026-12-04 依頼H: レベルアップの選択が開いている間(levelUpPending / 閉じる演出 ChoiceUiBusy)は数えない。以前は 12 秒で
            //  ボス報酬を割り込ませ、開いていたレベルアップの画面を畳んでそのカードを失わせていた(JOIN はボス戦中でもレベルアップが出る)。
            //  選択そのものが詰まった時は 30 秒の安全網(UpdatePendingChoiceWatchdog)と StallGuard が戻す
            if (QaLegacyH || !(levelUpPending || ChoiceUiBusy)) bossRewardStuckTimer += Time.unscaledDeltaTime;
            else bossRewardStuckTimer = 0f;
            // Bug #001 診断フェーズ, 項目11 - DisableSafetyTimersが立って
            // いる間は、この安全弁自体は「詰まった」まま維持する(強制解決
            // しない) - 原因がタイムアウトで隠れてしまうのを防ぐための
            // 診断専用ガード。
            if (!BossDiagnostics.DisableSafetyTimers && bossRewardStuckTimer >= BossRewardStuckTimeoutSeconds)
            {
                Debug.LogWarning("[BossReward] Deferred wait exceeded " + BossRewardStuckTimeoutSeconds + "s (a Presentation's IsRunning is stuck true) - forcing Boss Reward through anyway."
                    + $" milestone={(BossMilestonePresentation.Instance != null && BossMilestonePresentation.Instance.IsRunning)} defeat={(BossDefeatPresentation.Instance != null && BossDefeatPresentation.Instance.IsRunning)} finish={BossFinish.AnyRunning} levelUpPending={levelUpPending} choiceBusy={ChoiceUiBusy} ult={UltimateArt.DefersChoices} extra={bossRewardDeferredExtra}");
                TakeDeferredBossReward();
                bossRewardStuckTimer = 0f;
                RunBossRewardChoice();
            }
            return;
        }
        bossRewardStuckTimer = 0f;

        if (bossRewardDeferredTimer < 0f) bossRewardDeferredTimer = bossRewardDeferredResumeDelay;
        bossRewardDeferredTimer -= Time.unscaledDeltaTime;
        if (bossRewardDeferredTimer <= 0f)
        {
            TakeDeferredBossReward();
            bossRewardDeferredTimer = -1f;
            RunBossRewardChoice();
        }
    }

    // 後回しの選択を1つ出す。まだ残っていれば(後回しの間に倒されたボスの分)後回しのまま = 今の選択が終わった後に出る
    void TakeDeferredBossReward()
    {
        if (bossRewardDeferredExtra > 0) { bossRewardDeferredExtra--; bossRewardDeferredPending = true; }
        else bossRewardDeferredPending = false;
    }

    // Bugfix 2026-09-06 - "Boss撃破後にゲームが停止する", second half. Even
    // once RunBossRewardChoice/RunLevelUpChoice actually starts the paused
    // card-choice UI, an uncaught exception partway through
    // RewardCardSequence.RunSequence (before it reaches onApply) would
    // leave Time.timeScale/levelUpPending stuck exactly like the deferred-
    // wait case above - and, same as that case, Distance/Enemy Spawn now
    // stay frozen with it (see bossRewardStuckTimer's own comment). This is
    // the outermost safety net: however long levelUpPending has been true,
    // if it's unreasonably long (RewardCardSequence's OWN 20s tap-timeout
    // means a legitimate Level Up/Boss Reward always resolves well under
    // this), force everything back to a playable state - Time.timeScale=1,
    // the pending choice cleared, and (Boss Reward only) the exact same
    // Checkpoint/EndBossPhase/UnlockEscape a normal resolution would have
    // done, so the player is never left worse off than a real pick would
    // have left them.
    float pendingChoiceStuckTimer;
    const float PendingChoiceStuckTimeoutSeconds = 30f;
    // 2026-12-04 依頼H: 直す前の動きと比べる試験用(開発版の起動引数 -qaLegacyH)。製品は常に false
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static bool QaLegacyH = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-qaLegacyH") >= 0;
    // 2026-12-05 依頼I: 同じく直す前の動き(-qaLegacyI)。JOIN の被ダメージの決め方の比較用
    public static bool QaLegacyI = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-qaLegacyI") >= 0;
#else
    public const bool QaLegacyH = false;
    public const bool QaLegacyI = false;
#endif

    // ===== 停止の安全ネット(2026-10-01「たまにカード選出後に止まる」) =====
    // 30秒のwatchdogより手前で、「止まっている理由が実際にはもう無い」状態を約1秒で見つけて戻す。
    // 戻した時は必ず [StallGuard] としてログ(FreezeDiagnostics)に残す = 起きた種類が後から分かる。
    //  A: 選択待ち(levelUpPending)なのに選択画面が動いていない → 同じ3枚をもう一度出す(2回まで)。出せなければ選択無しで解決
    //  B: 選択待ち/ポーズメニューの停止理由だけが残っている → 理由を外す
    //  C: ボス登場演出のスロー(演出の層)だけが残っている → 演出の層を終える
    const float StallGuardSeconds = 1.0f;
    const float PresentationDriveMaxSeconds = 12f;
    float stallOrphanChoiceTimer, stallOrphanPauseTimer, stallOrphanPresentationTimer;
    int stallChoiceReoffers;
    public static int StallGuardRecoveries;
    // 確認用(-qaStall): 修正前の動き(閉じる演出中の次の選択を黙って捨てる / 安全ネット無し)に戻す。通常は常にfalse
    public static bool QaLegacyStallBehaviour;
    bool ChoiceUiBusy => !QaLegacyStallBehaviour && IsRewardSequenceRunning;
    public static string LastStallGuard = "";

    void StallGuardReport(string what)
    {
        StallGuardRecoveries++;
        LastStallGuard = what;
        string msg = $"[StallGuard] {what} (d={MaxDistance:F0}m, reasons={TimeControl.DescribeActiveReasons()}, seqStep={RewardCardSequence.DebugStep})";
        Debug.LogWarning(msg);
        FreezeDiagnostics.LogEvent(msg);
        if (Debug.isDebugBuild) FreezeDiagnostics.ShowToast("停止を自動回復: " + what);
    }

    void UpdateStallGuards()
    {
        if (BossDiagnostics.DisableSafetyTimers || !HasStarted || QaLegacyStallBehaviour) return;
        float dt = Time.unscaledDeltaTime;

        // A
        bool seqUp = rewardCardSequence != null && rewardCardSequence.IsRunning;
        if (!levelUpPending) stallChoiceReoffers = 0;
        if (levelUpPending && !seqUp && !IsGameOver)
        {
            stallOrphanChoiceTimer += dt;
            if (stallOrphanChoiceTimer >= StallGuardSeconds)
            {
                stallOrphanChoiceTimer = 0f;
                RecoverOrphanChoice();
            }
        }
        else stallOrphanChoiceTimer = 0f;

        // B
        bool orphanChoicePause = TimeControl.IsPausedBy(pendingChoiceTimeOwner) && !levelUpPending;
        bool orphanMenuPause = TimeControl.IsPausedBy(pauseMenuTimeOwner) && !showPauseMenu;
        if (orphanChoicePause || orphanMenuPause)
        {
            stallOrphanPauseTimer += dt;
            if (stallOrphanPauseTimer >= StallGuardSeconds)
            {
                stallOrphanPauseTimer = 0f;
                if (orphanChoicePause) TimeControl.Resume(pendingChoiceTimeOwner);
                if (orphanMenuPause) TimeControl.Resume(pauseMenuTimeOwner);
                StallGuardReport(orphanChoicePause ? "選択待ちの停止理由だけが残っていた" : "ポーズメニューの停止理由だけが残っていた");
            }
        }
        else stallOrphanPauseTimer = 0f;

        // C
        bool presRunning = BossMilestonePresentation.Instance != null && BossMilestonePresentation.Instance.IsRunning;
        bool presOrphan = TimeControl.IsPresentationDriving && (!presRunning || TimeControl.PresentationDriveSeconds > PresentationDriveMaxSeconds);
        if (presOrphan)
        {
            stallOrphanPresentationTimer += dt;
            if (stallOrphanPresentationTimer >= StallGuardSeconds)
            {
                stallOrphanPresentationTimer = 0f;
                TimeControl.EndPresentationDrive(null);
                StallGuardReport(presRunning ? "ボス登場演出のスローが長すぎた" : "ボス登場演出のスローだけが残っていた");
            }
        }
        else stallOrphanPresentationTimer = 0f;
    }

    void RecoverOrphanChoice()
    {
        bool boss = pendingChoiceKind == PendingChoiceKind.BossReward;
        if (stallChoiceReoffers < 2 && rewardCardSequence != null && pendingChoices != null && pendingChoices.Length > 0)
        {
            stallChoiceReoffers++;
            var cards = new RewardCardData[pendingChoices.Length];
            for (int i = 0; i < pendingChoices.Length; i++) cards[i] = MakeChoiceCardData(pendingChoices[i]);
            if (!NetMatch.Active) TimeControl.Pause(pendingChoiceTimeOwner);
            bool ok = rewardCardSequence.StartSequence(cards, ApplyUpgradeByCardId, boss ? "BOSS REWARD" : "LEVEL UP");
            StallGuardReport($"選択待ちなのに選択画面が無かった → もう一度出した({pendingChoiceKind}, {stallChoiceReoffers}回目, ok={ok})");
            if (ok) return;
        }
        // 出せない: 30秒watchdogと同じ「選択無しで解決」を今すぐ行う
        StallGuardReport($"選択待ちなのに選択画面が出せない → 選択無しで解決({pendingChoiceKind})");
        pendingChoiceStuckTimer = PendingChoiceStuckTimeoutSeconds;
        UpdatePendingChoiceWatchdog();
    }

    // StartSequenceが断る = 選択待ちでないのに選択画面が開いたまま(食い違い)。古い画面を畳んで今回の選択を出す
    void StartChoiceSequence(RewardCardData[] cards, string text)
    {
        if (rewardCardSequence.StartSequence(cards, ApplyUpgradeByCardId, text)) return;
        rewardCardSequence.ForceReset();
        rewardCardSequence.StartSequence(cards, ApplyUpgradeByCardId, text);
        StallGuardReport($"選択画面が食い違って開いていた → 畳んで{text}を出し直した");
    }

    void UpdatePendingChoiceWatchdog()
    {
        if (!levelUpPending)
        {
            pendingChoiceStuckTimer = 0f;
            return;
        }

        // 2026-12-04 依頼H: カードが出て選べる間(IsWaitingForSelection)は数えない。選択画面には自分の 30 秒の自動選択があるが、
        //  こちらは開く演出(1〜2秒)の分だけ先に 30 秒に届き、カードを付けずに閉じていた(放っておくとカードが消えた)
        if (QaLegacyH || !IsRewardSequenceWaitingForSelection) pendingChoiceStuckTimer += Time.unscaledDeltaTime;
        // Bug #001 診断フェーズ, 項目11 - DisableSafetyTimers中はこの最終
        // 安全弁も発動させず、詰まった状態をそのまま保持する。
        if (BossDiagnostics.DisableSafetyTimers) return;
        if (pendingChoiceStuckTimer < PendingChoiceStuckTimeoutSeconds) return;

        Debug.LogWarning($"[BossReward] Pending choice ({pendingChoiceKind}) stuck for {PendingChoiceStuckTimeoutSeconds}s - forcing recovery so gameplay/distance/spawning don't stay frozen.");
        bool wasBossReward = pendingChoiceKind == PendingChoiceKind.BossReward;

        if (rewardCardSequence != null) rewardCardSequence.ForceReset();
        levelUpPending = false;
        pendingChoices = null;
        FreezeDiagnostics.LogEvent("[Pause] Watchdog force-resolved stuck choice -> TimeControl.Resume(pendingChoice)");
        TimeControl.Resume(pendingChoiceTimeOwner);
        pendingChoiceStuckTimer = 0f;
        // Bugfix 2026-09-08 - lastLevelUpDiagnostic (Debug Mode's
        // "rewardCardSequence OK, starting sequence..." on-screen text) used
        // to never get cleared anywhere - it's a plain string field set once
        // in RunLevelUpChoice and never reset, so it stayed on screen for
        // the rest of the run even after that particular Level Up fully
        // resolved. Master mistook a stale one (left over from an earlier,
        // already-resolved Level Up much earlier in the run) for evidence
        // about a LATER, unrelated freeze in a Freeze Snapshot screenshot -
        // clearing it here (and at every other place a pending choice
        // resolves, see ApplyUpgradeByCardId/FinishRun) so it only ever
        // reflects a genuinely still-in-flight sequence.
        lastLevelUpDiagnostic = "";

        if (wasBossReward)
        {
            SaveCheckpoint();
            if (BossManager.Instance != null) BossManager.Instance.EndBossPhase();
            EndBossDistanceExclusion();
            UnlockEscape();
        }
    }

    // Item 6 - same 3-card draw/pause/RewardCardSequence machinery as
    // RunLevelUpChoice, deliberately WITHOUT its "always fully restores HP"
    // line (a Boss Reward is a bonus card, not a heal) and labeled "BOSS
    // REWARD" instead of "LEVEL UP". If the pool is empty (0-card Deck),
    // there's nothing to offer, so the Checkpoint just saves immediately
    // instead of stalling on a card screen that would never appear -
    // "Boss Reward処理まで正常に終了した時点" still holds either way.
    void RunBossRewardChoice()
    {
        LogBossRewardStage("RunBossRewardChoice entry");
        LogBoss("RewardStart");
        BossRewardChoicesStarted++; // 確認用(2026-10-15: ラッシュの報酬は全体で1回)
        RewardLedger.Note("RewardChoice", $"started={BossRewardChoicesStarted}");
        // マルチプレイPhase 2.5: ボス報酬は最後のボスのラストヒットを取った本人(RewardRecipient)だけ。
        // 本人がJOINなら、その端末へ選択を渡し、HOSTはボス戦の後始末(ボス戦終了/距離再開)だけ行う。
        // 2026-10-16 第5弾: 協力の各マップのラッシュの完走報酬 = 参加者全員が1回ずつ(最後に倒した人だけではない)。MILE の分配は変えない
        bool rushForAll = NetCombat.Authority && NetRunLauncher.IsMultiplayerRun && NetMatch.Mode == MultiplayerGameMode.Coop
            && BossManager.Instance != null && (BossManager.Instance.MapRushActive || BossManager.Instance.TrioActive); // 2026-10-24: 95〜99km の3連戦の関門も
        if (rushForAll)
        {
            int serial = BossManager.Instance.MapRushesStarted;
            if (serial > netRushRewardSerial)
            {
                netRushRewardSerial = serial;
                int sent = NetMatch.SendRushRewardOffers(serial);
                netRushRewardOwed = NetMatch.LocalParticipating();
                if (netRushRewardOwed) RushRewardOffersReceived++;
                NetCombat.Log("BOSS", $"Map rush completion reward -> every participant (serial {serial}, sent to {sent} remote, HOST {(netRushRewardOwed ? "chooses" : "not participating")})");
            }
        }
        else if (NetCombat.Authority)
        {
            int recipient = NetCombat.LastBossRewardRecipient;
            NetCombat.Log("BOSS", $"Reward Recipient = P{recipient} (local=P{NetCombat.LocalPlayerNumber})");
            if (recipient > 0 && recipient != NetCombat.LocalPlayerNumber)
            {
                NetMatch.SendBossRewardOffer(recipient);
                if (BossManager.Instance != null) BossManager.Instance.EndBossPhase();
                EndBossDistanceExclusion();
                UnlockEscape();
                LogBoss("RewardEnd (handed to remote recipient)");
                return;
            }
        }
        // マルチ(2026-09-28): この端末のプレイヤーがRun終了/脱落/DOWN中なら、ボス報酬の選択は出さない
        // (Resultより後に出ない・脱落後に新しい選択を始めない)。ボス戦の後始末だけは通常どおり行う。
        if (IsNetChoiceBlocked(out _) && !RushRewardAllowedWhileDown())
        {
            netRushRewardOwed = false;
            Debug.Log($"[NET][CHOICE] Boss Reward not shown - {NetChoiceBlockReason()}");
            if (!IsGameOver)
            {
                if (BossManager.Instance != null) BossManager.Instance.EndBossPhase();
                EndBossDistanceExclusion();
                UnlockEscape();
            }
            LogBoss("RewardEnd (blocked: run finished / eliminated / down)");
            return;
        }

        var pool = new List<CardDefinition>();
        int maxedInDeck = 0;
        foreach (string id in deckCards)
        {
            CardDefinition card = CardDatabase.FindById(id);
            if (card == null) continue;
            if (CanStillPick(card)) pool.Add(card); else maxedInDeck++;
        }
        if (pool.Count == 0 && deckCards.Count > 0 && maxedInDeck == 0) foreach (var u in CardDatabase.UnlockedCards) if (CanStillPick(u)) pool.Add(u);
        if (pool.Count == 0 && maxedInDeck > 0) Debug.Log($"[Card] every deck card is at Lv{MaxRunCardLevel} - no card choice this time");

        if (pool.Count == 0 && FinalEvolution.CandidateCount == 0) // 2026-10-24: FINAL EVOLUTION の候補があれば、それで3択を作る
        {
            LogBossRewardStage("RunBossRewardChoice: pool empty -> SaveCheckpoint");
            netRushRewardOwed = false;
            // Bugfix 2026-09-07 (Bug #001, report item 4) - same
            // SaveCheckpoint-failure-must-not-block-resume guard as
            // ApplyUpgradeByCardId's matching try/catch.
            try
            {
                SaveCheckpoint();
            }
            catch (System.Exception e)
            {
                Debug.LogError("[BossReward] SaveCheckpoint threw (empty-pool path) - continuing the resume regardless: " + e);
            }
            LogBoss("CheckpointSaved");
            // Bugfix 2026-09-06, item "Boss戦中Distance停止" - this is a
            // Boss Reward that resolved with nothing to actually offer (an
            // empty/corrupted deck), but it's still "Boss Reward処理まで
            // 正常に終了した" - the Distance freeze must lift here too, not
            // just on the normal 3-card path below.
            if (BossManager.Instance != null) BossManager.Instance.EndBossPhase();
            EndBossDistanceExclusion();
            LogBossRewardStage("RunBossRewardChoice: pool empty -> EndBossPhase done");
            LogBoss("EndBossPhase");
            UnlockEscape();
            LogBossRewardStage("GameplayResume/InputResume/DistanceResume (empty-pool path)");
            LogBoss("GameplayResume");
            LogBoss("RewardEnd");
            return;
        }

        pendingChoices = ComposeChoice(pool, "BOSS REWARD");

        pendingChoiceKind = PendingChoiceKind.BossReward;
        levelUpPending = true;
        FreezeDiagnostics.LogEvent("[Pause] BossReward choice start");
        // マルチプレイPhase 2.5: マルチでは世界全体を止めない(選んでいる本人の端末にUIが出るだけ)。
        if (!NetMatch.Active) TimeControl.Pause(pendingChoiceTimeOwner);

        if (rewardCardSequence != null && pendingChoices.Length > 0)
        {
            var cards = new RewardCardData[pendingChoices.Length];
            for (int i = 0; i < pendingChoices.Length; i++)
            {
                cards[i] = MakeChoiceCardData(pendingChoices[i]);
            }
            LogBossRewardStage("RewardCardSequence Start (about to call StartSequence)");
            StartChoiceSequence(cards, "BOSS REWARD");
            LogBossRewardStage("RewardCardSequence Start (StartSequence call returned)");
        }
        else
        {
            ApplyUpgradeByCardId(pendingChoices[0].cardId);
        }
    }

    // Draws 3 cards from the player's deck at random and pauses the game
    // (via Time.timeScale) until the player picks one - nearly everything
    // in this game drives its movement off Time.deltaTime, so this alone
    // freezes gameplay without having to touch every script individually.
    // 3択の中身(2026-10-24、通常マップの終盤の作り直し): 通常のカード + FINAL EVOLUTION を同じ3枚の中に入れる。
    //  ・FE の候補があれば最大1枠(通常のカードが2枚以上ある時)。通常のカードが足りない時は FE の候補で3枚まで埋める
    //    (以前は通常のカードが足りないと FE が1枚だけで出ることがあった = 「特別な1枚の提示」にしない)
    //  ・LEVEL UP / ボス報酬の両方(以前はボス報酬には出さなかった)。FE は右端(最後)に並べる
    public static int ChoiceFeOffered, ChoiceFeFilled; // 確認用

    // 3択の候補を混ぜて、同じ強化を2枠に出さない(2026-10-28、実機で「ATTACK RANGE UP Lv.1→Lv.2」が2枠に出た)。
    //  原因: 候補はデッキの枠ごとに1つ入る(同じカードを2枚デッキに入れられる)→ 同じカードが2回入り、混ぜた結果の上位3つに両方が来た。
    //  混ぜてから先に出た方だけ残す = デッキに多く入れたカードほど出やすい点はそのまま(重みを保ったまま重複なしで引く)。
    //  同じカード(cardId)に加え、合成でない普通のカードは主能力が同じなら同じ強化として1つにする(合成カードは中身が違うので別扱い)。
    //  候補が足りない時は今までどおり少ない枚数で出す(水増し・引き直しはしない)。
    public static int ChoiceDupRemoved; // 確認用
    static void ShuffleDistinctChoices(List<CardDefinition> pool, string label)
    {
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        var seen = new HashSet<string>();
        int removed = 0;
        for (int i = 0; i < pool.Count; i++)
        {
            string id = pool[i] != null ? pool[i].cardId : null;
            string key = id == null ? null : CardVariant.IsVariantKey(id) ? id : "main:" + MainAbilityOf(id);
            if (key == null || !seen.Add(key)) { pool.RemoveAt(i); i--; removed++; }
        }
        if (removed > 0) { ChoiceDupRemoved += removed; Debug.Log($"[CardChoice] {label}: removed {removed} duplicate candidate(s), {pool.Count} distinct left"); }
    }
    CardDefinition[] ComposeChoice(List<CardDefinition> pool, string label)
    {
        ShuffleDistinctChoices(pool, label);
        int feWant = FinalEvolution.CandidateCount > 0 ? Mathf.Max(1, 3 - Mathf.Min(pool.Count, 2)) : 0;
        var fe = FinalEvolution.PickCandidates(feWant);
        int normal = Mathf.Min(pool.Count, 3 - fe.Count);
        var res = new CardDefinition[normal + fe.Count];
        for (int i = 0; i < normal; i++) res[i] = pool[i];
        for (int i = 0; i < fe.Count; i++) res[normal + i] = FinalEvolution.ChoiceCard(fe[i]);
        if (fe.Count > 0)
        {
            ChoiceFeOffered += fe.Count;
            if (fe.Count > 1) ChoiceFeFilled++;
            Debug.Log($"[FinalEvo] offered {string.Join(",", fe)} in {label} (with {normal} normal card(s), {res.Length} total)");
        }
        return res;
    }

    void RunLevelUpChoice()
    {
        // Leveling up always fully restores HP, regardless of whether a
        // card ends up being offered below.
        Lives = maxLives;
        NetMatch.RequestSetMax(maxLives, true);

        // Draws from the player's edited deck rather than every card in the
        // database. The fallback to the full unlocked pool only covers the
        // deck-corruption case (the deck HAD entries, but none of them
        // resolve any more - e.g. every id in it got removed from
        // CardDatabase) - an intentionally empty deck (deckCards.Count == 0,
        // a valid player choice since "0枚デッキ" / DeckEditUI's "全て外す")
        // must NOT fall back to the full pool, or clearing the deck would
        // silently keep offering cards anyway.
        var pool = new List<CardDefinition>();
        int maxedInDeck = 0;
        foreach (string id in deckCards)
        {
            CardDefinition card = CardDatabase.FindById(id);
            if (card == null) continue;
            if (CanStillPick(card)) pool.Add(card); else maxedInDeck++;
        }
        if (pool.Count == 0 && deckCards.Count > 0 && maxedInDeck == 0) foreach (var u in CardDatabase.UnlockedCards) if (CanStillPick(u)) pool.Add(u);
        if (pool.Count == 0 && maxedInDeck > 0) Debug.Log($"[Card] every deck card is at Lv{MaxRunCardLevel} - no card choice this time");
        // FINAL EVOLUTION(2026-10-04 / 2026-10-24): 通常の3択の中に入る(ComposeChoice)
        if (pool.Count == 0 && FinalEvolution.CandidateCount == 0)
        {
            // No cards available to draw from at all - level up "quietly"
            // instead of opening the card choice screen. Critically must
            // NOT touch Time.timeScale/levelUpPending, so the run just
            // keeps going exactly as if this method had never paused
            // anything - a 0-card deck must never stall progression.
            return;
        }

        pendingChoices = ComposeChoice(pool, "LEVEL UP");

        pendingChoiceKind = PendingChoiceKind.LevelUp;
        levelUpPending = true;
        FreezeDiagnostics.LogEvent("[Pause] LevelUp choice start");
        if (!NetMatch.Active) TimeControl.Pause(pendingChoiceTimeOwner);

        // Diagnostic: proves whether rewardCardSequence actually survived
        // into the build, unconditionally (not gated behind anything the
        // sequence itself sets), and stays on screen so it's visible even
        // if everything freezes right here.
        lastLevelUpDiagnostic = rewardCardSequence != null
            ? "rewardCardSequence OK, starting sequence..."
            : "rewardCardSequence is NULL";
        Debug.Log("TriggerLevelUpChoice: " + lastLevelUpDiagnostic);

        // Presentation only - the actual pool/selection/effect logic above
        // and in ApplyUpgradeByCardId is untouched.
        if (rewardCardSequence != null && pendingChoices.Length > 0)
        {
            var cards = new RewardCardData[pendingChoices.Length];
            for (int i = 0; i < pendingChoices.Length; i++)
            {
                cards[i] = MakeChoiceCardData(pendingChoices[i]);
            }
            StartChoiceSequence(cards, "LEVEL UP");
        }
        else
        {
            // Safety net: whatever the reason the card sequence isn't
            // available, the run must never be stuck permanently paused -
            // resolve the choice immediately with the first option instead.
            // (pendingChoices always has at least 1 entry here - the
            // pool.Count == 0 case already returned above.)
            ApplyUpgradeByCardId(pendingChoices[0].cardId);
        }
    }

    // Card Level Ver.1, item 6 - "Card Lv.3 -> ApplyCardEffect(card,
    // stacks: 3)": the one shared operation every stacking source funnels
    // through (Character Card equip today; a future compound-fusion result
    // could reuse this too, per item 7's "同じCardEffect処理を利用できる
    // 構造にしたい"), instead of each caller writing its own loop. A card
    // "at Lv.N" is defined as having been picked up N times - nothing more;
    // every existing EffectType (including the ones flagged as special -
    // Jump Count, Shield, Vampire, Berserker, Greed, Pathfinder - see the
    // brief's item 5) was already safe to apply repeatedly before this
    // existed, since a player could already pick the same Level Up card
    // multiple times in one run. No new clamping/rebalancing was added
    // here on purpose - the brief explicitly asked to confirm the existing
    // stacking behavior rather than redesign it.
    public void ApplyCardEffectsStacked(CardDefinition card, int stacks)
    {
        if (card == null || stacks <= 0) return;
        // カードバランス v3(2026-10-03): 元のカードは Lv を足して計算し直すだけ(1回ずつ足し込まない)
        if (CardDatabase.FindBaseById(card.cardId) == card) { AddCardLevel(card, stacks); return; }
        for (int i = 0; i < stacks; i++) ApplyCardEffects(card);
    }

    // The single place every CardDefinition's effects get turned into an
    // actual gameplay change - see EffectType for what each case means.
    // Adding a new card that only reuses these EffectTypes needs no changes
    // here at all; only a genuinely new EffectType does.
    void ApplyCardEffects(CardDefinition card)
    {
        if (card == null) return;
        // カードバランス v3(2026-10-03): 値は「このランのカードLv」から計算する(Cards/GameManager.CardStats.cs)。
        // 元のカード → Lv+1。合成/旧形式の複合カード → 能力に分解して、それぞれの元のカードの Lv を足す。
        if (CardDatabase.FindBaseById(card.cardId) == card) { AddCardLevel(card, 1); return; }
        var abilities = AbilitiesOf(card.cardId);
        if (abilities.Count > 0)
        {
            foreach (var a in abilities) { var src = CardDatabase.FindBaseById(a.id); if (src != null) AddCardLevel(src, a.stacks); }
            return;
        }
        ApplyLegacyCardEffects(card);
    }

    // 分解できない形式(想定外)だけの古い処理: 1回ずつ足し込む
    void ApplyLegacyCardEffects(CardDefinition card)
    {
        PlayerController pc = PlayerController.Instance;
        foreach (CardEffect effect in card.effects)
        {
            switch (effect.type)
            {
                case EffectType.MoveSpeed:
                    if (pc != null) pc.runSpeed *= 1f + effect.value;
                    break;
                case EffectType.AttackPower:
                    if (pc != null) pc.AddAttackPower(Mathf.RoundToInt(effect.value));
                    break;
                case EffectType.JumpPower:
                    if (pc != null) pc.jumpForce *= 1f + effect.value;
                    break;
                case EffectType.JumpCount:
                    if (pc != null) pc.maxJumps += Mathf.RoundToInt(effect.value);
                    break;
                case EffectType.MaxHp:
                    // Also immediately heals up to the new cap, matching
                    // the original HEART UP card's behaviour - floored at 1
                    // so a negative-value card (BERSERKER) can never zero
                    // out the heart cap entirely.
                    maxLives = Mathf.Max(1, Mathf.Min(maxLivesCap, maxLives + Mathf.RoundToInt(effect.value)));
                    Lives = maxLives;
                    NetMatch.RequestSetMax(maxLives, true);
                    break;
                case EffectType.AttackRange:
                    if (pc != null) pc.AddAttackRangeBonus(effect.value);
                    break;
                case EffectType.AttackSpeed:
                    if (pc != null) pc.AddAttackSpeedBonus(effect.value);
                    break;
                case EffectType.AirAttackPower:
                    if (pc != null) pc.AddAirAttackPowerBonus(Mathf.RoundToInt(effect.value));
                    break;
                case EffectType.Shield:
                    if (pc != null) pc.AddShieldCharges(Mathf.RoundToInt(effect.value));
                    break;
                case EffectType.ExpGain:
                    expGainMultiplier += effect.value;
                    break;
                case EffectType.LifestealChance:
                    lifestealChance = Mathf.Clamp01(lifestealChance + effect.value);
                    break;
                case EffectType.LifestealAmount:
                    lifestealAmount += effect.value;
                    break;
                case EffectType.EnemySpawnRate:
                    EnemySpawnRateMultiplier += effect.value;
                    break;

                // ===== Card Expansion/Gacha Evolution Ver.1 additions ===== //
                case EffectType.GroundAttackPower:
                    if (pc != null) pc.AddGroundAttackPowerBonus(Mathf.RoundToInt(effect.value));
                    break;
                case EffectType.ComboFinalStageBonus:
                    if (pc != null) pc.AddComboFinalStageBonus(Mathf.RoundToInt(effect.value));
                    break;
                case EffectType.FirstHitBonus:
                    if (pc != null) pc.AddFirstHitBonus(Mathf.RoundToInt(effect.value));
                    break;
                case EffectType.LowHpAttackBonus:
                    if (pc != null) pc.AddLowHpAttackBonus(Mathf.RoundToInt(effect.value));
                    break;
                case EffectType.FullHpAttackBonus:
                    if (pc != null) pc.AddFullHpAttackBonus(Mathf.RoundToInt(effect.value));
                    break;
                case EffectType.MomentumBonus:
                    if (pc != null) pc.AddMomentumBonus(Mathf.RoundToInt(effect.value));
                    break;
                case EffectType.BossDamageBonus:
                    if (pc != null) pc.AddBossDamageBonus(Mathf.RoundToInt(effect.value));
                    break;
                case EffectType.EnemyHpMultiplier:
                    EnemyHpMultiplier += effect.value;
                    break;
                case EffectType.BossHpMultiplier:
                    BossHpMultiplier += effect.value;
                    break;
                case EffectType.MileGainMultiplier:
                    MileGainMultiplier += effect.value;
                    break;
                case EffectType.BossMileGainMultiplier:
                    BossMileGainMultiplier += effect.value;
                    break;
                default:
                    // 属性(2026-10-03): 炎/氷/雷/風/血の値はラン中の ElementStats へ(ElementSystem が命中時に使う)
                    Elements.Add(effect.type, effect.value);
                    break;
            }
        }
    }

    // 属性(2026-10-03): このランでカードから得た属性の値(シーンの読み直し=新しいランで0に戻る。保存しない)
    public readonly ElementStats Elements = new ElementStats();

    // Bugfix 2026-09-07 (Bug #001, root cause) - this method's resume-
    // critical lines (levelUpPending=false/Time.timeScale=1f and, for a
    // Boss Reward, Checkpoint/EndBossPhase/EndBossDistanceExclusion/
    // UnlockEscape) used to run unconditionally AFTER ApplyCardEffects(card)
    // in plain sequence - if ApplyCardEffects ever threw (a malformed
    // CardEffect, an unexpected value, etc.), NONE of the resume logic below
    // it would run at all, leaving Time.timeScale/levelUpPending/IsBossPhase
    // stuck exactly like the report describes (recoverable only via the 30s
    // pendingChoiceStuckTimer watchdog). Now wrapped in try/finally so the
    // resume itself is unconditional. SaveCheckpoint() specifically is ALSO
    // now wrapped in its own try/catch (report's own explicit instruction -
    // "SaveCheckpoint()成功をResume条件にしすぎないよう注意...Save処理が失
    // 敗してもGameplay Stateが永久停止しない設計に") so a save failure can
    // never block EndBossPhase/EndBossDistanceExclusion/UnlockEscape either.
    void ApplyUpgradeByCardId(string cardId)
    {
        LogBossRewardStage($"Reward Selected (cardId={cardId})");
        bool wasBossReward = pendingChoiceKind == PendingChoiceKind.BossReward;
        if (wasBossReward) LogBoss("RewardCardSelected");
        if (wasBossReward && netRushRewardOwed) { RushRewardsTaken++; netRushRewardOwed = false; Debug.Log($"[NET][CHOICE] rush completion reward taken ({cardId})"); }

        try
        {
            CardDefinition card = FinalEvolution.IsChoiceId(cardId) ? null : CardDatabase.FindById(cardId);
            // FINAL EVOLUTION の候補: カードの Lv/取得の履歴は変えない(一時的な限界突破だけ)
            if (FinalEvolution.IsChoiceId(cardId)) FinalEvolution.ActivateFromChoice(cardId); // マルチでは発動しない(候補にも出ない)
            if (card != null && !CanStillPick(card))
            {
                // Lv9に届いているカード(通常は候補に出ない): 効果は重ねない
                MaxedCardSkips++;
                Debug.Log($"[Card] {cardId} is already Lv{GetCurrentRunStack(cardId)} (max {MaxRunCardLevel}) - effect not stacked");
                card = null;
            }
            if (card != null)
            {
                // "そのRun中だけ有効な強化...Owned CardとしてHome Roomへ追加し
                // ないでください" - a Boss Reward pick goes through this EXACT
                // same path as a normal Level Up pick (ApplyCardEffects +
                // upgradeHistory only), which already never touches
                // CardInventory - so that requirement holds for free just by
                // reusing this method verbatim.
                ApplyRunCardCapped(card, 1, "Run pick"); // 2026-10-03: 能力ごとのLv9上限
                upgradeHistory.Add(card);
                // Bugfix 2026-09-05, item 4 - see ApplyCharacterCardEffects's
                // matching log; GetCurrentRunStack already includes the Add
                // above (upgradeHistory was just appended to).
                if (DebugMode) Debug.Log($"[CardStack] Run pick: {card.cardName} -> runStackNow={GetCurrentRunStack(card.cardId)} (kind={pendingChoiceKind})");
            }
        }
        finally
        {
            // Item 7 - a Boss Reward choice resolving (even to nothing, if
            // card==null, or if ApplyCardEffects above threw) is exactly
            // "Boss Reward処理まで正常に終了した時点" - the Checkpoint updates
            // here, AFTER the pick, not before.
            levelUpPending = false;
            pendingChoices = null;
            FreezeDiagnostics.LogEvent("[Pause] Choice resolved -> TimeControl.Resume(pendingChoice)");
            TimeControl.Resume(pendingChoiceTimeOwner);
            // 2026-10-15 第4弾: ラッシュのボスとボスの間の選択は続けて出るので、決めた時の指(押したまま)を攻撃や次の選択へ引き継がない
            if (BossManager.Instance != null && BossManager.Instance.RushActive) UiInputGate.LatchUntilRelease(); // 第6弾: ラスダンのラッシュも
            // Bugfix 2026-09-08 - see UpdatePendingChoiceWatchdog's matching
            // comment for why this needs clearing on every resolution path,
            // not just left to persist until the next Level Up overwrites it.
            lastLevelUpDiagnostic = "";
            LogBossRewardStage("GameplayResume/InputResume (Time.timeScale=1f, levelUpPending=false)");
            if (wasBossReward) LogBoss("GameplayResume");

            if (wasBossReward)
            {
                try
                {
                    SaveCheckpoint();
                }
                catch (System.Exception e)
                {
                    Debug.LogError("[BossReward] SaveCheckpoint threw - continuing the resume regardless (report item 4): " + e);
                }
                LogBossRewardStage("SaveCheckpoint done");
                LogBoss("CheckpointSaved");
                // Bugfix 2026-09-06, item "Boss戦中Distance停止" - Distance (and
                // Enemy Wall spawn/TerrainManager safe-terrain suppression) only
                // resumes here, at actual Boss Reward completion - not at the
                // boss's own death (see CheckEncounterComplete's own comment).
                if (BossManager.Instance != null) BossManager.Instance.EndBossPhase();
                EndBossDistanceExclusion();
                LogBossRewardStage("EndBossPhase done -> DistanceResume");
                LogBoss("EndBossPhase");
                UnlockEscape();
                LogBoss("RewardEnd");
            }
        }
    }

    // Bugfix 2026-09-06 - "最初の1000m Boss撃破 + Reward完了" is the Run's
    // one-time Escape unlock condition (see escapeUnlocked's own comment).
    // Called from both Boss Reward completion paths above - idempotent
    // past the very first call (escapeUnlocked stays true, and
    // escapeAvailableAnnounced already guards the banner same as before),
    // so no "is this the first boss" check is needed here.
    void UnlockEscape()
    {
        bool wasAlreadyUnlocked = escapeUnlocked;
        escapeUnlocked = true;
        if (!escapeAvailableAnnounced)
        {
            escapeAvailableAnnounced = true;
            escapeAvailableBannerTimer = escapeAvailableBannerDuration;
        }
        if (DebugMode && !wasAlreadyUnlocked)
        {
            Debug.Log($"[EscapeState] EscapeUnlocked=true at Distance={Mathf.FloorToInt(MaxDistance)}m (BossGate={(BossManager.Instance != null ? BossManager.Instance.IsBossPhase : false)})");
        }
    }

    // Single funnel for every "the player got hurt" source (enemy contact,
    // boss contact while attacking, fireball, falling). Handles the debug
    // invincibility toggle, SHIELD charges, and life count; PlayerController
    // is responsible for the actual respawn/flicker on a non-fatal hit.
    // Bugfix 2026-09-06, item 2 - `reason` is Debug-log only (Debug.Log
    // below, no behavior branches on it) so the actual GAME OVER cause can
    // be confirmed on a real device rather than inferred from review alone.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static System.Action<string, int, int, int> QaDamageEvent; // (理由, ダメージ, 前のHP, 後のHP) 自動検証の記録用
    public static System.Action<string> QaShieldEvent; // (理由) Shield で防いだ被弾(自動検証の記録用。2026-11-05 空中雑魚)
#endif
    static void QaShieldHook(string reason)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        QaShieldEvent?.Invoke(reason);
#endif
    }
    // 落下の理由は PlayerController が "DeathY[:元]" で渡す(以前は "Fall" と比べていて一致せず、カードの短い無敵が落下まで止めていた。2026-10-13)
    static bool IsFallReason(string reason) => reason != null && (reason == "Fall" || reason.StartsWith("DeathY"));

    // 直前の TryDamagePlayer が Shield で防いだか(2026-10-13: 落下を Shield で防いだ時に足場へ戻すため)
    public bool LastDamageShielded { get; private set; }

    public DamageResult TryDamagePlayer(bool bypassInvincibleMode = false, string reason = "Other", int amount = CombatScale.PlayerHit)
    {
        LastDamageShielded = false;
        CardWeapons.IncomingReason = reason; // 2026-12-01 MIRROR SHIELD(防いだのが弾か)/ DEFLECT PACT(のけぞり)
        Vector3 dmgPos = PlayerController.Instance != null ? PlayerController.Instance.transform.position : Vector3.zero;
        if (IsGameOver) { DamageAfterDeathIgnored++; return DamageResult.Ignored; } // 死亡済み: 以後のダメージ/死亡要求は無視
        if (NetMatch.TimeUpFrozen) { FreezeDiagnostics.LogEvent($"[Damage] Ignored(VERSUS time up) reason={reason}"); return DamageResult.Ignored; } // 2026-12-03: 時間切れの後(結果まで)は被弾しない
        if (IgnoreAfterEscape($"damage reason={reason} amount={amount}")) return DamageResult.Ignored; // 脱出の成功が確定した後は敗北にしない(2026-10-24)
        if (PresentationDamageLock) { FreezeDiagnostics.LogEvent($"[Damage] Ignored(PresentationDamageLock) reason={reason} pos=({dmgPos.x:F2},{dmgPos.y:F2})"); return DamageResult.Ignored; }
        if (TutorialMode.Active) return DamageResult.Ignored; // 操作の練習はダメージなし(2026-10-07)
        // 開発用の闘技場: 本来受けるはずだったダメージを記録。闘技場の無敵(通常の無敵の設定とは別、保存しない)なら受けない
        if (ArenaMode.Active) { ArenaMode.OnPlayerWouldTakeDamage(amount, reason); if (ArenaMode.Invincible) return DamageResult.Ignored; }
        if (!bypassInvincibleMode && InvincibleMode) return DamageResult.Ignored;
        // カードバランス v3: LAST CHANCE / PHOENIX / PERFECT GUARD の短い無敵(落下はそのまま通す)
        if (CardInvincibleActive && !IsFallReason(reason)) { FreezeDiagnostics.LogEvent($"[Damage] Ignored(CardInvincible) reason={reason}"); return DamageResult.Ignored; }
        if (PlayerController.Instance != null && PlayerController.Instance.TryConsumeShield()) { FreezeDiagnostics.LogEvent($"[Damage] Shielded reason={reason} pos=({dmgPos.x:F2},{dmgPos.y:F2})"); OnShieldBlocked(); LastDamageShielded = true; QaShieldHook(reason); return DamageResult.Ignored; }

        // ボス戦の強化(2026-10-01): 重い一撃は複数ハート。ただしハートが満タンの時に1発で倒れることはない。
        int dmg = Mathf.Max(1, amount);
        dmg = DifficultyTuning.Adjust(dmg, reason, MaxDistance);
        dmg = CardRewards.ApplyBossRisk(dmg, reason); // 2026-11-06 HIGH STAKES: ボスから受けるダメージ(ハート単位)
        dmg = MapCardRules.GambleExtra(dmg, reason); // 2026-11-06 LAST GAMBLE: 敵の攻撃は 30% でハート+1(事故・落下・障害物は変えない)
        dmg = AccidentDamage.Apply(dmg, reason); // 2026-11-06: 高速時の事故(接触/障害物/壁/落下)は走行速度で 1/2/3 ハート // 2026-11-03: 通常マップは距離の帯と攻撃の種類で被ダメージを決める(旧仕様: -diffLegacy 1)
        // HEAVY ARMOR(v3): 強い一撃(ハート2つ以上)をハート1つ軽くする
        // 2026-10-28: 説明どおり「ハート2つ以上」から(以前はハート1つを少しでも超えれば = 再戦の倍率で 13 などでも 10 へ切り下げていた)
        int rawHit = dmg; // 2026-11-06 REVENGE ARMOR: 軽減の前の一撃の大きさ(ハート2つ以上で発動)
        if (dmg >= 2 * CombatScale.HpPerHeart && Card.Get(EffectType.HeavyArmorLevel) > 0f) { dmg = Mathf.Max(CombatScale.PlayerHit, dmg - CombatScale.HpPerHeart); HeavyArmorSaves++; }
        // 2026-11-06 REVENGE ARMOR の軽減 / BLOOD ARMOR の血の盾(ハート単位で消す。全部消えたら被弾なし)
        if (!IsFallReason(reason)) dmg = MapCardsReduceIncoming(dmg); // 落下は外す(血の盾で消すと足場へ戻らず落ち続けるため。Shield は LastDamageShielded で戻す)
        if (dmg <= 0) { FreezeDiagnostics.LogEvent($"[Damage] BloodShield reason={reason}"); return DamageResult.Ignored; }
        dmg = CardDefense.Reduce(dmg, reason); // 2026-12-01 カード200枚化: 新しいカードの軽減(合計 60% まで・1点は必ず通る)
        // 2026-12-01: ラスダンの敵の攻撃 ×enemyAttackMul。ハート単位のカードの処理(HIGH STAKES/HEAVY ARMOR/血の盾など)を終えた最後の量に 1 回だけ掛ける
        //  (先に掛けると 11 が「ハート2つ分」と数えられ、血の盾が2つ減る等、急に倍になるため)。HP の点数で四捨五入、落下/障害物は対象外
        dmg = LastDungeonDamage.Apply(dmg, reason);
        // 満タンからの強い一撃(ハート2つ分以上)だけでは倒れない(旧: ハート1つ残す。新: 通常の一撃ぶん=ハート1つ残す)
        if (dmg > CombatScale.PlayerHit && Lives >= maxLives && dmg >= Lives) dmg = Mathf.Max(CombatScale.PlayerHit, Lives - CombatScale.PlayerHit);
        FreezeDiagnostics.LogEvent($"[Damage] Hit reason={reason} amount={dmg} pos=({dmgPos.x:F2},{dmgPos.y:F2}) livesBefore={Lives} timeScale={Time.timeScale:F2}");
        int livesBeforeHit = Lives;
        Lives = Mathf.Max(0, Lives - dmg);
        ChallengeTracker.OnPlayerDamaged(reason, dmg); // 2026-11-07 プロフィール: ノーダメージのチャレンジは HP が減った瞬間に失敗
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        QaDamageEvent?.Invoke(reason, dmg, livesBeforeHit, Lives); // 検証の記録用(開発版だけ。挙動は変えない)
#endif
        if (ArenaMode.Active) ArenaMode.OnPlayerHpLost(livesBeforeHit - Lives);
        heartDamageFlashTimer = heartDamageFlashDuration;
        NoteHudDamage(); // 2026-10-31: 非表示モードでは被弾の直後だけ HP を見せる
        // マルチプレイPhase 2.5: HOST自身のHPの変化もHOSTの表(全員へ配る正解)へ即反映する。
        if (NetCombat.Authority) NetMatch.HostLocalHpChanged(reason);
        // 2026-11-28 依頼③: マルチ(通常の3マップ)で死神の攻撃により HP 0 = 復活できない脱落。PHOENIX / FINAL EVOLUTION の緊急復活を使わない
        bool reaperFatal = Lives <= 0 && NetMatch.LocalHitFromReaper && NetMatch.ReaperNoReviveApplies;
        if (reaperFatal) Debug.Log($"[NET][REAPER] lethal reaper hit on the HOST (reason={reason}) -> no PHOENIX / FINAL EVOLUTION revive (phoenixCharges={PhoenixCharges})");
        // 2026-11-06 ONE MORE CHANCE: 倒れる被弾を1ランに1回だけハート1つで残す。PHOENIX / FINAL EVOLUTION の緊急復活より先
        //  (ここで Lives が 1 以上になるので、同じ被弾で下の復活は出ない。落下なら通常の被弾と同じく足場へ戻る)
        if (Lives <= 0 && MapCardsTryOneMoreChance())
        {
            if (NetCombat.Authority) NetMatch.HostLocalHpChanged(reason);
            MapCardsAfterDamage(livesBeforeHit, rawHit);
            RequestInterruptSave();
            return DamageResult.Hit;
        }
        if (Lives <= 0 && !reaperFatal && FinalEvolution.TryEmergencyRevive(this))
        {
            // FINAL EVOLUTION(PHOENIX): 専用の緊急復活(通常の PHOENIX Charge は使わない/増やさない)
            Lives = Mathf.Clamp(Mathf.CeilToInt(maxLives * FinalEvolution.EmergencyReviveHpFraction), 1, maxLives);
            NetMatch.RequestSetMax(maxLives, false);
            GrantCardInvincible(CardRules.PhoenixInvincibleSeconds);
            if (NetCombat.Authority) NetMatch.HostLocalHpChanged(reason);
            RequestInterruptSave(); // 2026-10-10: 戦闘中は間引いて保存(Android の保存は毎回 XML を書き直す)
            return DamageResult.Hit;
        }
        if (Lives <= 0 && !reaperFatal && TryPhoenix(reason))
        {
            // PHOENIX(v3): 倒れる被弾を取り消して復活(落下なら通常の被弾と同じく足場へ戻る)
            if (NetCombat.Authority) NetMatch.HostLocalHpChanged(reason);
            RequestInterruptSave(); // 2026-10-10: 戦闘中は間引いて保存(Android の保存は毎回 XML を書き直す)
            return DamageResult.Hit;
        }
        // 開発用の闘技場: 倒れてもランを終えない(試験を終えて結果を出し、すぐ再戦できる)
        if (Lives <= 0 && ArenaMode.Active) { ArenaMode.OnPlayerDefeated(reason); Lives = maxLives; return DamageResult.Hit; }
        if (Lives <= 0)
        {
            // マルチプレイPhase 3: CO-OP=ダウン / VERSUS=脱落 はRunを終えずにNetMatchが扱う。
            if (NetMatch.HostLocalHpZero(reason, reaperFatal)) return DamageResult.GameOver;
            // Bugfix 2026-09-06, item 2 - logged unconditionally (not just
            // under DebugMode) since a GAME OVER is rare enough that this
            // never spams, and this is the one moment the report explicitly
            // asked to always be able to see the cause for.
            if (PlayerController.Instance != null)
            {
                Transform pt = PlayerController.Instance.transform;
                Debug.Log($"[GameOver] Reason={reason}  Pos=({pt.position.x:F2},{pt.position.y:F2})  HP=0  Grounded={PlayerController.Instance.IsGrounded}");
            }
            else
            {
                Debug.Log($"[GameOver] Reason={reason}  HP=0  (PlayerController.Instance was null)");
            }

            // Item 15 - "死亡判定が成立したら、死亡演出より先にActive Run/
            // Continue可能状態を無効化してください": PlayerController only
            // reacts to IsGameOver (set inside FinishRun below) on its
            // OWN next Update(), i.e. strictly after this call returns, so
            // clearing the checkpoint here already happens before the
            // death Presentation with no extra ordering needed.
            if (!NetRunLauncher.IsMultiplayerRun) RunCheckpoint.Clear(); // マルチプレイRunの死亡でシングルのCONTINUEを消さない
            DeathReason = reason;
            DeathLog($"Player death confirmed reason={reason}");
            EscapeLog($"defeat confirmed reason={reason} (escape charging={(PlayerController.Instance != null && PlayerController.Instance.IsEscapeCharging)})");
            FinishRun();
            return DamageResult.GameOver;
        }
        AfterPlayerDamaged(); // LAST CHANCE / SECOND WIND(v3)
        MapCardsAfterDamage(livesBeforeHit, rawHit); // 2026-11-06 REVENGE ARMOR / LAST BASTION / SECOND RISE
        // Item 11 - HP is the single most important piece of "強制終了に
        // よる逃げ対策" state; saved the instant it actually changes; not
        // gated on !IsGameOver since a fatal hit already returned above.
        RequestInterruptSave(); // 2026-10-10: 戦闘中は間引いて保存(Android の保存は毎回 XML を書き直す)
        return DamageResult.Hit;
    }

    // ===== マルチプレイPhase 2.5: JOINのHPはHOSTが決める =====

    // JOIN: TryDamagePlayerと同じ事前チェック(終了済み/演出中ロック/無敵モード/シールド)だけを行う。
    // trueなら「HPを減らす被弾」としてHOSTへ申告してよい(ここではHPを減らさない)。
    public bool NetPrecheckDamage(bool bypassInvincibleMode, string reason)
    {
        CardWeapons.IncomingReason = reason; // 2026-12-03: JOIN でも MIRROR SHIELD(防いだのが弾か)/ DEFLECT PACT(のけぞり)が被弾の元を見る(以前は TryDamagePlayer だけが入れていた)
        if (IsGameOver) return false;
        if (NetMatch.TimeUpFrozen) return false; // 2026-12-03: VERSUS の時間切れの後(結果まで)は申告しない
        if (PresentationDamageLock) { FreezeDiagnostics.LogEvent($"[Damage] Ignored(PresentationDamageLock) reason={reason} (net claim)"); return false; }
        if (!bypassInvincibleMode && InvincibleMode) return false;
        if (CardInvincibleActive && !IsFallReason(reason)) return false;
        if (PlayerController.Instance != null && PlayerController.Instance.TryConsumeShield()) { FreezeDiagnostics.LogEvent($"[Damage] Shielded reason={reason} (net claim)"); OnShieldBlocked(); return false; }
        if (MapCardsJoinBloodBlock(reason)) { FreezeDiagnostics.LogEvent($"[Damage] BloodShield reason={reason} (net claim)"); return false; } // 2026-11-06 BLOOD ARMOR(JOIN)
        return true;
    }

    // Phase 3: HOSTがこの端末のプレイヤーのHPを直接決めた(復活の授受/DOWN)。
    public void NetSetLocalLives(int n)
    {
        if (n > maxLives) maxLives = n;
        Lives = Mathf.Max(0, n);
    }

    float netLocalHpRequestUntil;
    public void NetNoteLocalHpRequest() { netLocalHpRequestUntil = Time.realtimeSinceStartup + 0.5f; }

    // JOIN: HOSTが確定したHP/最大HPを反映する(表示のハートもこの値)。
    public void NetApplyAuthoritativeLives(int hp, int max, bool fromHit = false)
    {
        if (IsGameOver) return;
        // 回復/最大HPの要求を送った直後は、HOSTが処理するまでの古い表で巻き戻さない(被弾の確定は常に反映)。
        if (!fromHit && Time.realtimeSinceStartup < netLocalHpRequestUntil && hp < Lives) return;
        if (hp < Lives) { heartDamageFlashTimer = heartDamageFlashDuration; NoteHudDamage(); }
        maxLives = Mathf.Max(1, max);
        Lives = Mathf.Clamp(hp, 0, Mathf.Max(maxLives, hp));
        MapCardsJoinAuthHp(hp); // 2026-11-06 マップ専用カード(JOIN の被弾の後。HOST の値どうしの差で見る)
    }

    // ===== マルチ(2026-09-28): 状態の優先順位 =====
    // Run Finished > Eliminated/Down > ChoosingCard > 通常走行。
    // 上位の状態にある間は、この端末でカード選択(レベルアップ/ボス報酬)を開かない・開いていれば閉じる。
    // dropQueued=true: キュー中の選択も捨てる(Run終了/脱落 = もう選べる機会が来ない)。
    // CO-OPのDOWNだけは復活があり得るので、キューは残して復活後に出す(表示中のものは閉じる)。
    bool IsNetChoiceBlocked(out bool dropQueued)
    {
        dropQueued = false;
        if (!NetMatch.Active || !HasStarted) return false;
        if (IsGameOver || NetRunLauncher.RunState == NetRunState.Finished || (NetMatch.Instance != null && NetMatch.Instance.RunOver) || (!QaLegacyH && NetMatch.TimeUpFrozen)) // 2026-12-04 依頼H: 時間切れの後も
        {
            dropQueued = true;
            return true;
        }
        NetMatch.Rec me = NetMatch.Get(NetCombat.LocalPlayerNumber);
        if (me != null && me.State != NetMatch.PState.Alive)
        {
            dropQueued = me.State != NetMatch.PState.Down;
            return true;
        }
        return false;
    }

    string NetChoiceBlockReason()
    {
        if (IsGameOver || NetRunLauncher.RunState == NetRunState.Finished || (NetMatch.Instance != null && NetMatch.Instance.RunOver)) return "run finished";
        NetMatch.Rec me = NetMatch.Get(NetCombat.LocalPlayerNumber);
        return me != null ? $"local player {me.State}" : "blocked";
    }

    // 毎フレーム: 選択UIが開いている/開きかけているのに上位の状態になっていたら、すぐ閉じる。
    void EnforceNetChoicePriority()
    {
        if (!NetMatch.Active) return;
        bool uiUp = levelUpPending || (rewardCardSequence != null && rewardCardSequence.IsRunning);
        if (!uiUp && !bossRewardDeferredPending) return;
        if (!IsNetChoiceBlocked(out bool dropQueued)) return;
        // 2026-10-16: ラッシュの完走報酬は DOWN の間も選べる(開いている/待っているのがその報酬の時は閉じない)
        if (RushRewardAllowedWhileDown() && ((levelUpPending && pendingChoiceKind == PendingChoiceKind.BossReward) || (!levelUpPending && bossRewardDeferredPending))) return;
        // 2026-12-04 依頼H: HOST が DOWN/脱落の間に仲間がボスを倒した時、待っているボス報酬は「誰へ渡すか」を HOST が決める物。
        //  ここで消すと、倒した JOIN へ報酬が届かず、ラッシュの完走報酬も全員分が消えていた。ランが終わっていなければ待たせたままにして、
        //  演出の後の振り分け(RunBossRewardChoice)へ進める(HOST 自身が受け取る番なら、そこで今まで通り出さずに後始末だけする)
        if (NetCombat.Authority && !levelUpPending && bossRewardDeferredPending && !(rewardCardSequence != null && rewardCardSequence.IsRunning)
            && !IsGameOver && !(NetMatch.Instance != null && NetMatch.Instance.RunOver) && NetRunLauncher.RunState != NetRunState.Finished && !NetMatch.TimeUpFrozen && !QaLegacyH) return;
        NetCloseAllChoices(NetChoiceBlockReason(), dropQueued);
    }

    public int NetChoicesClosedCount { get; private set; } // 自動テスト用

    // 2026-11-28 依頼④: HOST のクリアでランを終える前に、開いている画面(カード選択・一時停止・確認・設定)を閉じる
    public void NetCloseScreensForRunEnd(string reason)
    {
        NetCloseAllChoices(reason, true);
        if (showPauseMenu || showReturnHomeConfirm)
        {
            showPauseMenu = false; showReturnHomeConfirm = false;
            TimeControl.Resume(pauseMenuTimeOwner);
            Debug.Log($"[NET][CHOICE] pause menu closed ({reason})");
        }
        if (SettingsPanel.IsVisible) SettingsPanel.CloseStatic();
    }

    // 表示中/待機中の選択UIをすべて閉じる(カードは適用しない)。Run終了/脱落/DOWNの時に使う。
    public void NetCloseAllChoices(string reason, bool dropQueued)
    {
        bool uiUp = levelUpPending || (rewardCardSequence != null && rewardCardSequence.IsRunning);
        bool wasBossReward = levelUpPending && pendingChoiceKind == PendingChoiceKind.BossReward;
        bool bossQueued = bossRewardDeferredPending;
        if (rewardCardSequence != null && rewardCardSequence.IsRunning) rewardCardSequence.ForceReset();
        levelUpPending = false;
        pendingChoices = null;
        lastLevelUpDiagnostic = "";
        pendingChoiceStuckTimer = 0f;
        TimeControl.Resume(pendingChoiceTimeOwner);
        int dropped = 0;
        if (dropQueued)
        {
            dropped = pendingLevelUpCount;
            pendingLevelUpCount = 0;
            levelUpDeferredTimer = -1f;
        }
        bossRewardDeferredPending = false;
        bossRewardDeferredExtra = 0;
        bossRewardDeferredTimer = -1f;
        bossRewardStuckTimer = 0f;
        // ボス報酬を出さずに終えた場合も、ボス戦の後始末(距離/湧きの再開)は通常の決定時と同じに行う。
        if ((wasBossReward || bossQueued) && !IsGameOver)
        {
            if (BossManager.Instance != null) BossManager.Instance.EndBossPhase();
            EndBossDistanceExclusion();
            UnlockEscape();
        }
        NetChoicesClosedCount++;
        Debug.Log($"[NET][CHOICE] choice UI closed ({reason}) uiWasOpen={uiUp} bossReward={wasBossReward} bossQueued={bossQueued} droppedLevelUps={dropped} keptLevelUps={pendingLevelUpCount}");
    }

    // 死神三姉妹(2026-09-29): シングルプレイで死神に捕まった。残りライフに関わらず、この一撃でRunを終える
    // (死亡演出/Result/CONTINUE無効化は既存のGameOverの流れのまま)。DEBUGの無敵中とシールドは従来どおり守る。
    public void ReapPlayer(string reason)
    {
        if (IsGameOver) { DamageAfterDeathIgnored++; DeathLog($"ReapPlayer ignored (already dead) reason={reason}"); return; }
        if (IgnoreAfterEscape($"reap reason={reason}")) return; // HP を減らす前に止める(2026-10-24)
        if (!HasStarted || InvincibleMode) return;
        DeathLog($"ReapPlayer reason={reason} livesBefore={Lives} timeScale={Time.timeScale:F2} reasons={TimeControl.DescribeActiveReasons()} choice={levelUpPending} bossPhase={(BossManager.Instance != null && BossManager.Instance.IsBossPhase)}");
        if (NetRunLauncher.IsMultiplayerRun) { if (PlayerController.Instance != null) PlayerController.Instance.TakeDamage(source: reason); return; }
        Lives = Mathf.Min(Lives, CombatScale.PlayerHit);
        TryDamagePlayer(false, reason);
    }

    // JOIN: HOSTの判定でこの端末のRunが終わった(Phase 2.5の既定=HP0)。
    public void NetForceGameOver(string reason)
    {
        if (IsGameOver) return;
        if (IgnoreAfterEscape($"net game over reason={reason}")) return; // 自分は脱出に成功した(2026-10-24)
        Debug.Log($"[GameOver] Reason={reason} (decided by HOST)");
        EscapeLog($"defeat confirmed by HOST reason={reason}");
        Lives = 0;
        FinishRun();
    }

    // JOIN: ほかの人がボスを倒した(この端末の人は報酬を受け取らない)。HOST が報酬を他の人へ渡した時と同じく脱出を解放する(2026-11-27)
    public void NetUnlockEscapeAfterSharedBoss()
    {
        if (IsGameOver || !HasStarted || escapeUnlocked) return;
        UnlockEscape();
        EscapeLog("unlocked: a boss was defeated by another player (the reward goes to them)");
    }

    // JOIN: HOSTから「ボス報酬はあなた」と届いた。既存のボス報酬の流れ(演出待ち→3枚選択)で出す。
    public void NetOfferBossReward()
    {
        if (IsGameOver || !HasStarted) return;
        TriggerBossRewardChoice();
    }

    // 2026-10-16 第5弾: 協力のラッシュの完走報酬(この端末の人の分、1回)。DOWN の間も選べる。同じ番号は2回受け取らない
    bool netRushRewardOwed; int netRushRewardSerial;
    public int RushRewardOffersReceived { get; private set; }
    public int RushRewardOffersIgnored { get; private set; }
    public int RushRewardsTaken { get; private set; }
    public bool NetRushRewardOwed => netRushRewardOwed;
    public bool NetOfferRushReward(int serial)
    {
        if (IsGameOver || !HasStarted || serial <= netRushRewardSerial) { RushRewardOffersIgnored++; return false; }
        netRushRewardSerial = serial;
        RushRewardOffersReceived++;
        netRushRewardOwed = true;
        TriggerBossRewardChoice();
        return true;
    }
    // ラッシュの完走報酬は DOWN の間も出す(ランの終わり/脱落は出さない)
    bool RushRewardAllowedWhileDown()
    {
        if (!netRushRewardOwed || !NetMatch.Active || IsGameOver || NetRunLauncher.RunState == NetRunState.Finished || (NetMatch.Instance != null && NetMatch.Instance.RunOver)) return false;
        var me = NetMatch.Get(NetCombat.LocalPlayerNumber);
        return me != null && me.State == NetMatch.PState.Down;
    }

    // Kills no longer restore HP directly on their own (see the HEART UP /
    // VAMPIRE cards instead) - they grant EXP toward the next level-up, and
    // (with VAMPIRE) a chance to proc a small heal.
    // 2026-10-15: RegisterEnemyKill / AddRunBonusMile / RegisterBossDefeat は Rewards/GameManager.RunRewards.cs(距離の係数・人数での分配・端数の繰り越し)

    // ===== BONUS ZONE(2026-09-29)の報酬の入口 =====
    // 報酬の計算はBonusZone/BonusEnemy、ここは既存のRun Progression(仮取得MILE/EXP/Card Choice)へ渡すだけ。
    // マルチ対応時は「報酬を受け取るPlayerの端末」でこれらを呼ぶ(敵撃破の報酬と同じ経路にできる形)。
    // 仮取得MILEへ加算(MILE獲得量アップ系カードの倍率込み)。実際に加算した量を返す。
    // 通常のEXP(撃破/距離と同じGainExp、EXP UPカードの倍率込み)。実際に入った量を返す(選択中で捨てられた時は0)。
    public float GrantBonusExp(float amount)
    {
        if (amount <= 0f || IsGameOver) return 0f;
        if (levelUpPending && !NetMatch.Active) return 0f;
        amount *= KillExpScale;
        float applied = amount * expGainMultiplier;
        GainExp(amount);
        return applied;
    }

    // 既存の3枚Card Choiceを1回追加する(Level Upと同じ順番待ち: 選択中/ボス演出中なら終わってから1件ずつ出す)。
    public void GrantBonusCardChoice()
    {
        if (IsGameOver) return;
        TriggerLevelUpChoice();
    }

    void TryLifesteal() => TryLifesteal(1f);

    // v3: 吸収の確率(VAMPIRE/PREDATOR、HP25%以下の BLOOD RUSH)で、ハート1つ(+OVERHEAL)を回復
    public static int LifestealProcs, LifestealCooledDown;
    float lifestealReadyAt;
    public void TryLifesteal(float chanceScale)
    {
        float chance = lifestealChance;
        if (maxLives > 0 && Lives <= maxLives * 0.25f) chance += Card.Get(EffectType.LowHp25LifestealChance);
        chance = Mathf.Min(CardRules.LifestealChanceCap, chance) * chanceScale;
        if (chance > 0f) chance = Mathf.Min(1f, chance + FinalEvolution.LifestealChanceAdd * chanceScale); // FINAL EVOLUTION(VAMPIRE)
        if (chance <= 0f) return;
        if (Time.time < lifestealReadyAt) { LifestealCooledDown++; return; } // 2026-11-05: 回復の間隔(通常マップ、DifficultyTuning.LifestealCooldown)
        if (Random.value < chance)
        {
            lifestealReadyAt = Time.time + DifficultyTuning.LifestealCooldown(MaxDistance);
            LifestealProcs++; ElementTelemetry.LifestealHeals++; ElementTelemetry.Proc(ElementType.Blood);
            CardHeal(HealHearts(CardRules.BaseHealHearts) * CombatScale.HpPerHeart, true); // 吸収(BLOOD ARMOR の対象)
            ElementTelemetry.HealHp += HealHearts(CardRules.BaseHealHearts) * CombatScale.HpPerHeart; ElementTelemetry.LifestealHealHp += HealHearts(CardRules.BaseHealHearts) * CombatScale.HpPerHeart;
            // 2026-10-30(視認性): 吸収した敵(撃破の直後なら倒した敵、それ以外は最後に当てた所)から、血がプレイヤーへ戻る
            ElementVfx.BloodReturn(Time.time - ElementVfx.LastKillTime < 0.5f ? ElementVfx.LastKillPos : ElementVfx.LastHitPos, HealHearts(CardRules.BaseHealHearts));
            NetElementFx.BloodAt(Time.time - ElementVfx.LastKillTime < 0.5f ? ElementVfx.LastKillPos : ElementVfx.LastHitPos);
        }
    }

    // 10〜12人目(2026-09-28) - 吸血鬼の吸血回復用の公開入口(回復量と頻度の上限は吸血鬼側で管理)。
    public void KitHeal(int amount) => HealWithOverflow(amount, false);
    // 2026-11-06: 命中の吸収/出血の吸収(BLOOD ARMOR の対象)。回復の量は KitHeal と同じ
    public void DrainHeal(int amount) => HealWithOverflow(amount, true);
    void HealWithOverflow(int amount, bool drain)
    {
        amount = HealScaled(amount);
        if (amount <= 0 || IsGameOver) return;
        int before = Lives;
        AddLife(amount);
        if (before + amount > maxLives) MapCardsOnHealOverflow(before + amount - maxLives, drain); // 2026-11-06 BLOOD ARMOR / OVERFLOW WARD(最大HPを超えた分)
    }
    public void KitHealFull(int amount) { if (amount > 0 && !IsGameOver) AddLife(amount); } // 最大 HP が増えた分(終盤の回復の倍率を掛けない)

    void AddLife(int amount = 1)
    {
        Lives = Mathf.Min(maxLives, Lives + amount);
        NetMatch.RequestHeal(amount);
    }

    readonly UiScroll confirmScroll = new UiScroll(); // 2026-10-08: はい/いいえ の確認文
    public RunLedger.CommitResult LastCommit { get; private set; } // 2026-10-08: このランの確定の結果(結果画面)

    public void Win()
    {
        if (IsGameOver) { EscapeLog($"Win() ignored: the run already ended (win={IsWin} reason={DeathReason})"); return; }
        EscapeLog($"Win() -> commit (confirmed={EscapeConfirmed} d={MaxDistance:F1})");
        IsWin = true;
        FinishRun();
    }

    void FinishRun()
    {
        FinishRunCalls++;
        if (IsGameOver) { DeathLog($"FinishRun called again (#{FinishRunCalls}){(QaLegacyDeathBehaviour ? " (legacy: runs again)" : " - ignored")}"); if (!QaLegacyDeathBehaviour) return; }
        // 2026-10-13 第3弾: 成功の確定は「控え(CommitJournal)を書く → 確定の書き込みを1回の保存にまとめる → 控えを消す」。
        // 途中で落ちても、起動時に控えから書きかけの確定をやり直す(欠けも二重もない)
        bool journal = IsWin && !DebugRun.WritesBlocked;
        if (journal)
        {
            CommitJournal.CrashPoint("before");
            WriteCommitJournal();
            CommitJournal.CrashPoint("journal");
            SaveStore.BeginBatch();
        }
        try { FinishRunCore(); }
        finally
        {
            if (journal)
            {
                CommitJournal.CrashPoint("end");
                CommitJournal.Clear();
                SaveStore.EndBatch();
                CommitJournal.CrashPoint("flushed");
            }
        }
    }

    void WriteCommitJournal()
    {
        var r = RunLedger.Current;
        bool commit = RunLedger.WouldCommit(out _);
        RunDistanceMile = DistanceMileNow; // FinishRunCore と同じ値(先に決めて、受け取る MILE を控えに書く)
        var d = new CommitJournal.Data
        {
            runId = r != null ? r.runId : "", commit = commit, stageId = r != null ? r.stageId : "",
            reached = System.Math.Max(r != null ? r.maxReached : 0.0, MaxDistanceExact), walked = r != null ? r.walked : 0.0,
            mileBefore = TotalOwnedMile, mileAfter = Mathf.Max(0, TotalOwnedMile + RunMile), run = r,
            clearCheckpoint = !NetRunLauncher.IsMultiplayerRun,
        };
        if (commit)
        {
            d.lifeAdd = d.stageId != BossManager.LastStageId && d.walked > 0.0;
            d.lifeBefore = ProgressStats.LifetimeDistance; d.lifeAfter = d.lifeBefore + d.walked;
            d.record = true; d.bestDistance = MaxDistance; d.bestTime = RunEndTime - runStartTime;
            d.rankingEligible = Leaderboard.IsEligible(r, out _);
        }
        CommitJournal.Write(d);
    }

    void FinishRunCore()
    {
        IsGameOver = true;
        gameOverRealtime = Time.realtimeSinceStartup;
        ResultRevealDelay = IsWin ? 0f : DeathPoseRevealSeconds();
        gameOverPausedTimer = 0f;
        DeathLog($"FinishRun win={IsWin} reason={DeathReason} timeScaleBefore={Time.timeScale:F2} reasons={TimeControl.DescribeActiveReasons()} hitStop={HitStop.ActiveCount} choice={levelUpPending} seq={IsRewardSequenceRunning}");
        // 死神(三姉妹)は追跡/攻撃/接触判定をここで止める(死因が何であっても)
        if (!QaLegacyDeathBehaviour) ReaperBase.StopAllForRunEnd();
        if (!QaLegacyDeathBehaviour) GameOverCleanup(); // 2026-10-06: ボス/Encounter/補助/入力の片付け(撃破の処理は通さない)
        ProgressStats.Flush(true);
        // 2026-10-08(仕様変更): 正式な記録は成功(正規の帰還)の時だけ。ゲームオーバーは記録しない(お嬢様騎士の条件だけ見る)
        resultPrevBest = GetStageBest(activeRunStageId); // 2026-10-22: RESULT の「BEST 前 → 今回」用(確定の前に覚える)
        if (IsWin) { LastCommit = RunLedger.CommitSuccess(MaxDistanceExact); CommitJournal.CrashPoint("commit"); }
        else { RunLedger.OnGameOver(MaxDistanceExact); LastCommit = RunLedger.LastResult; }
        UnlockRules.ClearRunFlags();
        UnlockManager.ClearRun(); // 2026-10-13: 仮の解放は成功の確定(CommitSuccess)でだけ残る
        gameOverTime = Time.time;
        // Safety net: Time.timeScale is a global engine setting that would
        // otherwise persist across a scene reload (Retry) - if the run
        // somehow ended while a level-up pause (or any other TimeControl
        // reason, including a leaked HitStop) was still active, this
        // guarantees the next run doesn't start frozen. TimeControl.ResetAll
        // clears every registered pause reason, not just this one, on purpose.
        TimeControl.ResetAll();
        // マルチ(2026-09-28): Resultを最優先 - 表示中のカード選択UIを閉じ、キュー中の選択も捨てる
        // (以前はフラグだけ下ろしてUIが画面に残り、VERSUS RESULTと重なることがあった)。
        if (rewardCardSequence != null && rewardCardSequence.IsRunning) rewardCardSequence.ForceReset();
        pendingLevelUpCount = 0;
        levelUpDeferredTimer = -1f;
        bossRewardDeferredPending = false;
        bossRewardDeferredExtra = 0;
        bossRewardDeferredTimer = -1f;
        NetRunLauncher.MarkFinished(IsWin ? "run finished (win)" : "run finished (game over)");
        levelUpPending = false;
        pendingChoices = null;
        lastLevelUpDiagnostic = ""; // Bugfix 2026-09-08 - see UpdatePendingChoiceWatchdog's matching comment
        // Time.time itself doesn't advance while paused for a level-up
        // choice (Time.timeScale = 0), so this naturally excludes any time
        // spent on those pauses from the recorded run time.
        RunTime = RunEndTime - runStartTime; // 脱出の成功の確定までの時間(演出の分は含めない)

        // マップ別BEST: そのランのステージIDの記録だけを更新する(帰還/ゲームオーバーの確定タイミングは従来どおりここ)。
        // マップ別BEST は RunLedger.CommitSuccess が成功の時だけ書く(2026-10-08)
        IsNewBestDistance = LastCommit != null && LastCommit.committed && LastCommit.newBest;
        // 全体の最高距離(旧の距離解放/ガチャ進行用)と最長時間も、確定した成功だけ
        bool record = LastCommit != null && LastCommit.committed && !DebugRun.BlocksSave("BestDistance/BestTime");
        if (record && MaxDistance > BestDistance)
        {
            BestDistance = MaxDistance;
            SaveStore.SetFloat(BestDistanceKey, BestDistance);
        }

        IsNewBestTime = record && RunTime > BestTime;
        if (IsNewBestTime)
        {
            BestTime = RunTime;
            SaveStore.SetFloat(BestTimeKey, BestTime);
        }

        if (IsNewBestDistance || IsNewBestTime) SaveStore.Save();

        // Reward/MILE System Ver.1, items 1/2 - DISTANCE MILE only finalizes
        // here (MaxDistance stops changing the instant the run ends);
        // ENEMY/BOSS MILE already accumulated live via RegisterEnemyKill/
        // RegisterBossDefeat.
        //
        // Run Continuation/Checkpoint Ver.1, item 12 - uses
        // Max(MaxDistance, HighestReachedDistance) rather than MaxDistance
        // alone, so a shorter post-CONTINUE segment (finishing before
        // re-reaching a previously-interrupted run's old high point) can
        // never REDUCE the Distance MILE the player already effectively
        // earned, while re-crossing already-covered ground can never grant
        // it a second time either (both are just a max, not a sum).
        //
        // Item 1/16 - FINISH (via Win()) awards the FULL RunMile; GAME OVER
        // (this method also runs for that path) LOSES it entirely instead -
        // "そのRunで獲得した未確定MILEは全て失います".
        RunDistanceMile = DistanceMileNow; // 疾走で飛ばした距離は除く(2026-10-05)。ラン中の「持ち帰り予定」(TakeHomeMile)と同じ式(2026-10-11)
        if (IsWin)
        {
            AddMile(RunMile);
            CommitJournal.CrashPoint("mile");
            if (!DebugRun.WritesBlocked && !NetRunLauncher.IsMultiplayerRun) TutorialProgress.MarkMileGuidePending(); // 初めての脱出の後: ホームでMILEの使い道を案内(2026-10-07)
        }
        else GrantVersusPayIfAny(); // 2026-11-05: VERSUS の試合の完了だけ、脱落までの MILE + 順位/REAPER ボーナスを持ち帰る(途中の切断/退出は今までどおり失う)

        // Item 15/16 - Active Run/Checkpoint is invalidated on EITHER end
        // condition (idempotent with the earlier RunCheckpoint.Clear() call
        // in TryDamagePlayer's GAME OVER branch, and the only call for the
        // FINISH/Win() path).
        // マルチプレイRunの終了で、シングルの中断データ(CONTINUE)を消さない。
        if (!NetRunLauncher.IsMultiplayerRun) RunCheckpoint.Clear();
        if (IsWin) CommitJournal.CrashPoint("checkpoint");
        NoteRunFinishedForAds(); // 広告: 初回ランの判定/MILE 2倍の元の額(通常分は上で保存済み、2026-10-10)
        DeathLog($"FinishRun done timeScale={Time.timeScale:F2}");
    }

    // GameOver/クリアの確定の時の片付け(2026-10-06)。何度呼ばれても同じ(冪等)。Boss撃破/報酬/保存の処理は通さない。
    // GAMEPLAY → PLAYER DEAD → GAME OVER CLEANUP → RESULT: ここを通った後は Gameplay 側の状態に関係なく Result の入力が通る。
    public int GameOverCleanups { get; private set; }
    bool gameOverCleaned;
    void GameOverCleanup()
    {
        if (gameOverCleaned) return;
        gameOverCleaned = true;
        GameOverCleanups++;
        DeathLog("GameOver cleanup start");
        try { if (BossManager.Instance != null) BossManager.Instance.StopForRunEnd(); } catch (System.Exception ex) { Debug.LogException(ex); }
        try { FinishFx.ReleaseAll(); } catch (System.Exception ex) { Debug.LogException(ex); } // 撃破の見た目(FINISH)を片付ける(何も待たない)
        try { BossFinish.StopAll(); } catch (System.Exception ex) { Debug.LogException(ex); } // ボスの撃破の見た目も(遭遇の終了は通さない)
        DeathLog("GameOver cleanup: bosses/encounter stopped");
        try { if (HighSpeedAssist.Instance != null) HighSpeedAssist.Instance.StopForRunEnd(); } catch (System.Exception ex) { Debug.LogException(ex); }
        DeathLog("GameOver cleanup: assist stopped");
        // 結果画面は新しいタップだけを見る(閉じたパネルの指のラッチは持ち越さない)
        UiInputGate.ClearLatch();
        showPauseMenu = false; showReturnHomeConfirm = false;
        DeathLog("GameOver cleanup done -> Result");
        EscapeLog($"defeat presentation end -> RESULT (reason={DeathReason})");
    }

    // [Death] の記録(FreezeDiagnosticsの記録にも残す)
    public void DeathLog(string msg)
    {
        string m = "[Death] " + msg;
        Debug.Log(m);
        FreezeDiagnostics.LogEvent(m);
    }

    // 死亡後に何かが時間を止めたまま(Time.timeScale=0)になっていたら戻す。結果画面/Retryは実時間で動くが、
    // 背景の演出やBGMの切り替え等は通常の時間で動くので、止まったままにしない。
    void UpdateGameOverGuard()
    {
        if (!IsGameOver || QaLegacyDeathBehaviour) return;
        if (Time.timeScale > 0f) { gameOverPausedTimer = 0f; return; }
        gameOverPausedTimer += Time.unscaledDeltaTime;
        if (gameOverPausedTimer < 0.5f) return;
        gameOverPausedTimer = 0f;
        GameOverUnpauseCount++;
        DeathLog($"time was still stopped after the run ended (reasons={TimeControl.DescribeActiveReasons()} hitStop={HitStop.ActiveCount}) -> TimeControl.ResetAll");
        TimeControl.ResetAll();
    }

    public void Retry()
    {
        DeathLog($"Retry -> Scene/Run reset start (reload scene, gameOver={IsGameOver})");
        LoadingScreen.ReloadActive("reload (retry / home / run start)"); // 2026-10-11: 裏で読み込み、長い時は「読み込み中…」(LoadingScreen)
    }

    // ===== Run Continuation/Checkpoint Ver.1 ===== //

    // Item 11 - called often enough (100m ticks, HP changes, Boss kills,
    // app pause/quit) that an abrupt app kill can't lose much, but cheap
    // enough (one JSON serialize + PlayerPrefs write) to not matter
    // performance-wise at that frequency. Deliberately does NOT touch
    // checkpointDistance - only SaveCheckpoint (Boss Reward) moves that.
    // 2026-10-10(全体点検): 被弾/撃破/100m ごとの中断データの保存は、その場で SaveStore.Save(Android は設定ファイルを丸ごと書き直す)を
    // 呼んでいて、攻撃の当て合いやボスの撃破の時に小さな引っかかりになっていた → 2秒に1回まで(最後の分は必ず書く)。
    // 一時停止/終了/中断の操作はこれまでどおりすぐ書く(SaveInterruptState)。
    float interruptSaveDueAt = -1f, lastInterruptSaveAt = -999f;
    public int InterruptSavesDeferred { get; private set; }
    void RequestInterruptSave()
    {
        float now = Time.realtimeSinceStartup;
        if (now - lastInterruptSaveAt >= 2f && interruptSaveDueAt < 0f) { interruptSaveDueAt = now + 0.3f; return; } // 少しだけ遅らせて、同じ場面の続けての要求をまとめる
        if (interruptSaveDueAt < 0f) interruptSaveDueAt = lastInterruptSaveAt + 2f;
        InterruptSavesDeferred++;
    }
    void UpdateDeferredInterruptSave()
    {
        if (interruptSaveDueAt < 0f || Time.realtimeSinceStartup < interruptSaveDueAt) return;
        interruptSaveDueAt = -1f;
        SaveInterruptState();
    }

    // 2026-10-31: ゲーム終了/端末のホームへ/×ボタン/Alt+F4 の前(AppExit)。中断の保存(既存)と進行の記録。脱出の成功としては扱わない
    public void SaveForExit(string why)
    {
        ProgressStats.Flush(true);
        SaveInterruptState();
        SaveStore.Save();
        Debug.Log($"[Exit] SaveForExit ({why}): started {HasStarted} gameOver {IsGameOver} multi {NetRunLauncher.IsMultiplayerRun} checkpointThisRun {checkpointSnapshotThisRun}");
    }

    void SaveInterruptState()
    {
        interruptSaveDueAt = -1f; lastInterruptSaveAt = Time.realtimeSinceStartup;
        if (!HasStarted || IsGameOver) return;
        // マルチプレイRunはシングル用の中断データ(CONTINUE)を上書きしない。
        if (NetRunLauncher.IsMultiplayerRun) return;
        RunCheckpoint.Data data = RunCheckpoint.Load();
        // 2026-10-15 第2弾(マスター): 再開はチェックポイントから走り直すので、ラン中の状態もチェックポイントの時点へそろえる。
        // 以前は中断の時点の MILE/EXP/カード/撃破数を保存していて、走り直しの区間で同じ敵/ボスからもう一度報酬が出ていた。
        // 中断の保存は記録の控え(ledger: 実際に走った距離/時間/デバッグ使用の印)だけを書き換える
        if (checkpointSnapshotThisRun && data.active && data.runAtCheckpoint)
        {
            data.ledger = RunLedger.Current;
            data.interruptLives = Lives; // 2026-11-03: HP だけは中断の時点(保存/アプリの終了だけで回復しない。BeginContinuedRun)
            MapCardsKeepUsedOnInterrupt(data); // 2026-11-06: 1ランに1回のカードは「使った」だけ残す(走り直しで使い直せない)
            RunCheckpoint.Save(data);
            InterruptSavesLedgerOnly++;
            return;
        }
        data.active = true;
        FillCheckpointSnapshot(data);
        RunCheckpoint.Save(data);
    }
    // チェックポイントの状態を、このランで保存したか(始め/ボスの報酬/疾走の到着/YES/CONTINUE)
    bool checkpointSnapshotThisRun;
    public int InterruptSavesLedgerOnly { get; private set; }
    public bool CheckpointSnapshotThisRun => checkpointSnapshotThisRun;
    // ランの始め(数え下ろしが終わった最初のフレーム): 0m のチェックポイント(この後の中断は、ここから走り直し)
    void EnsureStartCheckpoint()
    {
        if (checkpointSnapshotThisRun || !HasStarted || IsGameOver || CountdownActive || NetRunLauncher.IsMultiplayerRun || ArenaMode.Active) return;
        SaveCheckpoint();
    }

    // Item 7 - called once Boss Reward's card choice has fully resolved
    // (see ApplyUpgradeByCardId). This is the ONLY place checkpointDistance
    // itself advances.
    void SaveCheckpoint()
    {
        if (!HasStarted || IsGameOver) return;
        if (NetRunLauncher.IsMultiplayerRun) return; // SaveInterruptStateと同じ理由
        RunCheckpoint.Data data = RunCheckpoint.Load();
        data.active = true;
        data.runAtCheckpoint = true; checkpointSnapshotThisRun = true; // 2026-10-15 第2弾
        data.checkpointDistance = MaxDistance;
        FillCheckpointSpeed(data);
        FillCheckpointSnapshot(data);
        RunCheckpoint.Save(data);
    }

    void FillCheckpointSnapshot(RunCheckpoint.Data data)
    {
        data.characterId = activeRunCharacterId;
        data.stageId = activeRunStageId;
        data.highestReachedDistance = HighestReachedDistance;
        data.lives = Lives;
        data.interruptLives = Lives;
        data.maxLives = maxLives;
        data.level = Level;
        data.exp = Exp;
        data.expToNext = ExpToNext;
        data.enemyKillCount = EnemyKillCount;
        data.bossKillCount = BossKillCount;
        data.runEnemyMile = RunEnemyMile;
        data.runBonusMile = RunBonusMile;
        data.runRingMile = RunRingMile;
        data.runBossMile = RunBossMile;
        FillRewardSnapshot(data); // 2026-10-15: 分配の人数/端数
        data.escapeUnlocked = escapeUnlocked;
        if (BossManager.Instance != null) BossManager.Instance.ExportPool(data); // ボスの再戦プール(2026-10-02)
        data.upgradeHistoryCardIds = new List<string>();
        foreach (CardDefinition card in upgradeHistory) data.upgradeHistoryCardIds.Add(card.cardId);
        // ラン中は枠を付け替えられないので、今の枠 = このランの出発時のキャラカード(2026-11-03)
        data.characterCardsSaved = true;
        data.characterCards = new List<string>();
        for (int i = 0; i < CharacterCardSlotCount; i++) data.characterCards.Add(string.IsNullOrEmpty(characterCardIds[i]) ? "" : $"{characterCardIds[i]}:{characterCardLevels[i]}");
        ExportCardRunState(data); // カードバランス v3
        if (UltimateArt.Instance != null) data.ultimateGauge = UltimateArt.Instance.ExportGauge(); // #100 ULTIMATE
        data.finalEvolution = FinalEvolution.Export(); // FINAL EVOLUTION
        data.combo = ComboSystem.Export();             // COMBO(一時的な数え/通知済み)
        data.sprintSkippedMeters = SprintSkippedMeters; // 疾走出発(2026-10-05)
        ChallengeTracker.OnCheckpoint(RunLedger.Current); // 2026-11-08: 走り直しの基準(BREAK/空中撃破の数え)
        data.ledger = RunLedger.Current; // 2026-10-08: 途中の数値(確定前)。使ったデバッグ機能も持ち越す
        data.ldBeyond = LdBeyond; data.ldBeyondFrom = LdBeyondFrom; data.mileDistanceBase = MileDistanceBase; // ラスダンの YES の後(2026-10-13 第3弾)
        data.party = CpuParty.Export(); // CPU サポート(2026-10-14): 仲間の編成と状態
    }

    // Item 9 - "RETURN TO HOME" - NOT a FINISH: Run MILE stays unconfirmed,
    // the run itself doesn't end (IsGameOver/IsWin untouched), and
    // Checkpoint is left exactly where the last Boss Reward set it. Reuses
    // the exact same reload path GAME OVER's "Tap to Retry" already uses
    // (RetryWithTransition) - the freshly reloaded Home Room will simply
    // see RunCheckpoint.HasActiveRun still true and offer CONTINUE.
    public void ReturnToHome()
    {
        if (!HasStarted || IsGameOver) return;
        TimeControl.ResetAll(); // defensive - same reasoning as FinishRun's own reset, in case this is ever reached while still paused
        // 2026-10-03: ホームへの暗転(実時間)の間もゲームは止めておく。以前は ResetAll で動き出し、暗転中に
        // 被弾/前進して、保存したHPや距離が確認画面の時点とずれることがあった。次のシーンの Awake で解除する。
        if (!NetRunLauncher.IsMultiplayerRun) TimeControl.Pause(returnHomeTimeOwner); // マルチは従来どおり(ほかの端末の世界は止められない)
        ProgressStats.Flush(true);
        SaveInterruptState(); // 2026-10-08: 中断は未確定のまま保存(台帳ごと)。記録/解放は再開後の結果で決める
        RetryWithTransition();
    }

    // Item 13 - the door's primary action when an Active Run already
    // exists. Physically warps the player to the checkpoint's distance
    // (same mechanism DebugWarpToDistance already uses for a large jump,
    // just without that method's Debug-build-only gate - this is a real,
    // player-facing feature) and reconstructs HP/Level/EXP/MILE/Build by
    // replaying the exact same effect-application sequence a fresh run
    // would have gone through (see BeginContinuedRun).
    public void ContinueActiveRun()
    {
        if (!RunCheckpoint.HasActiveRun) return;
        if (startTransitioning || HasStarted) return;

        if (ScreenTransitionManager.Instance != null)
        {
            if (ScreenTransitionManager.Instance.IsTransitioning) return;
            startTransitioning = true;
            ScreenTransitionManager.Instance.PlayTransition(() =>
            {
                BeginContinuedRun();
                startTransitioning = false;
            }, ScreenTransitionManager.Style.DoorLight, lastDoorRect.width > 1f ? lastDoorRect : (Rect?)null);
            return;
        }
        BeginContinuedRun();
    }

    void BeginContinuedRun()
    {
        RunCheckpoint.Data data = RunCheckpoint.Load();

        HasStarted = true;
        checkpointSnapshotThisRun = true; // 2026-10-15 第2弾: 読み込んだ状態 = チェックポイント(以前の形の保存も、ここからはチェックポイント扱い)
        runStartTime = Time.time;
        RunLedger.Resume(data.ledger, data.stageId, data.characterId, Mathf.Max(data.highestReachedDistance, data.checkpointDistance)); // 2026-10-08
        ChallengeTracker.OnRunResumed(RunLedger.Current); // 2026-11-08: 走り直す区間の数えをチェックポイントの時点へ(二重加算の修正)
        // 2026-10-13: 中断前に満たした距離の条件は「仮」のまま作り直す(お知らせは出し直さない。確定は再開後の結果で)
        if (RunLedger.Current != null)
        {
            UnlockManager.ClearRun();
            UnlockManager.CheckUnlocks((float)RunLedger.Current.maxReached, notify: false);
            UnlockRules.ResumeProvisional(data.stageId, RunLedger.Current.maxReached);
        }

        MaxDistance = data.checkpointDistance;
        MaxDistanceExact = data.checkpointDistance;
        HighestReachedDistance = Mathf.Max(data.highestReachedDistance, data.checkpointDistance);
        Level = Mathf.Max(1, data.level);
        SyncLevelHpAfterResume();
        Exp = data.exp;
        ExpToNext = data.expToNext > 0f ? data.expToNext : expBaseForLevel2;
        EnemyKillCount = data.enemyKillCount;
        BossKillCount = data.bossKillCount;
        RunEnemyMile = data.runEnemyMile;
        RunBonusMile = data.runBonusMile;
        RunRingMile = data.runRingMile;
        RunBossMile = data.runBossMile;
        RestoreRewardSnapshot(data); // 2026-10-15
        RestoreBeyond(data); // ラスダンの YES の後(2026-10-13 第3弾)
        escapeUnlocked = data.escapeUnlocked;

        // プレイアブル主人公追加(2026-09-12、お嬢様騎士) - このRunが実際
        // に開始された時のキャラクター(data.characterId)を使う。Homeで
        // Character Selectの選択(SelectedCharacterId)がその後変わって
        // いても、このRun自体のキャラクターは変わらない(マスターの明示
        // 要件)。data.characterIdが空(=この仕組みが入る前に保存された
        // 旧いActive Run)の場合のみ、後方互換としてSelectedCharacterIdへ
        // フォールバックする。
        activeRunCharacterId = !string.IsNullOrEmpty(data.characterId) ? data.characterId : SelectedCharacterId;
        ApplyCharacterBaseStats(CharacterDatabase.FindById(activeRunCharacterId));
        SetCharacterCardOwner(activeRunCharacterId); // そのキャラのキャラカード枠(2026-10-02)
        RestoreRunCharacterCards(data); // 2026-11-03: 出発時の組で(中断中の付け替えを効かせない)

        // ステージ選択導線追加(2026-09-12) - 上と全く同じ理由。data.stageId
        // が空(旧いActive Run)の場合のみSelectedStageIdへフォールバック。
        activeRunStageId = !string.IsNullOrEmpty(data.stageId) ? data.stageId : SelectedStageId;
        // ステージ別ビジュアル差し替え(2026-09-13) - 必ずこの下のPlayer
        // ワープ(p.x = data.checkpointDistance)より前に呼ぶこと - ワープ
        // した瞬間にTerrainManager.Update()がx=0からcheckpointDistanceまで
        // 一気にチャンクを生成し直す(既存のDebug Warp機構と同じ)ため、
        // その生成が始まる前にテーマを確定させておく必要がある。
        if (TerrainManager.Instance != null) TerrainManager.Instance.ApplyStageTheme(activeRunStageId);

        // Item 8 - "Run中カード効果/各カードStack/Character Card由来の効
        // 果/Run中の現在能力" are reconstructed by REPLAYING the exact same
        // effect-application sequence a fresh run would have gone through
        // (Character Card baseline, then every Level Up/Boss Reward pick
        // in its original order) rather than separately serializing every
        // individual derived PlayerController stat.
        ApplyCharacterCardEffects();
        upgradeHistory.Clear();
        foreach (string cardId in data.upgradeHistoryCardIds)
        {
            CardDefinition card = CardDatabase.FindById(cardId);
            if (card == null) continue; // a card removed from the database since this save - skip rather than crash
            ApplyRunCardCapped(card, 1, "CONTINUE replay"); // 2026-10-03: 取得時と同じ上限(古い保存で9を超えていた分は効かない)
            upgradeHistory.Add(card);
        }

        // Item 10/11 - HP restored to the EXACT value at interruption, not
        // full - deliberately AFTER the replay above, which otherwise
        // leaves Lives at the reconstructed maxLives (each MaxHp card's own
        // "heals to new cap" side effect).
        RestoreCardRunState(data); // カードバランス v3: PHOENIX の消費 / SECOND WIND のクールダウン / LAST CHANCE
        if (UltimateArt.Instance != null) UltimateArt.Instance.ImportGauge(data.ultimateGauge); // #100 ULTIMATE の Gauge
        FinalEvolution.Import(data.finalEvolution); // FINAL EVOLUTION(古いデータは状態なし)
        ComboSystem.Import(data.combo);             // COMBO(古いデータは数えなし。成立はカードから計算し直す)
        SprintSkippedMeters = data.sprintSkippedMeters; // 疾走出発で飛ばした距離(MILE から除く。古いデータは0)
        // v3: 最大HPは取得のやり直しで決まる(成長 − 封印)。保存した最大HPは、カードが1枚も無い古い保存の互換のためにだけ使う
        if (data.maxLives > 0 && cardOrder.Count == 0) maxLives = data.maxLives;
        // 2026-11-06: ラン中のレベルで増えた最大HP(GameManager.LevelHp)。取得のやり直しは基本 + カードだけなので、ここで足し直す。
        //  カードが1枚も無い古い形(上の行)は保存した最大HPにもう入っているので足さない。数え(levelHpApplied)は今の Lv にそろえる(二重に足さない)
        RestoreLevelHpAfterResume(cardOrder.Count > 0);
        // 2026-11-03(ct422 の確認、HP+20 の報告): 2026-10-15 から中断の保存はチェックポイントの状態を書き換えないので、
        // チェックポイントより後に受けたダメージが CONTINUE で消えていた(例: 50/50 で始めて 2発 → 30/50 で中断 → 再開で 50/50)。
        // HP は中断の時点の値にする(最大HPはチェックポイントの時点。それを超える分は切る)。古い保存(-1)は今までどおり
        Lives = Mathf.Clamp(data.interruptLives > 0 && !ProbeLegacyContinue ? data.interruptLives : data.lives, 1, maxLives);
        Debug.Log($"[Continue] HP {Lives}/{maxLives} (interrupted {data.interruptLives}, checkpoint {data.lives}/{data.maxLives} at {data.checkpointDistance:F0}m) cards {upgradeHistory.Count}");

        // Item 7 - resumes exactly where the Boss schedule was at.
        if (BossManager.Instance != null) BossManager.Instance.RestoreNextBossDistance(data.checkpointDistance);
        if (BossManager.Instance != null) BossManager.Instance.ImportPool(data, data.checkpointDistance); // ボスの再戦プール(2026-10-02)

        // Item 14 - short safe zone right after resuming (no new Enemy/
        // Formation/Wall spawns until past this - see IsInSafeZone).
        safeZoneEndDistance = data.checkpointDistance + safeZoneLength;

        if (PlayerController.Instance != null)
        {
            Vector3 p = PlayerController.Instance.transform.position;
            p.x = data.checkpointDistance;
            FreezeDiagnostics.NoteIntendedMove("CONTINUE (checkpoint)");
            PlayerController.Instance.transform.position = p;
        }

        // Item 14 - 再開地点の足場。2026-10-03: 以前の RequestFlatRun(チャンク数の予約)は、ワープ前の0m付近の
        // 生成で使い切られて再開地点に届いていなかった。保存速度で約2秒ぶんの区間を位置で平地にし、
        // 準備画面より前に地形を生成して、キャラをその地面へ立たせる(GameManager.ResumeGate.cs)。
        ApplyCheckpointSpeed(data); // 保存時の速さ(足場の安全区間もこの速さで測る)
        SetupResumeFooting(data.checkpointDistance);
        CpuParty.RestoreFromCheckpoint(data.party); // CPU サポート(2026-10-14): 同じ仲間を、取ったカード/HP/倒れている状態のまま

        if (AudioManager.Instance != null) AudioManager.Instance.PlayGameplayBgm();

        // 2026-10-03: すぐには走り出さず、停止した画面で「準備ができたら再開」を待つ(GameManager.ResumeGate.cs)
        BeginResumeGate(autoResume: true); // 2026-10-07: 再開ボタンなし、自動で走り出して5秒で保存時の速さへ
    }

    // 再開: キャラカードの枠(メモリ上だけ。保存はしない)を、このランの出発時の組へ戻す。この後の ApplyCharacterCardEffects と
    // ラン中の表示(RUN BUILD)がこの組を使う。ランが終わるとシーンの読み直しで保存の枠へ戻る
    void RestoreRunCharacterCards(RunCheckpoint.Data data)
    {
        if (!data.characterCardsSaved || ProbeLegacyContinue) return;
        for (int i = 0; i < CharacterCardSlotCount; i++)
        {
            string e = i < data.characterCards.Count ? data.characterCards[i] : "";
            int c = string.IsNullOrEmpty(e) ? -1 : e.LastIndexOf(':');
            characterCardIds[i] = c > 0 ? e.Substring(0, c) : null;
            characterCardLevels[i] = c > 0 && int.TryParse(e.Substring(c + 1), out int lv) ? Mathf.Max(1, lv) : 1;
        }
    }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || OMM_RELEASE_PROBE
    public static bool ProbeLegacyContinue; // 確認用: 直す前の再開(チェックポイントの HP・再開時点のキャラカード)。ReleaseRunProbe の -probeLegacy
#else
    const bool ProbeLegacyContinue = false;
#endif

    // Presentation pass - RESULT->TOP goes through the shared wipe's Close
    // half, THEN reloads the scene at full navy coverage (see
    // ScreenTransitionManager.PlayCloseThenReload's own comment for how the
    // Open half survives across that reload). Falls back to the old
    // instant reload if a scene was built before this manager existed.
    // 2026-10-10(全体点検): 別の画面の切り替えの最中に呼ばれると、以前は黙って捨てられた(ラスダンの「NO」/広告の後のホームへ が
    // 永久に進まない)→ 切り替えが終わるまで待ってから行う(Update で)
    bool retryQueued;
    public int RetryQueued { get; private set; }
    void RetryWithTransition()
    {
        if (ScreenTransitionManager.Instance != null)
        {
            if (ScreenTransitionManager.Instance.IsTransitioning) { if (!retryQueued) { retryQueued = true; RetryQueued++; DeathLog("Retry queued (another transition is running)"); } return; }
            retryQueued = false;
            ScreenTransitionManager.Instance.PlayCloseThenReload(Retry, ScreenTransitionManager.Style.Fade);
            return;
        }
        Retry();
    }
    void UpdateQueuedRetry()
    {
        if (!retryQueued) return;
        if (ScreenTransitionManager.Instance != null && ScreenTransitionManager.Instance.IsTransitioning) return;
        RetryWithTransition();
    }

    void OnGUI()
    {
        // Bug #001 診断フェーズ (2026-09-08) - 意図的にAnyOverlayOpen等の
        // 分岐の外(=Level Up/Boss Reward/Pauseで隠れている最中でも見える
        // 位置)に置く。まさにFreeze中こそこのパネルを見たいため。
        // 診断表示(2026-09-27 改修) - Bug#001のBOSS診断パネル/Freeze・Warpログ/ボスSnapshotは、
        // 常時表示・自動で開く方式をやめ、DiagnosticsOverlay(Debug Mode中のRunだけ)の小さな
        // 「診断ログ」「BOSS診断」ボタンから開く。異常検知時は「ログ保存済み」を短く出すだけ。

        // Drawn first (before every other element) so everything else on
        // the top screen layers on top of it, and only while that screen
        // is showing - it must never bleed into gameplay. A single static
        // painted scene (per the "背景画像は、停止で" brief) scaled to
        // always fully cover the screen (like ScaleAndCrop) and centered -
        // it's a specific one-off composition (a particular castle, a
        // particular cliff edge), not a seamless tileable pattern, so
        // unlike the small foreground clouds below, this deliberately does
        // NOT scroll/drift.
        // Home Room UI reconstruction pass - the background draw itself now
        // just fills bgRoomRect (a field, not a local) so the title-screen
        // block further down can reuse the EXACT same on-screen rect to
        // place the room's tap targets (door/bed/book/desk) as fractions of
        // it - guarantees they track the image correctly regardless of
        // device aspect ratio, since bgRoomRect already accounts for the
        // "cover" crop/letterbox math. The old drifting-cloud layer is
        // gone - an enclosed room has no sky to drift clouds across (see
        // SceneBuilder's own comment on topCloud).
        // Home待機演出: Home非表示(ラン中/サブ画面)の間は毎回Resetして、途中の
        // 姿勢・コイン・粒子を残さない(戻った時に多重起動もしない)。
        GetIdleFx().SetVisible(!HasStarted && !AnyOverlayOpen && topBackground != null);

        if (!HasStarted && !AnyOverlayOpen && topBackground != null)
        {
            float coverScale = Mathf.Max((float)Screen.width / topBackground.width, (float)Screen.height / topBackground.height);
            float bgWidth = topBackground.width * coverScale;
            float bgHeight = topBackground.height * coverScale;
            bgRoomRect = new Rect((Screen.width - bgWidth) / 2f, (Screen.height - bgHeight) / 2f, bgWidth, bgHeight);
            if (HomePortrait)
            {
                // 縦: 画面全体は同じ絵を暗く(余りを埋める)、その上に部屋の絵を縦横比のまま。境目は暗くぼかす
                Color keepBg = GUI.color;
                GUI.color = new Color(0.3f, 0.27f, 0.26f, 1f);
                GUI.DrawTexture(bgRoomRect, topBackground, ScaleMode.StretchToFill);
                GUI.color = keepBg;
                bgRoomRect = PortraitHome().room;
                GUI.DrawTexture(bgRoomRect, topBackground, ScaleMode.StretchToFill);
                for (int i = 0; i < 8; i++)
                {
                    float a = 0.5f * (1f - i / 8f), hh = 4f;
                    UiKit.Fill(new Rect(0f, bgRoomRect.y + i * hh, Screen.width, hh), new Color(0f, 0f, 0f, a));
                    UiKit.Fill(new Rect(0f, bgRoomRect.yMax - (i + 1) * hh, Screen.width, hh), new Color(0f, 0f, 0f, a));
                }
            }
            else
            {
                // 2026-10-10(全体点検): 横長が足りない横画面(4:3 のタブレット等)では、画面いっぱいに切り取ると左のキャラの額/右のガチャ機が
                // 画面の外へ出ていた → 左右の切り取りは各4%まで。足りない分は上下に余りを作り、縦画面と同じく暗くした同じ絵で埋める
                float fitScale = Mathf.Min(coverScale, Screen.width / (topBackground.width * 0.92f));
                if (fitScale < coverScale - 0.0001f)
                {
                    Color keepBg = GUI.color;
                    GUI.color = new Color(0.3f, 0.27f, 0.26f, 1f);
                    GUI.DrawTexture(bgRoomRect, topBackground, ScaleMode.StretchToFill);
                    GUI.color = keepBg;
                    float w2 = topBackground.width * fitScale, h2 = topBackground.height * fitScale;
                    bgRoomRect = new Rect((Screen.width - w2) / 2f, (Screen.height - h2) / 2f, w2, h2);
                    GUI.DrawTexture(bgRoomRect, topBackground, ScaleMode.StretchToFill);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = 0.5f * (1f - i / 8f), hh = 4f;
                        UiKit.Fill(new Rect(0f, bgRoomRect.y + i * hh, Screen.width, hh), new Color(0f, 0f, 0f, a));
                        UiKit.Fill(new Rect(0f, bgRoomRect.yMax - (i + 1) * hh, Screen.width, hh), new Color(0f, 0f, 0f, a));
                    }
                }
                else GUI.DrawTexture(bgRoomRect, topBackground, ScaleMode.StretchToFill);
            }
        }

        // Always-visible build stamp - offset right of center (not dead
        // center) so it doesn't sit on top of PlayerController's ascend
        // hold/countdown text, which is centered along this same bottom row.
        GUIStyle buildStyle = new GUIStyle(GUI.skin.label);
        buildStyle.fontSize = 12;
        buildStyle.alignment = TextAnchor.LowerLeft;
        buildStyle.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
        string buildText = "build " + Application.version;
        Rect buildRect = new Rect(Screen.width * 0.66f, Screen.height - 26f, 240f, 22f);
        // 2026-11-14: 製品版では出さない(本番設定の点検: 開発用の表示。版は設定の「このゲームについて」と問い合わせのメールにある)
        if (!StoreCapture.Clean && DevGate.On) // ストア素材の撮影中は出さない(2026-10-23)
        {
            UiBackdrop.Draw(buildRect, 0.35f);
            LocGUI.Label(buildRect, buildText, buildStyle);
        }
        // 著作権の表記(2026-10-26): タイトル(ホーム)の画面の下の中央に控えめに。ランの中・ほかの画面を開いている間は出さない
        if (!HasStarted && !AnyOverlayOpen)
        {
            float cs = Mathf.Clamp(Mathf.Min(Screen.width, Screen.height) / 720f, 1f, 2.6f);
            var copyStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(13f * cs), alignment = TextAnchor.LowerCenter, normal = { textColor = new Color(1f, 1f, 1f, 0.55f) } };
            float chh = 22f * cs, cww = 260f * cs;
            GUI.Label(new Rect((Screen.width - cww) * 0.5f, Screen.height - chh - 4f * cs - StableSafeArea.Rect.y, cww, chh), AppInfo.Copyright, copyStyle);
        }

        // Distance/level/EXP/BEST/hearts are the in-run HUD - meaningless
        // (and, per feedback, just visual clutter) on the title screen or
        // while the Deck Edit screen is open, so all of it is skipped in
        // both cases. BEST alone gets a small standalone display back on
        // the title screen (see the title block below) since it's still
        // relevant there.
        // 2026-10-09: 疾走中のリングの3択は、止めた疾走の画面(SprintRunner の背景)の上で選ぶ。疾走の画面に距離/進み具合が
        // 写っているので、ランの HUD は重ねない(重ねると ダンジョンのランへ戻ったように見える)
        bool sprintChoiceBackdrop = SprintActive && SprintRunner.Instance != null && SprintRunner.Instance.ChoiceBackdropShown;
        if (HasStarted && !AnyOverlayOpen && !sprintChoiceBackdrop)
        {
            if (Event.current.type == EventType.Repaint) NoteHudLayout(); // HUD の位置が変わった時だけ記録(2026-10-10)
            // Left: BEST/DISTANCE, same panel shape, stacked. Center: Lv/EXP
            // grouped into one panel. Right: HP. All three share
            // HudPanelHeight/top offset - see the Get*PanelRect getters -
            // so this reads as one aligned strip instead of separately
            // placed boxes.
            // 闘技場(2026-10-06): BEST とレベル/経験値は関係が無いので出さない(距離は「○km地点相当」の強さとして出す)
            BeginHud(); // 2026-10-10: HUD は短辺 720 を基準に k 倍(HudK)
            if (!HudPrefs.Legacy) DrawHudV2(); // 2026-10-31: 刷新した HUD(GameManager.HudV2.cs)
            else {
            if (!ArenaMode.Active) DrawStatPanel(V(GetBestPanelRect()), "BEST", FormatDistanceExact(BestDisplayValue), HudGoldColor);
            DrawStatPanel(V(GetDistancePanelRect()), TeamDistance.HudLabel, FormatDistanceExact(HudDistanceExact), HudValueColor, flashIntensity: DistanceFlashIntensity); // 疾走中(リングの3択)は疾走の距離 / 協力のマルチはチーム走行距離(2026-11-24)
            DrawSpeedHud();
            DrawTakeHomeHud(); // 2026-10-11: 持ち帰り予定 MILE
            DrawFinalEvoHud(); // 2026-10-24: FINAL EVOLUTION の残り時間

            if (!ArenaMode.Active) DrawLevelAndExp();
            DrawHeartsPanel();
            }
            EndHud();
            DrawEscapeTakeHome(); // 脱出の長押しの間: 今回の持ち帰り/帰還後の所持/ガチャの回数
            DrawControlHint(); // 2026-12-12: 走行中の操作ヒント(GameManager.ControlHint.cs。表示だけ)

            // 開発ビルドではDEBUG TOOLSの中に表示する(リリースビルドのDebug Modeでは従来どおりここに出す)。
            if (DebugMode && !Debug.isDebugBuild) DrawDebugSpeedReadout(SafeLeft() + UiMargin, HudLeftColumnBottom + HudPanelGap + 4f);
            if (DebugMode && Debug.isDebugBuild) DrawDistanceWarpDebugUI();

            DrawUnlockAnnouncement();
            DrawEscapeAvailableBanner();
            if (CountdownActive) DrawRunStartCountdown();
            { int pl = PadNav.BeginLayer(4); DrawResumeGate(); PadNav.EndLayer(pl); } // 中断セーブからの再開: ボタン/3-2-1/GO!(2026-10-03)

            // Item 9 - small Pause/Menu button, hidden while a Level Up/
            // Boss Reward card choice is already showing its own pause
            // overlay (avoids stacking two independent pause states).
            // Bugfix 2026-09-07 (Bug #001, contributing factor) - this used
            // to be gated ONLY on levelUpPending, not on
            // IsBossPresentationActive() - meaning during Boss Spawn/Defeat
            // Presentation (BEFORE levelUpPending ever flips true for the
            // Boss Reward choice), this button was still fully visible and
            // tappable, and since OnGUI runs regardless of Time.timeScale, a
            // tap here could set Time.timeScale directly while
            // BossMilestonePresentation's own TempoDown/PlayWarning coroutine
            // was independently animating that SAME value - the two writers
            // could race, and closing Pause mid-Presentation would forcibly
            // resume gameplay out from under whichever Presentation was still
            // expecting to hold it paused. Excluded now too, same as
            // levelUpPending.
            if (!IsGameOver && !levelUpPending && !IsBossPresentationActive())
            {
                int padLayer = PadNav.BeginLayer(PadNav.HudLayer); // II はラン中の HUD(パッドでは START で開く)
                hudScaleOff = true; // 2026-10-31: 一時停止のボタンとメニューは HUD の大きさの設定を掛けない(押せる大きさを保つ)
                BeginHud();
                Color pauseKeep = GUI.color;
                if (HudPrefs.HiddenMode && !showPauseMenu) GUI.color = new Color(1f, 1f, 1f, 0.55f); // 非表示モード: 控えめに(押せる範囲は同じ)
                bool pauseTapped = DrawStyledButton(V(GetPauseButtonRect()), "", 22f, primary: showPauseMenu);
                UiIcons.DrawPause(V(GetPauseButtonRect())); // 2026-10-20: 文字の II → 角の丸い白銀の太い縦棒2本(エステルさんと相談: 操作の記号は白、コードで正確に)
                GUI.color = pauseKeep;
                EndHud();
                PadNav.EndLayer(padLayer);
                if (pauseTapped)
                {
                    showPauseMenu = !showPauseMenu;
                    if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(showPauseMenu ? SeId.Pause : SeId.Resume); // 音の再設計(2026-10-06)
                    if (showPauseMenu) { if (!MpRun.PauseOnlyMe) TimeControl.Pause(pauseMenuTimeOwner); } // 2026-11-24: マルチは自分だけ止まる(IsLocalNetHoldOpen)
                    else TimeControl.Resume(pauseMenuTimeOwner);
                }
                if (showPauseMenu) { int pl = PadNav.BeginLayer(4); DrawPauseMenu(); PadNav.EndLayer(pl); }
                hudScaleOff = false;
            }
        }
        { int pl = PadNav.BeginLayer(5); DrawReturnHomeConfirm(); PadNav.EndLayer(pl); }

        // The level-up choice UI itself is now the RewardCardSequence
        // (Canvas-based card draw/flip/select presentation, kicked off from
        // TriggerLevelUpChoice) instead of an IMGUI overlay drawn here.
        //
        // Temporary diagnostic: shows exactly which step the sequence is on
        // (see RewardCardSequence.LogStep) so a freeze can be pinned down
        // without needing adb/logcat access - drawn via IMGUI, which is
        // unaffected by Time.timeScale, so it keeps updating even if the
        // sequence itself has actually stalled.
        if (DebugMode && !string.IsNullOrEmpty(lastLevelUpDiagnostic))
        {
            GUIStyle diagStyle = new GUIStyle(GUI.skin.label);
            diagStyle.fontSize = 16;
            diagStyle.alignment = TextAnchor.UpperCenter;
            diagStyle.normal.textColor = Color.cyan;
            Rect diagRect = new Rect(0f, Screen.height * 0.5f - 90f, Screen.width, 26f);
            DrawCenteredBackdrop(diagRect, lastLevelUpDiagnostic, diagStyle);
            LocGUI.Label(diagRect, lastLevelUpDiagnostic, diagStyle);
        }

        if (DebugMode && levelUpPending && !string.IsNullOrEmpty(RewardCardSequence.DebugStep))
        {
            GUIStyle stepStyle = new GUIStyle(GUI.skin.label);
            stepStyle.fontSize = 16;
            stepStyle.alignment = TextAnchor.UpperCenter;
            stepStyle.normal.textColor = Color.yellow;
            string stepText = "STEP: " + RewardCardSequence.DebugStep;
            Rect stepRect = new Rect(0f, Screen.height * 0.5f - 60f, Screen.width, 26f);
            DrawCenteredBackdrop(stepRect, stepText, stepStyle);
            LocGUI.Label(stepRect, stepText, stepStyle);
        }

        // ホーム(!HasStarted)では、ギア/設定/DEBUG列を「入力判定は従来どおり最初(ここ)」で行い、
        // 見た目の描画はRepaint時に部屋の演出・ホットスポットより手前(後ろの方)で行う。
        // (IMGUIは呼び出し順=描画順のため、ここで描くと演出画像に隠れていた。)
        if ((!HasStarted || IsGameOver) && !AnyOverlayOpen)
        {
            // A small gear icon (bottom-left, per the reference mockup)
            // toggles the whole settings/debug column below instead of it
            // always being on screen - reads as a much simpler title
            // screen at a glance while keeping every toggle (including
            // DEBUG's own, which must stay reachable somehow or it could
            // never be turned back on) exactly as available as before,
            // just one tap further away.
            if (!HasStarted) GachaPopupInput(); // ガチャの確認中: 本体以外への押下は吸い取る(背後のボタンへ通さない、2026-10-07)
            if (HasStarted || Event.current.type != EventType.Repaint) DrawHomeChrome();
        }

        if (!HasStarted && !AnyOverlayOpen)
        {
            // One-shot intro fade, staggered: logo first, then the room's
            // tap targets shortly after - same two-window timing the old
            // START/DECK buttons used, just applied to the room hotspots
            // instead. Both windows are short (0.5s) and don't block input.
            float logoFadeAlpha = Mathf.Clamp01(titleIntroTimer / 0.5f);
            float roomFadeAlpha = Mathf.Clamp01((titleIntroTimer - 0.25f) / 0.5f);

            // Home待機演出(2026-09-21) - 背景側の演出(静止カーテン/扉/カード/本の光/
            // 光の粒子)はロゴより奥・各ホットスポットの絵より奥に描く。粒子はロゴ
            // と肖像画の領域では薄くする(視認性優先)。
            {
                var quiet = new System.Collections.Generic.List<Rect>();
                if (titleLogo != null && bgRoomRect.width > 0f) quiet.Add(HomeLogoRect());
                if (bgRoomRect.width > 0f) quiet.Add(FracRect(bgRoomRect, 0.02f, 0.14f, 0.17f, 0.38f));
                DrawHomeAmbientAnimations(roomFadeAlpha, quiet.ToArray());
            }

            if (titleLogo != null)
            {
                // Home Room UI reconstruction pass - new "ONE MORE MILE /
                // To the Next Me" logo, much wider/shorter aspect than the
                // old one; same width-fraction approach, height follows
                // automatically from the new texture's own aspect ratio.
                // Ver.1 finishing pass, item 8 - "少し縮小・上寄せ" (was
                // hiding too much of the door/room below it): 0.6 -> 0.46
                // width fraction, top margin 0.03 -> 0.015 of screen height.
                // Home画面改善依頼⑦(2026-09-16), item 8 - ロゴ・扉・NEXT
                // STAGEの中心をできるだけ同じ縦軸に揃える。基準は扉の中心
                // (DoorCenterFrac、doorRectのx0/x1の中点をそのまま定数化した
                // もの)。以前はScreen.width/2(=bgRoomRectの中心、フラクション
                // 0.5)を使っていたが、扉自体が背景アート上でフラクション
                // 0.4825の位置に描かれているため、画面の見た目の中心からは
                // 常にわずかに左へズレていた。
                Rect logoRect = HomeLogoRect(); // 縦画面は画面の上の中央(2026-10-08)
                Color prevLogo = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, logoFadeAlpha);
                GUI.DrawTexture(logoRect, titleLogo, ScaleMode.ScaleToFit);
                GUI.color = prevLogo;
            }
            else
            {
                GUIStyle titleTextStyle = new GUIStyle(GUI.skin.label);
                titleTextStyle.fontSize = 48;
                titleTextStyle.fontStyle = FontStyle.Bold;
                titleTextStyle.alignment = TextAnchor.MiddleCenter;
                titleTextStyle.normal.textColor = new Color(1f, 1f, 1f, logoFadeAlpha);
                Rect titleRect = new Rect(0f, Screen.height * 0.03f, Screen.width, 70f);
                DrawCenteredBackdrop(titleRect, GameTitle, titleTextStyle);
                LocGUI.Label(titleRect, GameTitle, titleTextStyle);
            }

            // Home Room UI reconstruction pass - "部屋に存在する物を触る"
            // instead of a menu of buttons. Every hotspot below is a plain
            // invisible GUI.Button (no visible skin - DrawRoomHotspot draws
            // only a brief tap-flash, never a permanent box) positioned as
            // a fraction of bgRoomRect (the room background's actual
            // on-screen rect, set earlier this same OnGUI call), so they
            // stay aligned with the painted room regardless of aspect
            // ratio. Exact fractions are a first pass against the supplied
            // reference art - nudge them here if they drift from the
            // visible objects once seen on a real device.
            // Home画面改善依頼⑪(2026-09-17), item3-5 - 装備表示を撤去した
            // ぶんの「寂しさ」を、控えめな環境アニメーションで補う。

            if (bgRoomRect.width > 0f)
            {
                Color prevRoom = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, roomFadeAlpha);
                // Every hotspot below skips its own hit-test entirely while
                // the Gacha Result popup is up, so a tap can't be consumed
                // out from under that popup's own OK button (see
                // DrawRoomHotspot's own comment).
                bool roomInteractable = !gachaResultOpen && !showNewRunConfirm && !NetDebugUI.BlocksHomeInput && !UiInputGate.Blocked;

                // Door (center) - Run Continuation/Checkpoint Ver.1, item
                // 13 - CONTINUE (if an Active Run exists) or a fresh Run,
                // same as the old START button.
                Rect doorRect = FracRect(bgRoomRect, 0.40f, 0.14f, 0.565f, 0.65f);
                // Home画面改善依頼②(2026-09-15), item 4 - 扉は背景の絵に
                // 完全に溶け込んでおり、タップ可能だと伝わる手がかりが
                // 従来皆無だった(タップ時のフラッシュのみ)。中央の扉は
                // 画面の主役でもあるため、他より少し目立つ枠線にした。
                // Home画面改善依頼⑤(2026-09-16), item 4 - 常時の矩形の縁が
                // 「判定枠」に見え貼り付け感の一因になっていたため撤去し、
                // 扉の形に沿って重ねる柔らかい明滅(DrawAmbientGlow)へ置き
                // 換えた。扉は引き続き画面の主役(item 7)なので、他の
                // hotspotより上限の明るさをわずかに高くしてある。
                // Home環境アニメーション強化依頼(2026-09-17), item5 -
                // 「扉下部/隙間にごく薄い暖色光のゆらぎ」がまだ弱く見えた
                // ため上限を0.11→0.16へ引き上げた(周期はそのまま)。
                // Home画面改善依頼⑦(2026-09-16), item 9 - 扉だけは共通の
                // DrawRoomHotspot(全面が白くフラッシュするだけの汎用反応)
                // ではなく専用のDrawDoorHotspotを使い、「取っ手が少し明るく
                // なる」「縁が一瞬金色に光る」「軽いScale/Glow反応」を扉
                // 専用の見た目で表現する(扉が画面の視覚的な主役であるため)。
                if (DrawDoorHotspot(doorRect, ref doorHotspotFlashTimer, roomInteractable, roomFadeAlpha) && roomFadeAlpha > 0.99f)
                {
                    lastDoorRect = doorRect;
                    OnDoorTapped();
                }
                if (roomFadeAlpha > 0.5f && UnlockRules.AnyNewStage) DrawNewDot(doorRect); // 2026-10-08: 新しいマップが増えた

                // 2026-10-14: 中断中のランの「CONTINUE」の表示と小さな「NEW RUN」は、扉の下の「続きから」「はじめから」の札へ(GameManager.HomeSigns.cs)

                // キャラクター選択画面(2026-09-12) - 参考画像の「マント+
                // 剣が置かれている装備スペース」に相当する導線。既存の
                // 室内アートにはこれに対応する物が描かれていないため(他の
                // 4つと違い完全に透明なDrawRoomHotspotだけでは押せることが
                // 伝わらない)、マスター指示どおりここだけ簡単なパネル+
                // アイコン+ラベル+淡い発光を明示的に描画する。Bedの真上、
                // Doorとは重ならない領域。
                // Home画面レイアウト調整(2026-09-14) - マスター報告
                // 「パネルが大きい割にカードの右側に大きな空白がある」への
                // 対応。根本原因はパネルの縦横比(幅0.28:高さ0.30≒横長)が
                // 縦長のポートレート画像と噛み合っておらず、DrawCharacter
                // Hotspot内でiconHがavailableHに合わせて縮められた結果
                // iconWがavailableW未満になり、余白が生まれていたこと。
                // 幅を約半分(0.30→0.16)に絞ってポートレート自身の縦横比へ
                // 近づけ、「大きな空箱にカード1枚」に見えないようにした。
                // また、y0を0.05→0.10へ下げ、左上のBEST表示(SafeTop()+
                // UiMargin基準の固定72px矩形)と実際に重なっていた既存の
                // 不具合(「CHARACTER」ラベルの頭が隠れていた)も合わせて
                // 解消した。
                // Home画面改善依頼②(2026-09-15), item 2 - 「BEST表示と
                // CHARACTERパネルの間に少し余白を」に対応し、y0を0.10→
                // 0.14へさらに下げてBESTパネルとの間隔を広げた。パネルを
                // 必要以上に大きくしないよう高さは0.27→0.24へわずかに
                // 縮めた(内部の余白はDrawCharacterHotspot側で確保)。
                Rect characterRect = FracRect(bgRoomRect, 0.02f, 0.14f, 0.17f, 0.38f);
                // ブラッシュアップ点検(2026-09-18)で発覚した不具合の修正:
                // 背景画像(1536x1024、縦横比1.5)よりも横長な画面(最近の
                // スマホの横画面によくある20:9等)では、cover-scaleのcropで
                // bgRoomRect.yが負値になり、上記フラクション計算の結果
                // characterRectが左上の固定BEST表示パネル(titleBestRect、
                // 高さ72px)と重なってしまっていた。フラクション自体は
                // そのままに、最終的なyだけBESTパネルの下端を下回らないよう
                // 安全側にクランプする(通常のアスペクト比では発火しない)。
                float minCharacterTop = SafeTop() + (UiMargin + 72f + 16f) * (HomePortrait ? 1f : HudK);
                if (characterRect.y < minCharacterTop) characterRect.y = minCharacterTop;
                if (HomePortrait && characterRect.x < SafeLeft() + 6f) characterRect.x = SafeLeft() + 6f; // 縦: 絵の左の端が切れても額は画面に入れる
                DrawCharacterHotspot(characterRect, roomInteractable, roomFadeAlpha);

                // Home画面改善依頼⑪(2026-09-17), item1 - キャラ連動の装備/
                // 持ち物表示(旧DrawCharacterBelongings)はHomeから撤去した。
                // 工数に対して見た目の改善が薄いという判断による方針転換
                // (Character Select自体やCharacterDefinition.belongingsの
                // データ自体は無改造 - 将来また使う可能性を潰さない)。

                // Home画面 / Stage Select改善依頼(2026-09-16), item4/5 -
                // マスター指示「Homeにはマップを常設しない」に対応し、
                // NEXT STAGEホットスポット(旧DrawStageHotspot)自体を撤去
                // した。行き先の選択は出発時(扉タップ→Stage Select)専用の
                // 画面へ完全に分離している - OnDoorTapped参照。

                // Bed/scattered cards (bottom-left) - Card Edit (Owned/
                // Character Cards/Deck/Convert).
                Rect bedRect = FracRect(bgRoomRect, 0.0f, 0.52f, 0.32f, 1.0f);
                if (DrawRoomHotspot(bedRect, ref bedHotspotFlashTimer, roomInteractable) && roomFadeAlpha > 0.99f)
                {
                    OpenDeckEdit();
                }

                // Book stack (bottom-right corner) - Card Fusion.
                Rect bookRect = FracRect(bgRoomRect, 0.78f, 0.78f, 1.0f, 1.0f);
                if (DrawRoomHotspot(bookRect, ref bookHotspotFlashTimer, roomInteractable) && roomFadeAlpha > 0.99f)
                {
                    OpenCardFusion();
                }

                // Desk CARD GACHA machine - drawn as a prop directly onto
                // the scene (not present in the room art itself), tap
                // executes the Gacha inline (item 4) - no dedicated screen.
                if (gachaMachineTexture != null)
                {
                    // Home画面改善依頼②(2026-09-15) - マスター報告「椅子の
                    // 前で宙に浮いている」への対応。前回(0.83/0.38)はまだ
                    // 机の奥行きより低く、椅子の背もたれ付近まで機体の下端
                    // が届いていたと判断し、Y位置を0.38→0.26(机の天板の
                    // 高さ)へさらに引き上げ、幅も0.12→0.10へ縮小して周囲の
                    // 家具(本・カップ・コンパス)との遠近感を合わせた。
                    float machineWidth = bgRoomRect.width * 0.10f;
                    float machineAspect = gachaMachineTexture.height / (float)gachaMachineTexture.width;
                    float machineHeight = machineWidth * machineAspect;
                    float shakeOffset = gachaMachineShakeTimer > 0f
                        ? Mathf.Sin(gachaMachineShakeTimer * 55f) * 4f * (gachaMachineShakeTimer / gachaMachineShakeDuration)
                        : 0f;
                    Rect machineRect = new Rect(
                        bgRoomRect.x + bgRoomRect.width * 0.83f - machineWidth / 2f + shakeOffset,
                        bgRoomRect.y + bgRoomRect.height * 0.26f,
                        machineWidth, machineHeight);
                    // 2026-11-15(エステル): 縦画面では部屋の絵の右が切れて、台も右端で半分切れていた → 台の右端(飾りの分を含む)が画面に入るまで左へ
                    if (HomePortrait)
                    {
                        float maxRight = Screen.width - SafeRight() - machineWidth * 0.18f;
                        if (machineRect.xMax > maxRight) machineRect.x -= machineRect.xMax - maxRight;
                    }

                    // Home画面改善依頼⑤(2026-09-16), item 3 - 「独立した
                    // スタンプのように見えないように」。単一の均一な影
                    // 矩形は縁がくっきりして見え、それ自体が「貼った影
                    // 画像」に見えてしまっていた。外側ほど薄い2枚重ねに
                    // し、縁が滲んだ柔らかい接地影に近づけた(新規テクス
                    // チャなしで済む、このファイル内の他の影と同じ単色
                    // 矩形近似の延長)。
                    Color prevShadow = GUI.color;
                    float shadowWidthOuter = machineWidth * 0.95f;
                    float shadowHeightOuter = machineHeight * 0.16f;
                    Rect shadowRectOuter = new Rect(machineRect.x + (machineWidth - shadowWidthOuter) / 2f, machineRect.yMax - shadowHeightOuter * 0.55f, shadowWidthOuter, shadowHeightOuter);
                    GUI.color = new Color(0f, 0f, 0f, 0.22f * roomFadeAlpha);
                    GUI.DrawTexture(shadowRectOuter, Texture2D.whiteTexture);
                    float shadowWidthInner = machineWidth * 0.68f;
                    float shadowHeightInner = machineHeight * 0.10f;
                    Rect shadowRectInner = new Rect(machineRect.x + (machineWidth - shadowWidthInner) / 2f, machineRect.yMax - shadowHeightInner * 0.55f, shadowWidthInner, shadowHeightInner);
                    GUI.color = new Color(0f, 0f, 0f, 0.32f * roomFadeAlpha);
                    GUI.DrawTexture(shadowRectInner, Texture2D.whiteTexture);
                    GUI.color = prevShadow;

                    Color prevMachine = GUI.color;
                    float glow = Mathf.Max(deskHotspotFlashTimer / roomHotspotFlashDuration, gachaMachineShakeTimer > 0f ? 0.5f : 0f);
                    // Item 13 - Gacha Visual Evolution: since no dedicated
                    // per-stage art exists yet, a simple tint stands in
                    // (real art can just replace GachaMachineStageTint's
                    // per-case color with Color.white once it exists, no
                    // other code changes needed).
                    Color stageTint = GachaMachineStageTint(CurrentGachaStage);
                    // Home画面改善依頼②(2026-09-15) - マスター報告「背景
                    // 光源に対して明るさ・コントラストが浮きすぎる」への
                    // 対応。室内の暖色ランプ光に馴染むよう、タップ時の発光
                    // (glow)が無い通常時はわずかに(12%)減光する - 各ステージ
                    // 色の相対的な違いはそのまま保ちつつ、部屋の照度に近づけた。
                    Color dimmedTint = stageTint * 0.88f;
                    Color baseColor = new Color(dimmedTint.r, dimmedTint.g, dimmedTint.b, roomFadeAlpha);
                    GUI.color = Color.Lerp(baseColor, new Color(1f, 0.92f, 0.6f, roomFadeAlpha), Mathf.Clamp01(glow));
                    // Home待機演出(2026-09-21) - 機械本体だけが接地点(下端中央)を軸にぐらぐら
                    // 揺れて収まる。影と、下のGUI.Button(machineRect)のタップ判定は回転しない。
                    HomeIdleFx idleGacha = GetIdleFx();
                    Matrix4x4 gachaPrevMatrix = GUI.matrix;
                    float gachaAngle = idleGacha.GachaAngle();
                    if (Mathf.Abs(gachaAngle) > 0.0001f) GUIUtility.RotateAroundPivot(gachaAngle, new Vector2(machineRect.center.x, machineRect.yMax));
                    Color machineTint = GUI.color;
                    gachaSkinFx.DrawBehind(machineRect, roomFadeAlpha); // 2026-11-06: マップ別の見た目(後ろの光・飾り)
                    GUI.color = machineTint;
                    GUI.DrawTexture(machineRect, GachaMachineArt, ScaleMode.ScaleToFit);
                    gachaSkinFx.DrawFront(machineRect, roomFadeAlpha); // 前の飾り・窓の光・予兆・粒子
                    GUI.matrix = gachaPrevMatrix;
                    GUI.color = prevMachine;
                    // 揺れに合わせたコイン(装飾のみ。所持金・報酬処理とは無関係)。
                    idleGacha.UpdateCoins(machineRect);
                    idleGacha.DrawCoins(roomFadeAlpha);

                    // Home画面改善依頼⑤(2026-09-16), item 3/4 - 常時の金の
                    // 縁取りを撤去。Gacha機はタップ/振動時に`glow`で暖色
                    // ハイライトへ寄る反応が既にあり、それ自体が「ホバー/
                    // タップ時の軽い発光で示す」という要望を満たしている
                    // ため、常時枠を重ねて貼り付け感を足す必要がなかった。

                    lastGachaMachineRect = machineRect;
                    // 2026-10-23: 押せる範囲は絵の見える所だけ(絵の左右の透明な余白 9%/12.5% を除く。5段階とも同じ外形)。右上のボタンの列と重ならない
                    Rect machineHit = new Rect(machineRect.x + machineRect.width * 0.09f, machineRect.y, machineRect.width * (1f - 0.09f - 0.125f), machineRect.height);
                    lastGachaMachineHitRect = machineHit;
                    // 確認中も本体は押せる(確認を閉じて次の1回)。確認中のパッド/キーの選択は確認の層の中で行う
                    bool machineInteractable = (roomInteractable || (gachaResultOpen && !showNewRunConfirm && !NetDebugUI.BlocksHomeInput && !UiInputGate.Blocked));
                    if (machineInteractable && ((!gachaResultOpen && !HomeSignsTakeFocus && PadNav.Button(machineHit)) | GUI.Button(machineHit, GUIContent.none, GUIStyle.none)) && roomFadeAlpha > 0.99f)
                    {
                        OnGachaMachineTapped();
                    }
                    if (!HomePortrait && !gachaResultOpen) DrawAdGachaButton(machineRect, roomInteractable, roomFadeAlpha); // 広告で1回引く(2026-10-10)

                    // Bugfix 2026-09-05, item 5 - the always-on "CARD GACHA
                    // Lv.X / NEXT EVOLUTION Ym" label sitting directly on the
                    // Home Room background read as stray debug text over the
                    // painted scene. Removed from here entirely; the same
                    // info now shows inside DrawGachaResultPopup instead (a
                    // small UI surface that only appears after actually
                    // tapping the machine), per the brief's own "Tapした後の
                    // 画面内、または小さな専用UIで表示してください".
                }

                GUI.color = prevRoom;
                DrawHomeSigns(roomInteractable, roomFadeAlpha, doorRect, characterRect, bedRect, bookRect, lastGachaMachineRect); // 2026-10-11: 各入口の名前の札
                DrawPortraitFacilityButtons(roomInteractable, roomFadeAlpha); // 縦画面だけ
            }

            // BEST (top-left) and MILE (top-right) - the room's only
            // persistent chrome besides the gear icon, both tucked into
            // corners so they never sit over the door/bed/book/desk.
            Rect titleBestRect = HomePortrait
                ? new Rect(SafeLeft() + 16f, PortraitHome().statsY, Mathf.Min(DistancePanelWidth(true), Screen.width - SafeLeft() - SafeRight() - 32f - 190f - 10f), 72f)
                : HudReal(VSafeLeft + UiMargin, VSafeTop + UiMargin, HudDistanceWidth() + 30f, 72f);
            // 2026-10-10(全体点検): 横画面は HUD と同じ倍率で描く(2400x1080 等で小さすぎた)。縦画面は今までどおり
            if (!HomePortrait) BeginHud();
            DrawStatPanel(HomePortrait ? titleBestRect : V(titleBestRect), "BEST", FormatDistanceExact(BestDisplayValue), HudGoldColor, ornate: true);
            DrawStatPanel(HomePortrait ? GetHomeMileRect() : V(GetHomeMileRect()), "MILE", TotalOwnedMile.ToString("N0"), HudGoldColor, ornate: true, mileCoin: true);
            if (!HomePortrait) EndHud();

            // 設定/マルチ/DEBUGのボタンは、背景・分離画像・演出・粒子より手前に描く(入力は上で先に判定済み)。
            // スコアリセットやBESTの設定(ガチャの確認)などの開発用操作は、開発版のDEBUGパネルへ移した。
            if (Event.current.type == EventType.Repaint) DrawHomeChrome();

            { int pl = PadNav.BeginLayer(4); DrawGachaResultPopup(); PadNav.EndLayer(pl); }
            DrawInsufficientMileToast();
            { int pl = PadNav.BeginLayer(4); DrawNewRunConfirm(); PadNav.EndLayer(pl); }

            DrawStartTransitionOverlay();
            return;
        }

        if (!IsGameOver)
        {
            // Boss Milestone Presentation pass - screen darken + WARNING
            // line/text, drawn before the transition overlay slot (the two
            // can't actually co-occur - a boss milestone only ever fires
            // while HasStarted && !IsGameOver, and ScreenTransitionManager
            // only ever plays outside that - but this keeps the layering
            // sane if that ever changes).
            if (BossMilestonePresentation.Instance != null) BossMilestonePresentation.Instance.DrawOverlay();
            // Boss Defeat Presentation pass - drawn in the same slot, right
            // after the Milestone overlay (drawn after, i.e. on top - the
            // two never actually overlap in practice, see
            // IsBossPresentationActive's comment). Being inside this same
            // "!IsGameOver" branch is what makes item 12's "Player死亡と同
            // 時に開始されない" hold for the reverse timing too - the instant
            // IsGameOver flips true, GameManager's OnGUI stops taking this
            // branch at all, so this stops rendering immediately even if
            // its coroutine is still finishing up in the background.
            if (BossDefeatPresentation.Instance != null) BossDefeatPresentation.Instance.DrawOverlay();
            DrawStartTransitionOverlay();
            return;
        }

        if (!QuietFinish && ResultRevealed) { NoteResultShown(); DrawResults(); }
        DrawStartTransitionOverlay();
    }

    // Drawn last (on top of everything else in OnGUI, including every
    // early-return branch above - title/mid-run/results) so it can mask
    // every screen change. Presentation pass - delegates to
    // ScreenTransitionManager's Gold Slash wipe when one exists in the
    // scene; the plain navy fade below (startTransitionOverlayAlpha, driven
    // by the old StartGameTransition coroutine) is kept only as a fallback
    // for a scene built before that manager existed.
    void DrawStartTransitionOverlay()
    {
        if (ScreenTransitionManager.Instance != null)
        {
            ScreenTransitionManager.Instance.DrawOverlay();
            return;
        }
        if (startTransitionOverlayAlpha <= 0.001f) return;
        Color prev = GUI.color;
        GUI.color = new Color(0.04f, 0.05f, 0.1f, startTransitionOverlayAlpha);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = prev;
    }

    // Full results panel shown once the run ends - distance/time (each
    // starred if it beat the persisted best), kill counts, total EXP
    // earned, and how many level-up choices were taken this run.
    // ===== RESULT(2026-10-22 画面側の完成度向上 第2段階: 正式化) =====
    // 「今回どうだったか」を一目で: ①距離 ②MILE ③カード ④大事な更新 ⑤細かい結果 ⑥ホームへ戻る の順で強さを付ける。
    //  ・成功/ゲームオーバーで骨格は同じ(中身だけ切り替え)。成功: 持ち帰った MILE / 失敗: 失った MILE と残るもの
    //  ・NEW BEST は「確定した成功」で BEST を超えた時だけ(IsNewBestDistance = LastCommit.committed && newBest)。失敗の距離は記録しない(補足を小さく)
    //  ・カードはラン中だけの強化(upgradeHistory。所持には入らない)→ 共通のカード面で数枚+残り件数、見出しで「持ち帰らない」と分かるように
    //  ・ホームへは「ホームへ戻る」ボタンだけ(以前は画面のどこをタップしても戻った → 情報の上の誤タップで戻らない)。パッド/キーの決定・戻るはそのまま
    //  ・距離と MILE は常に上(スクロールしない)。カード/更新/細かい結果は入らない時だけ中でスクロール。ボタンは常に下
    public Rect LastResultPanelRect { get; private set; } // お知らせ(トースト)を重ねないため(2026-10-10)
    public Rect LastResultHomeRect { get; private set; }  // ホームへ戻るボタン(タップの判定。ResultTapThisFrame)
    bool resultHomeKeyPressed; // キー/パッドの決定で「ホームへ戻る」が押された(次の Update で ResultTapThisFrame が受け取る)
    double resultPrevBest = -1; // このランの前の BEST(成功の確定の直前に覚える。更新の表示「前 → 今回」)
    readonly UiScroll resultScroll = new UiScroll();
    float ResultScale => UiScalePref.Menu(Mathf.Clamp(Mathf.Min(Screen.width, Screen.height) / 720f, 0.8f, 2.6f));

    void DrawResults()
    {
        float s = ResultScale;
        bool win = IsWin;
        // 画面全体を少し暗く(後ろの HUD/プレイ画面より結果を前に)
        UiKit.Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.45f));
        float margin = 16f * s;
        float safeL = SafeLeft() + margin, safeR = Screen.width - SafeRight() - margin, safeT = SafeTop() + margin, safeB = Screen.height - SafeBottom() - margin;
        float pw = Mathf.Min(safeR - safeL, 760f * s);
        // 中身の高さ(③〜⑤ と下のボタン)を先に測って、板の高さを中身に合わせる(空いた所を作らない。入らない時は ③〜⑤ がスクロール)
        var items = ResultUpdateLines(win);
        float cardsH = ResultAbilitiesHeight(pw - 68f * s, s);
        float updH = items.Count > 0 ? 34f * s + items.Count * 26f * s : 0f;
        float detH = 30f * s;
        var mrows = NetMatch.ResultLinesForScreen(); // 2026-11-05: マルチの順位(CO-OP/VERSUS RESULT)。シングルは空
        // 2026-11-25: 協力の RESULT は、確定したチーム距離の1行を一覧の先頭に(報酬/BEST/ランキングは今まで通り個人距離)
        double teamFinal = mrows.Count > 0 && NetMatch.Mode == MultiplayerGameMode.Coop ? TeamDistance.ResultTeamDistance : -1.0;
        // 位置は少し遅れて届くので、最前の人の最後の1m前後がチーム距離に入らないことがある → メンバーの個人距離の最大を下回らない(一覧は全員で同じ)
        if (teamFinal >= 0.0 && NetMatch.Instance != null) foreach (var rr in NetMatch.Instance.Results) if (rr.Distance > teamFinal) teamFinal = rr.Distance;
        int teamRows = teamFinal >= 0.0 ? 1 : 0;
        float rankH = mrows.Count > 0 ? 34f * s + (mrows.Count + teamRows) * 24f * s + 6f * s : 0f;
        float contentH = (rankH > 0 ? rankH + 10f * s : 0f) + (cardsH > 0 ? cardsH + 10f * s : 0f) + (updH > 0 ? updH + 10f * s : 0f) + detH;
        float monetH = DoubleOffered ? 92f * Mathf.Min(s, 1.4f) : 0f;
        float btnH = 60f * s;
        // 2026-10-28: 距離の下の一言(失敗の時は長い注意)は、折り返した高さの分だけ距離の枠を高くする(縦画面で2行が重なって切れていた)
        string sub;
        Color subC = UiTheme.TextSub;
        if (win) sub = Loc.T("BEST") + "  " + Mathf.FloorToInt((float)GetStageBest(activeRunStageId)).ToString("N0") + " m";
        else { sub = Loc.T("今回の距離は、正式な記録(BEST・累計距離・ステージ/キャラの解放)には残りません"); subC = new Color(1f, 0.78f, 0.6f); }
        var subSt = new GUIStyle(UiKit.Label(15f * s, TextAnchor.MiddleCenter, false, subC)) { wordWrap = true };
        float subH = Mathf.Max(32f * s, subSt.CalcHeight(new GUIContent(sub), pw - 68f * s - 20f * s));
        float distH = Mathf.Max(112f * s, 76f * s + subH + 6f * s);
        float needed = 24f * s + 44f * s + distH + 10f * s + (!win && versusPaid ? 124f : 96f) * s + 10f * s + contentH + 12f * s + (monetH > 0f ? monetH + 6f * s : 0f) + btnH + 22f * s;
        float ph = Mathf.Min(safeB - safeT, needed);
        Rect panel = new Rect((safeL + safeR - pw) * 0.5f, (safeT + safeB - ph) * 0.5f, pw, ph);
        OrnateUi.DrawPanel(panel, 0.95f);
        LastResultPanelRect = panel;
        float pad = 34f * s, x = panel.x + pad, w = pw - pad * 2f, y = panel.y + 24f * s;

        // 見出し(GAME CLEAR / FAILED)
        // 2026-10-23: 成功の見出しは「脱出成功！」(ESCAPED!)。訳が入るまでは前の GAME CLEAR(LocPendingReview 10059)
        // 2026-11-05: VERSUS の試合の完了は順位(#1 / 4)。脱落は負けではない(MILE を持ち帰る)
        bool vsDone = !win && versusPaid;
        LocGUI.Label(new Rect(panel.x, y, pw, 40f * s), win ? Loc.Reviewed(LocPendingReview.ResultEscaped, LocPendingReview.ResultEscapedOld) : vsDone ? (NetMatch.LocalVersusWin ? "WIN!  " : "VERSUS  ") + NetMatch.RankText(VersusRank, VersusPlayers) /* 2026-12-06: 残り1人の WIN・順位を「n位 / m人」で */ : "FAILED", UiKit.Label(30f * s, TextAnchor.MiddleCenter, true, win || vsDone ? UiTheme.GoldText : UiTheme.Danger));
        y += 44f * s;

        // ① 距離(いちばん大きく)
        Rect dist = new Rect(x, y, w, distH);
        ResultBlock(dist, false);
        LocGUI.Label(new Rect(dist.x + 14f * s, dist.y + 6f * s, dist.width * 0.5f, 22f * s), teamRows > 0 ? Loc.Reviewed(TeamDistance.LabelPersonal, "DISTANCE") : "DISTANCE", UiKit.Label(15f * s, TextAnchor.MiddleLeft, false, UiTheme.TextSub)); // 2026-11-25: 協力は「個人距離」
        string distText = Mathf.FloorToInt((float)ResultDistanceExact).ToString("N0") + " m"; // 2026-12-03 依頼G: VERSUS は順位表と同じ正式な距離
        LocGUI.Label(new Rect(dist.x, dist.y + 18f * s, dist.width, 60f * s), distText, UiKit.Label(50f * s, TextAnchor.MiddleCenter, true, UiTheme.Text));
        if (win && IsNewBestDistance)
        {
            // NEW BEST!: 金の札 + ごく軽い明滅(過剰にしない)
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f);
            string nb = ResultNewBestLabel;
            var nst = UiKit.Label(17f * s, TextAnchor.MiddleCenter, true, new Color(0.15f, 0.1f, 0.02f));
            float nw = Mathf.Min(dist.width * 0.4f, nst.CalcSize(new GUIContent(Loc.Auto(nb))).x + 24f * s);
            Rect nr = new Rect(dist.xMax - nw - 12f * s, dist.y + 10f * s, nw, 28f * s);
            UiKit.Fill(nr, new Color(UiTheme.GoldBright.r, UiTheme.GoldBright.g, UiTheme.GoldBright.b, pulse));
            LocGUI.Label(nr, nb, nst);
        }
        GUI.Label(new Rect(dist.x + 10f * s, dist.y + 76f * s, dist.width - 20f * s, subH), sub, subSt);
        y = dist.yMax + 10f * s;

        // ② MILE
        bool vsPay = !win && versusPaid; // 2026-11-05: VERSUS の試合の完了(脱落までの MILE + ボーナスを持ち帰った)
        Rect mile = new Rect(x, y, w, (vsPay ? 124f : 96f) * s);
        ResultBlock(mile, false);
        float coin = 40f * s;
        if (vsPay)
        {
            LocGUI.Label(new Rect(mile.x + 14f * s, mile.y + 6f * s, mile.width - 28f * s, 22f * s), Loc.Reviewed(LocPendingReview.ResultTakeHome, "TOTAL MILE"), UiKit.Label(15f * s, TextAnchor.MiddleLeft, false, UiTheme.TextSub));
            string amt = "+" + VersusTotalMile.ToString("N0");
            var ast = UiKit.Label(38f * s, TextAnchor.MiddleLeft, true, UiTheme.Mile);
            float aw = ast.CalcSize(new GUIContent(amt)).x;
            float bx = mile.center.x - (coin + 10f * s + aw) * 0.5f;
            DrawMileMedal(new Rect(bx, mile.y + 26f * s, coin, coin));
            GUI.Label(new Rect(bx + coin + 10f * s, mile.y + 22f * s, aw + 8f, 48f * s), amt, ast);
            var vst = UiKit.Label(14f * s, TextAnchor.MiddleCenter, false, UiTheme.TextSub);
            string l1 = $"#{VersusRank}/{VersusPlayers}   {Mathf.FloorToInt((float)ResultDistanceExact):N0} m   " + Loc.T(LocPendingReview.Pend(LocPendingReview.ResultBaseMile) ?? "MILE") + " " + VersusBaseMile.ToString("N0");
            string l2 = Loc.T(LocPendingReview.Pend(LocPendingReview.ResultRankBonus) ?? "RANK BONUS") + $" +{VersusRankBonusRate * 100f:0.#}% (+{VersusRankMile:N0})"
                + (VersusReaperMile > 0 || VersusReaperBonusRate > 0f ? $"   REAPER BONUS +{VersusReaperBonusRate * 100f:0.#}% (+{VersusReaperMile:N0})" : "")
                + "    " + Loc.F("所持MILE  {0}", TotalOwnedMile.ToString("N0"));
            LocGUI.Label(new Rect(mile.x + 10f * s, mile.y + 72f * s, mile.width - 20f * s, 22f * s), l1, vst);
            LocGUI.Label(new Rect(mile.x + 10f * s, mile.y + 96f * s, mile.width - 20f * s, 22f * s), l2, new GUIStyle(vst) { normal = { textColor = UiTheme.Mile } });
        }
        else if (win)
        {
            LocGUI.Label(new Rect(mile.x + 14f * s, mile.y + 6f * s, mile.width - 28f * s, 22f * s), Loc.Reviewed(LocPendingReview.ResultTakeHome, "TOTAL MILE"), UiKit.Label(15f * s, TextAnchor.MiddleLeft, false, UiTheme.TextSub));
            string amt = "+" + RunMile.ToString("N0");
            var ast = UiKit.Label(38f * s, TextAnchor.MiddleLeft, true, UiTheme.Mile);
            float aw = ast.CalcSize(new GUIContent(amt)).x;
            float bx = mile.center.x - (coin + 10f * s + aw) * 0.5f;
            DrawMileMedal(new Rect(bx, mile.y + 26f * s, coin, coin));
            GUI.Label(new Rect(bx + coin + 10f * s, mile.y + 22f * s, aw + 8f, 48f * s), amt, ast);
            // 内訳 + 帰還後の所持(1行)
            var parts = new System.Collections.Generic.List<string>();
            if (RunDistanceMile > 0) parts.Add(Loc.T("DISTANCE") + " +" + RunDistanceMile.ToString("N0"));
            if (RunEnemyMile > 0) parts.Add(Loc.T("ENEMIES DEFEATED") + " +" + RunEnemyMile.ToString("N0"));
            if (RunBossMile > 0) parts.Add(Loc.T("BOSSES DEFEATED") + " +" + RunBossMile.ToString("N0"));
            if (RunBonusMile + RunRingMile > 0) parts.Add(Loc.T("BONUS") + " +" + (RunBonusMile + RunRingMile).ToString("N0"));
            string line = string.Join(" / ", parts) + (parts.Count > 0 ? "    " : "") + Loc.F("所持MILE  {0}", TotalOwnedMile.ToString("N0"));
            LocGUI.Label(new Rect(mile.x + 10f * s, mile.y + 70f * s, mile.width - 20f * s, 22f * s), line, UiKit.Label(14f * s, TextAnchor.MiddleCenter, false, UiTheme.TextSub));
        }
        else
        {
            // 失ったもの(警告色は値の行だけ)/ 残るもの
            DrawMileMedal(new Rect(mile.x + 16f * s, mile.y + 12f * s, coin * 0.8f, coin * 0.8f));
            var lst = new GUIStyle(UiKit.Label(19f * s, TextAnchor.MiddleLeft, true, UiTheme.Danger)) { wordWrap = true };
            GUI.Label(new Rect(mile.x + 16f * s + coin * 0.8f + 10f * s, mile.y + 8f * s, mile.width - coin - 40f * s, 40f * s), Loc.F("失ったもの: このランのMILE {0}", RunMile.ToString("N0")), lst);
            var kst = new GUIStyle(UiKit.Label(15f * s, TextAnchor.UpperLeft, false, UiTheme.Success)) { wordWrap = true };
            GUI.Label(new Rect(mile.x + 16f * s, mile.y + 50f * s, mile.width - 32f * s, 44f * s), Loc.F("残るもの: これまでに確定した記録・カード・MILE(WALLET {0})", TotalOwnedMile.ToString("N0")), kst);
        }
        y = mile.yMax + 10f * s;

        // 下: ホームへ戻る(+ 成功時の MILE 2倍)。先に場所を決めて、③〜⑤はその上の残りに入れる
        float btnW = Mathf.Min(w, 380f * s);
        Rect home = new Rect(panel.center.x - btnW * 0.5f, panel.yMax - 22f * s - btnH, btnW, btnH);
        float bottom = home.y - 10f * s;
        Rect monetArea = new Rect(x, bottom - monetH, w, monetH);
        if (monetH > 0f) bottom = monetArea.y - 6f * s;

        // ③〜⑤: 入らない時だけスクロール
        Rect view = new Rect(x, y, w, Mathf.Max(30f * s, bottom - y));
        resultScroll.Begin(view, contentH, "result" + win);
        float cy = 0f;
        if (rankH > 0f)
        {
            Rect rb = new Rect(0f, cy, w, rankH);
            ResultBlock(rb, false);
            LocGUI.Label(new Rect(rb.x + 14f * s, rb.y + 6f * s, rb.width - 28f * s, 22f * s), NetMatch.Mode == MultiplayerGameMode.Versus ? "VERSUS RESULT" : "CO-OP RESULT", UiKit.Label(15f * s, TextAnchor.MiddleLeft, true, UiTheme.GoldText));
            if (teamRows > 0)
                LocGUI.Label(new Rect(rb.x + 18f * s, rb.y + 30f * s, rb.width - 36f * s, 24f * s), Loc.T(Loc.Reviewed(TeamDistance.LabelTeam, "DISTANCE")) + "   " + System.Math.Floor(teamFinal).ToString("N0") + " m" /* 大きな数字/一覧と同じ切り捨て */, UiKit.Label(15f * s, TextAnchor.MiddleLeft, true, UiTheme.Text));
            for (int i = 0; i < mrows.Count; i++)
                LocGUI.Label(new Rect(rb.x + 18f * s, rb.y + 30f * s + (i + teamRows) * 24f * s, rb.width - 36f * s, 24f * s), mrows[i].text, UiKit.Label(15f * s, TextAnchor.MiddleLeft, mrows[i].self, mrows[i].self ? UiTheme.GoldHover : UiTheme.Text));
            cy += rankH + 10f * s;
        }
        if (cardsH > 0f) { DrawResultCards(new Rect(0f, cy, w, cardsH), s); cy += cardsH + 10f * s; }
        if (updH > 0f)
        {
            Rect ub = new Rect(0f, cy, w, updH);
            ResultBlock(ub, true);
            LocGUI.Label(new Rect(ub.x + 14f * s, ub.y + 6f * s, ub.width - 28f * s, 22f * s), "NEW", UiKit.Label(15f * s, TextAnchor.MiddleLeft, true, UiTheme.GoldText));
            for (int i = 0; i < items.Count; i++)
                LocGUI.Label(new Rect(ub.x + 18f * s, ub.y + 30f * s + i * 26f * s, ub.width - 36f * s, 24f * s), items[i], UiKit.Label(17f * s, TextAnchor.MiddleLeft, true, UiTheme.GoldHover));
            cy += updH + 10f * s;
        }
        // ⑤ 細かい結果(1行、小さく)
        string det = Loc.T("TIME") + " " + FormatTime(RunTime) + "    " + Loc.T("ENEMIES / BOSSES") + " " + EnemyKillCount + " / " + BossKillCount
            + "    " + Loc.T("TOTAL EXP / UPGRADES") + " " + Mathf.FloorToInt(TotalExpEarned).ToString("N0") + " / " + UpgradeCount;
        LocGUI.Label(new Rect(0f, cy, w, detH), det, UiKit.Label(14f * s, TextAnchor.MiddleCenter, false, UiTheme.TextSub));
        resultScroll.End(view, contentH);

        if (monetH > 0f) DrawResultMonetization(monetArea);
        else resultDoubleRect = Rect.zero;

        // ⑥ ホームへ戻る(共通のボタン。結果を読む間の待ち時間が終わるまでは押せない見た目)
        bool retryAllowed = SecondsSinceGameOver >= retryDelayAfterGameOver;
        LastResultHomeRect = home;
        // 押した判定は Update の ResultTapThisFrame。2026-10-31: キー/パッドでボタンを選んで決定した時(PadNav の決定)も同じ道へ
        //  (以前はメニュー操作中の決定がボタンに使われて捨てられ、Enter でホームへ戻れなかった)
        if (UiKit.Button(home, Loc.T("ホームへ戻る"), 24f * s, true, true, retryAllowed) && !Input.GetMouseButton(0) && Input.touchCount == 0) resultHomeKeyPressed = true;
        if (!ResultShown && Event.current.type == EventType.Repaint) { ResultShown = true; DeathLog($"Result shown (reason={DeathReason}, timeScale={Time.timeScale:F2})"); }
    }

    string ResultNewBestLabel => Loc.Ready(LocPendingReview.ResultNewBest) ? LocPendingReview.ResultNewBest : Loc.T("NEW") + " " + Loc.T("BEST");

    // 結果の小さな板(強調 = 大事な更新: 金の縁を少し強く)
    static void ResultBlock(Rect r, bool emphasis)
    {
        UiKit.Fill(r, new Color(UiTheme.Navy.r, UiTheme.Navy.g, UiTheme.Navy.b, emphasis ? 0.95f : 0.8f));
        Color e = emphasis ? UiTheme.GoldBright : new Color(UiTheme.GoldEdge.r, UiTheme.GoldEdge.g, UiTheme.GoldEdge.b, 0.55f);
        float t = emphasis ? 2f : 1f;
        UiKit.Fill(new Rect(r.x, r.y, r.width, t), e); UiKit.Fill(new Rect(r.x, r.yMax - t, r.width, t), e);
        UiKit.Fill(new Rect(r.x, r.y, t, r.height), e); UiKit.Fill(new Rect(r.xMax - t, r.y, t, r.height), e);
    }

    // ④ 大事な更新(起きた時だけ): BEST の更新(前 → 今回)/ 新しいステージ / キャラ / 距離の解放(新しい敵など)
    System.Collections.Generic.List<string> ResultUpdateLines(bool win)
    {
        var list = new System.Collections.Generic.List<string>();
        if (win && IsNewBestDistance)
            list.Add(ResultNewBestLabel + "   " + (resultPrevBest > 0 ? Mathf.FloorToInt((float)resultPrevBest).ToString("N0") + " m → " : "") + Mathf.FloorToInt(MaxDistance).ToString("N0") + " m");
        if (LastCommit != null)
        {
            foreach (var id in LastCommit.unlockedStages) list.Add("NEW  " + Loc.Auto(UnlockRules.StageName(id)));
            foreach (var id in LastCommit.unlockedChars) list.Add("NEW  " + Loc.Auto(UnlockRules.CharName(id)));
            foreach (var n in LastCommit.unlockedOther) list.Add("NEW  " + Loc.Auto(n));
            if (win && !LastCommit.committed && !string.IsNullOrEmpty(LastCommit.skippedWhy) && Debug.isDebugBuild && !DebugRun.WritesBlocked)
                list.Add("DEV: 記録の対象外 (" + LastCommit.skippedWhy + ")");
        }
        return list;
    }

    // ③ このランで取得した能力(ラン中だけ。所持カードには入らない)。
    // 2026-11-26 依頼①: カードの絵を並べると「持ち帰って所持に入った」ように見えた → 能力名と Lv の一覧へ(表示だけ。能力・所持・報酬の処理は同じ)。
    //  中身は upgradeHistory(このランで取った能力の履歴)を重ねずに取った順、Lv はラン終了時の Lv(GetAbilityRunStack)。
    //  見出しはデータに合わせて「このランで取得した能力」、補足「所持カードには追加されません」。持ち帰る MILE(②)とは別の枠
    List<(CardDefinition card, int lv)> ResultAbilities()
    {
        var counts = new Dictionary<CardDefinition, int>();
        var order = new List<CardDefinition>();
        foreach (CardDefinition c in upgradeHistory) { if (c == null) continue; if (!counts.ContainsKey(c)) { counts[c] = 0; order.Add(c); } counts[c]++; }
        var list = new List<(CardDefinition, int)>(order.Count);
        foreach (var c in order) { int lv = GetAbilityRunStack(c.cardId); list.Add((c, lv > 0 ? lv : counts[c])); }
        return list;
    }
    static int ResultAbilityColumns(float w, float s) => w >= 520f * s ? 2 : 1;
    static Color RarityDot(CardDefinition c) => c != null ? UiTheme.Rarity(c.rarity) : UiTheme.TextSub;
    float ResultAbilitiesHeight(float w, float s)
    {
        int n = 0; var seen = new HashSet<CardDefinition>();
        foreach (CardDefinition c in upgradeHistory) if (c != null && seen.Add(c)) n++;
        if (n == 0) return 0f;
        int rows = Mathf.CeilToInt(n / (float)ResultAbilityColumns(w, s));
        return 30f * s + 22f * s + rows * 26f * s + 10f * s;
    }
    void DrawResultCards(Rect r, float s)
    {
        ResultBlock(r, false);
        float x0 = r.x + 14f * s, iw = r.width - 28f * s;
        bool ready = Loc.Ready(LocPendingReview.ResultAbilitiesTitle) && Loc.Ready(LocPendingReview.ResultAbilitiesNote);
        // 訳が入るまでは前の見出し(ラン中の強化(ラン中だけ・持ち帰りません))。補足は前の見出しに含まれているので出さない
        LocGUI.Label(new Rect(x0, r.y + 6f * s, iw, 24f * s), ready ? LocPendingReview.ResultAbilitiesTitle : LocPendingReview.ResultRunBuild, UiKit.Label(16f * s, TextAnchor.MiddleLeft, true, UiTheme.TextSub));
        float y = r.y + 30f * s;
        if (ready) LocGUI.Label(new Rect(x0, y, iw, 20f * s), LocPendingReview.ResultAbilitiesNote, UiKit.Label(13f * s, TextAnchor.MiddleLeft, false, UiTheme.TextSubBlue));
        y += 22f * s;
        var list = ResultAbilities();
        int cols = ResultAbilityColumns(r.width - 28f * s, s);
        float colW = (iw - (cols - 1) * 16f * s) / cols, rowH = 26f * s;
        var nameSt = new GUIStyle(UiKit.Label(16f * s, TextAnchor.MiddleLeft, false, UiTheme.Text)); // UiKit.Label は同じ物を使い回すので写しを使う
        var lvSt = new GUIStyle(UiKit.Label(16f * s, TextAnchor.MiddleRight, true, UiTheme.GoldText));
        for (int i = 0; i < list.Count; i++)
        {
            int col = i % cols, row = i / cols;
            Rect rr = new Rect(x0 + col * (colW + 16f * s), y + row * rowH, colW, rowH);
            // 行の区切り(薄い下線)
            UiKit.Fill(new Rect(rr.x, rr.yMax - 1f, rr.width, 1f), new Color(1f, 1f, 1f, 0.08f));
            string lv = "Lv." + list[i].lv;
            float lvW = 64f * s;
            // 名前の左に小さな印(レア度の色)。名前は LocGUI が訳す(元の名前を渡す)
            UiKit.Fill(new Rect(rr.x + 4f * s, rr.center.y - 3f * s, 6f * s, 6f * s), RarityDot(list[i].card));
            LocGUI.Label(new Rect(rr.x + 16f * s, rr.y, rr.width - lvW - 20f * s, rr.height), list[i].card.cardName, nameSt);
            GUI.Label(new Rect(rr.xMax - lvW, rr.y, lvW - 4f * s, rr.height), lv, lvSt);
        }
    }

    // Drifts a single cloud shape from fully off-screen left to fully
    // off-screen right at `speed` pixels/second, then loops - phaseOffset
    // staggers multiple layers so they don't all start at the same spot.
    void DrawScrollingCloud(Texture2D tex, float yFrac, float widthFrac, float speed, float phaseOffset, float alpha)
    {
        float cloudWidth = Screen.width * widthFrac;
        float cloudHeight = cloudWidth * (tex.height / (float)tex.width);
        float y = Screen.height * yFrac;
        float wrapWidth = Screen.width + cloudWidth;
        float x = ((Time.time * speed + phaseOffset) % wrapWidth) - cloudWidth;

        Color prev = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(new Rect(x, y, cloudWidth, cloudHeight), tex, ScaleMode.ScaleToFit);
        GUI.color = prev;
    }


    static string FormatTime(float seconds)
    {
        int total = Mathf.FloorToInt(seconds);
        return $"{total / 60:00}:{total % 60:00}";
    }

    // "23,034m" - the trailing unit rendered a size smaller via rich text
    // (the caller's GUIStyle must have richText=true - see DrawStatPanel).
    static string FormatDistance(float meters)
    {
        int m = Mathf.FloorToInt(meters);
        return $"{m:N0}<size={HudValueFontSize - 6}>m</size>";
    }

    // cm単位(小数2桁)のHUD表記: "1,234.56 m"。桁区切りはコンマ、小数点はドット(CultureInfo固定)。
    // 四捨五入ではなく切り捨て(まだ届いていないcmを先取りしない)。単位は少し小さく。
    static string FormatDistanceExact(double meters)
    {
        double v = System.Math.Floor(System.Math.Max(0.0, meters) * 100.0 + 1e-6) / 100.0;
        return v.ToString("N2", System.Globalization.CultureInfo.InvariantCulture) + $"<size={HudValueFontSize - 6}> m</size>";
    }

    // HUD左上パネルの幅: 最長想定("9,999,999.99 m")を実測した固定幅。数値が変わっても枠/文字位置が揺れない。
    float distancePanelWidthCache;
    float distancePanelWidthScreen = -1f;
    // HUD 用(設計の単位)。ホームの BEST(ornate)は今までどおり DistancePanelWidth(実際の画素)
    float hudDistW = -1f; float hudDistWScreen = -1f;
    float HudDistanceWidth()
    {
        float vw = VW;
        if (hudDistWScreen != vw)
        {
            var st = new GUIStyle(GUI.skin.label) { fontSize = HudValueFontSize, fontStyle = FontStyle.Bold, richText = true };
            float w = st.CalcSize(new GUIContent(FormatDistanceExact(9999999.99))).x;
            float roomForLeftPanels = vw * 0.5f - 190f - 14f - UiMargin;
            hudDistW = Mathf.Max(168f, Mathf.Min(w + 26f, roomForLeftPanels));
            hudDistWScreen = vw;
        }
        return hudDistW;
    }
    float DistancePanelWidth(bool ornate)
    {
        if (distancePanelWidthScreen != Screen.width)
        {
            var st = new GUIStyle(GUI.skin.label) { fontSize = HudValueFontSize, fontStyle = FontStyle.Bold, richText = true };
            float w = st.CalcSize(new GUIContent(FormatDistanceExact(9999999.99))).x;
            // 中央のLv/EXPパネル(画面中央-190から)に重ならない上限。狭い画面(縦画面の小さい解像度)では文字側を縮小して収める(DrawStatPanel)。
            float roomForLeftPanels = Screen.width * 0.5f - 190f - 14f - UiMargin;
            distancePanelWidthCache = Mathf.Max(168f, Mathf.Min(w + 26f, roomForLeftPanels));
            distancePanelWidthScreen = Screen.width;
        }
        return distancePanelWidthCache + (ornate ? 30f : 0f);
    }

    // 速度表示(km/h): ゲーム内メートル(=距離表示と同じ単位)/秒 × 3.6。走行速度(基本のAuto Run速度、カード効果・速度上昇込み)を参照し、
    // カメラ/背景のスクロール速度や攻撃の踏み込み・ノックバック・ジャンプ/落下・復帰時の位置補正は含めない。
    public const float KmhPerMps = 3.6f;
    public static float SpeedKmh(float metersPerSecond) => metersPerSecond * KmhPerMps;

    // Shared "small info panel" for BEST/DISTANCE: a small dim label on
    // top, a bigger bold value below, both left-aligned inside one navy+
    // gold panel - the label/value split every HUD panel here uses.
    // flashIntensity (0-1, Boss Milestone Presentation pass) - "Distance表
    // 示を一度だけ強調" (Scale 1.0->1.25->1.0, Color White->Gold->White).
    // Only the DISTANCE panel ever passes non-zero; every other caller's
    // default 0f leaves this identical to before.
    // mileCoin(2026-10-22): 値の左に MILE のコイン(合成/ガチャ/RESULT と同じ絵)
    void DrawStatPanel(Rect rect, string label, string valueText, Color valueColor, bool ornate = false, float flashIntensity = 0f, bool mileCoin = false)
    {
        if (ornate) OrnateUi.DrawPanel(rect, 0.85f);
        else UiBackdrop.Draw(rect, 0.85f);

        // The ornate frame's painted border (OrnateUi.FrameBorderPx, 26px)
        // is thicker than UiBackdrop's plain thin edge, so its inset needs
        // to clear more space or the label/value text sits under the
        // frame's corner art instead of the panel's dark interior.
        float pad = ornate ? 20f : 12f;
        float topPad = ornate ? 14f : 4f;

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
        labelStyle.fontSize = HudLabelFontSize;
        labelStyle.alignment = TextAnchor.UpperLeft;
        labelStyle.normal.textColor = HudLabelColor;
        LocGUI.Label(new Rect(rect.x + pad, rect.y + topPad, rect.width - pad * 2f, 18f), label, labelStyle);

        GUIStyle valueStyle = new GUIStyle(GUI.skin.label);
        valueStyle.fontSize = flashIntensity > 0f ? Mathf.RoundToInt(HudValueFontSize * Mathf.Lerp(1f, 1.25f, flashIntensity)) : HudValueFontSize;
        valueStyle.fontStyle = FontStyle.Bold;
        valueStyle.alignment = TextAnchor.UpperLeft;
        valueStyle.richText = true;
        // 枠に収まらないほど長い値/狭い画面では、文字サイズを縮めて欠けを防ぐ(桁が増えても枠は動かさない)。
        {
            float availW = rect.width - pad * 2f;
            Vector2 vs = valueStyle.CalcSize(new GUIContent(valueText));
            if (vs.x > availW && vs.x > 1f) valueStyle.fontSize = Mathf.Max(11, Mathf.FloorToInt(valueStyle.fontSize * availW / vs.x));
        }
        valueStyle.normal.textColor = flashIntensity > 0f ? Color.Lerp(valueColor, new Color(1f, 0.85f, 0.4f), flashIntensity) : valueColor;
        float coinW = 0f;
        if (mileCoin)
        {
            float isz = HudValueFontSize * 0.95f;
            float lineH = valueStyle.CalcHeight(new GUIContent("0"), 999f);
            DrawMileMedal(new Rect(rect.x + pad, rect.y + topPad + 16f + (lineH - isz) * 0.5f, isz, isz));
            coinW = isz + 8f;
        }
        LocGUI.Label(new Rect(rect.x + pad + coinW, rect.y + topPad + 16f, rect.width - pad * 2f - coinW, rect.height - topPad - 18f), valueText, valueStyle);
    }

    void DrawLevelAndExp()
    {
        Rect panelRect = V(GetLevelExpPanelRect());
        UiBackdrop.Draw(panelRect, 0.85f);

        GUIStyle lvStyle = new GUIStyle(GUI.skin.label);
        lvStyle.fontSize = HudValueFontSize;
        lvStyle.fontStyle = FontStyle.Bold;
        lvStyle.alignment = TextAnchor.MiddleLeft;
        lvStyle.normal.textColor = HudGoldColor;
        string lvText = $"Lv.{Level}";
        Rect lvRect = new Rect(panelRect.x + 14f, panelRect.y, 66f, panelRect.height);
        LocGUI.Label(lvRect, lvText, lvStyle);

        // Dark fill + thin gold frame (same UiBackdrop treatment as every
        // other panel) with a blue-cyan progress fill inset inside it.
        Rect barRect = new Rect(lvRect.xMax + 4f, panelRect.y + panelRect.height / 2f - 11f, panelRect.xMax - 14f - (lvRect.xMax + 4f), 22f);
        UiBackdrop.Draw(barRect, 0.7f);
        float frac = ExpToNext > 0f ? Mathf.Clamp01(Exp / ExpToNext) : 0f;
        if (frac > 0f)
        {
            // Level Up Presentation pass - "EXP Barを Blue/Cyan -> Gold寄
            // りに一瞬発光" (see FlashExpBar/expBarFlashTimer). Blends the
            // fill color from its normal blue-cyan toward gold and briefly
            // brightens, easing back to normal as the timer runs out - a
            // color-only cue, no shape/size change, so it can't be
            // mistaken for the bar's actual progress.
            float flash = expBarFlashDuration > 0f ? Mathf.Clamp01(expBarFlashTimer / expBarFlashDuration) : 0f;
            Color baseColor = new Color(0.35f, 0.75f, 1f);
            Color flashColor = new Color(1f, 0.85f, 0.4f);
            Color prev = GUI.color;
            GUI.color = Color.Lerp(baseColor, flashColor, flash);
            Rect fillRect = new Rect(barRect.x + 3f, barRect.y + 3f, (barRect.width - 6f) * frac, barRect.height - 6f);
            GUI.DrawTexture(fillRect, Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }

    // Polish - a brief flash-toward-white + slight shrink pulse on the
    // hearts row when a hit actually lands (see TryDamagePlayer), so
    // taking damage reads as more than just a heart silently changing
    // state. Purely cosmetic - HP/Lives math is entirely untouched.
    public float heartDamageFlashDuration = 0.3f;
    float heartDamageFlashTimer;

    // Level Up Presentation pass - "EXP Barを Blue/Cyan -> Gold寄りに一瞬発
    // 光". A public one-way trigger (not a subscription/event) so
    // RewardCardSequence can kick this off without reaching into any HUD
    // internals - same "GameManager exposes a dumb trigger, Presentation
    // calls it" pattern as everything else this HUD reads (BestDistance,
    // Lives, etc.), just in the other direction for once.
    public float expBarFlashDuration = 0.35f;
    float expBarFlashTimer;
    public void FlashExpBar() => expBarFlashTimer = expBarFlashDuration;

    // Boss Milestone Presentation pass - "Distance表示を一度だけ強調"
    // (Scale 1.0->1.25->1.0, Color White->Gold->White). Driven directly
    // (not a decaying timer like expBarFlashTimer above) since
    // BossMilestonePresentation authors the whole pop shape itself frame by
    // frame; DrawStatPanel just renders whatever value it's given.
    public float DistanceFlashIntensity;

    // Boss Milestone Presentation pass - "Player安全処理": unconditional
    // damage immunity (unlike InvincibleMode below, which falls
    // deliberately bypass via bypassInvincibleMode) while a boss milestone
    // presentation is playing, so an enemy/hole/projectile still active
    // during that brief window can't land an "unintended" hit. Always
    // restored by BossMilestonePresentation's own try/finally, so it can
    // never get stuck true.
    public bool PresentationDamageLock { get; private set; }
    public void SetPresentationDamageLock(bool locked) => PresentationDamageLock = locked;

    void DrawHeartsPanel()
    {
        Rect rect = V(GetHeartsPanelRect());
        HudBox(rect, 0.85f);

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
        labelStyle.fontSize = HudLabelFontSize;
        labelStyle.alignment = TextAnchor.UpperLeft;
        labelStyle.normal.textColor = HudLabelColor;
        LocGUI.Label(new Rect(rect.x + 12f, rect.y + 4f, rect.width - 16f, 18f), "HP", labelStyle);
        // 2026-10-02: HPは10倍スケール。数値(今/最大)を見出しの右に出す
        GUIStyle numStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.UpperRight };
        numStyle.normal.textColor = new Color(1f, 0.85f, 0.88f, 0.95f);
        // カードバランス v3: 封印したハート(HP犠牲)と Shield の数も出す
        var pcHud = PlayerController.Instance;
        string extra = (SealedHearts > 0 ? $"  封印{SealedHearts}個" : "") + (pcHud != null && (pcHud.ShieldCapacity > 0 || pcHud.ShieldCharges > 0 || pcHud.TempShieldCount > 0) ? $"  Shield {pcHud.ShieldCharges + pcHud.TempShieldCount}" : ""); // 2026-11-06: 一時シールドも足して出す
        // 2026-10-28: 最大HPが上限(ハート99個)に届いたら「MAX」を添える(これ以上 HP のカードを取っても増えないことが分かるように)
        string capMark = maxLives >= CardRules.MaxHeartsCap * CombatScale.HpPerHeart ? " MAX" : "";
        Rect numRect = new Rect(rect.x + 12f, rect.y + 4f, rect.width - 22f, 18f);
        numRect.width -= DrawBloodShieldBadge(numRect, numStyle); // 2026-11-06 BLOOD ARMOR の血の盾(深紅のしずく ×N。0 の時は出さない)
        LocGUI.Label(numRect, $"{Lives} / {maxLives}{capMark}{extra}", numStyle);

        float flash = heartDamageFlashDuration > 0f ? Mathf.Clamp01(heartDamageFlashTimer / heartDamageFlashDuration) : 0f;
        float pulse = 1f - flash * 0.08f;

        GUIStyle heartStyle = new GUIStyle(GUI.skin.label);
        heartStyle.fontSize = Mathf.RoundToInt(24f * pulse);
        heartStyle.alignment = TextAnchor.UpperLeft;
        heartStyle.normal.textColor = Color.Lerp(new Color(1f, 0.25f, 0.35f), Color.white, flash);

        // 枠の幅は固定(2026-10-01)。ハート1つ = HP 10(CombatScale.HpPerHeart)。
        //  ・HPがハート10個分以上 … 「♥ ×12」(ハートの数。端数は小数1桁)
        //  ・最大HPがハート10個分以下 … 今のHPを♥、減った分を♡。端数は♥を途中まで塗る
        //  ・最大HPが10個分を超えて、今のHPが10個分未満 … ♥だけ(♡まで並べるとはみ出すので出さない)
        int per = Mathf.Max(1, CombatScale.HpPerHeart);
        float heartsNow = Lives / (float)per;
        int slotsMax = Mathf.CeilToInt(maxLives / (float)per - 0.001f);
        Rect hr = new Rect(rect.x + 12f, rect.y + 20f, rect.width - 16f, rect.height - 22f);
        if (DrawHeartIcons(hr, heartStyle, flash, per, heartsNow, slotsMax)) return; // 2026-10-20: 正式なハートの絵(UiIcons)。無ければ下の文字の♥
        if (Lives >= 10 * per)
        {
            var hc = new GUIContent("♥ ×" + (Lives % per == 0 ? (Lives / per).ToString() : heartsNow.ToString("0.0")));
            LocGUI.Label(hr, hc, heartStyle);
            return;
        }
        int slots = slotsMax <= 10 ? slotsMax : Mathf.CeilToInt(heartsNow - 0.001f);
        if (slots <= 0) return;
        // 1つ分の幅(♥と空白)。入りきらない時は文字を小さくする(はみ出さない)
        float gap = heartStyle.fontSize * 0.25f;
        float glyphW = heartStyle.CalcSize(new GUIContent("♥")).x;
        float need = slots * glyphW + (slots - 1) * gap;
        if (need > hr.width)
        {
            heartStyle.fontSize = Mathf.Max(10, Mathf.FloorToInt(heartStyle.fontSize * hr.width / need));
            gap = heartStyle.fontSize * 0.25f;
            glyphW = heartStyle.CalcSize(new GUIContent("♥")).x;
        }
        float glyphH = heartStyle.CalcSize(new GUIContent("♥")).y;
        heartStyle.clipping = TextClipping.Overflow; // ♡は♥より幅が広い字形があるので、四角の外へはみ出しても切らない
        // v3: 封印したハートは、並びの右に暗い色で(入りきる時だけ)
        if (SealedHearts > 0 && slotsMax <= 10)
        {
            var sealStyle = new GUIStyle(heartStyle);
            sealStyle.normal.textColor = new Color(0.35f, 0.3f, 0.4f, 0.9f);
            for (int k = 0; k < SealedHearts; k++)
            {
                float gx = hr.x + (slots + k) * (glyphW + gap);
                if (gx + glyphW > hr.xMax + 2f) break;
                LocGUI.Label(new Rect(gx, hr.y, glyphW * 1.6f, glyphH), "♥", sealStyle);
            }
        }
        for (int i = 0; i < slots; i++)
        {
            Rect g = new Rect(hr.x + i * (glyphW + gap), hr.y, glyphW, glyphH);
            float fill = Mathf.Clamp01(heartsNow - i);
            if (fill >= 0.999f) { LocGUI.Label(g, "♥", heartStyle); continue; }
            LocGUI.Label(new Rect(g.x, g.y, g.width * 1.6f, g.height), "♡", heartStyle);
            if (fill > 0.001f)
            {
                // 端数: ♥を左から途中まで塗る
                GUI.BeginGroup(new Rect(g.x, g.y, g.width * fill, g.height));
                LocGUI.Label(new Rect(0f, 0f, g.width, g.height), "♥", heartStyle);
                GUI.EndGroup();
            }
        }
    }

    // HP のハートを絵で描く(2026-10-20、エステルさんと相談: 満タンと空は同じ輪郭の2枚。端数は満タンの絵を左から途中まで切り抜く。
    // 封印は空の絵を暗い紫にして斜めの帯を重ねる)。並べ方・はみ出しの決まりは文字の♥と同じ。絵が無ければ false
    bool DrawHeartIcons(Rect hr, GUIStyle heartStyle, float flash, int per, float heartsNow, int slotsMax)
    {
        Texture2D full = UiIcons.HeartFull, empty = UiIcons.HeartEmpty;
        if (full == null || empty == null) return false;
        Color keep = GUI.color;
        float size = heartStyle.fontSize; // 文字の♥と同じ大きさ(被弾で少し縮む)
        Color tint = Color.Lerp(Color.white, new Color(1f, 1f, 1f, 0.45f), flash); // 被弾: 文字の♥は白く光った → 絵は点滅(縮みは同じ)
        if (Lives >= 10 * per)
        {
            GUI.color = tint;
            UiIcons.Draw(new Rect(hr.x, hr.y + 2f, size, size), full);
            GUI.color = keep;
            string n = "×" + (Lives % per == 0 ? (Lives / per).ToString() : heartsNow.ToString("0.0"));
            LocGUI.Label(new Rect(hr.x + size + 4f, hr.y, hr.width - size - 4f, size + 4f), n, heartStyle);
            return true;
        }
        int slots = slotsMax <= 10 ? slotsMax : Mathf.CeilToInt(heartsNow - 0.001f);
        if (slots <= 0) return true;
        float gap = size * 0.18f;
        float need = slots * size + (slots - 1) * gap;
        if (need > hr.width) { size = Mathf.Max(10f, size * hr.width / need); gap = size * 0.18f; }
        float y = hr.y + 2f;
        if (SealedHearts > 0 && slotsMax <= 10)
        {
            for (int k = 0; k < SealedHearts; k++)
            {
                float gx = hr.x + (slots + k) * (size + gap);
                if (gx + size > hr.xMax + 2f) break;
                GUI.color = new Color(0.55f, 0.45f, 0.7f, 0.9f);
                UiIcons.Draw(new Rect(gx, y, size, size), empty);
                // 斜めの帯(封印)
                Matrix4x4 m = GUI.matrix;
                GUIUtility.RotateAroundPivot(-35f, new Vector2(gx + size * 0.5f, y + size * 0.5f));
                GUI.color = new Color(0.62f, 0.5f, 0.85f, 0.95f);
                GUI.DrawTexture(new Rect(gx - size * 0.05f, y + size * 0.42f, size * 1.1f, size * 0.16f), Texture2D.whiteTexture);
                GUI.matrix = m;
            }
        }
        for (int i = 0; i < slots; i++)
        {
            Rect g = new Rect(hr.x + i * (size + gap), y, size, size);
            float fill = Mathf.Clamp01(heartsNow - i);
            GUI.color = keep;
            if (fill < 0.999f) UiIcons.Draw(g, empty);
            if (fill > 0.001f)
            {
                GUI.color = tint;
                if (fill >= 0.999f) UiIcons.Draw(g, full);
                else
                {
                    // 端数: 満タンの絵を左から途中まで
                    GUI.BeginGroup(new Rect(g.x, g.y, g.width * fill, g.height));
                    UiIcons.Draw(new Rect(0f, 0f, g.width, g.height), full);
                    GUI.EndGroup();
                }
            }
        }
        GUI.color = keep;
        return true;
    }

    // Groups the run's upgrade history by type and draws each as its icon
    // with an "xN" count, left-aligned within the given area - shared by
    // the level-up choice screen and the results screen so the player can
    // see everything they've collected so far in both places. Icons are
    // shown in a plain square (unlike the tall 784x1168 cards on the choice
    // screen) with no backdrop box behind them - only the small count badge
    // gets one, so there's no visible frame around the icon art itself.
    void DrawUpgradeHistoryRow(Rect area)
    {
        var counts = new Dictionary<CardDefinition, int>();
        foreach (CardDefinition card in upgradeHistory)
        {
            counts.TryGetValue(card, out int c);
            counts[card] = c + 1;
        }
        if (counts.Count == 0) return;

        int distinctCount = counts.Count;
        float spacing = 10f;
        float iconSize = Mathf.Min(area.height, (area.width - spacing * (distinctCount - 1)) / distinctCount);
        float x = area.x;

        GUIStyle countStyle = new GUIStyle(GUI.skin.label);
        countStyle.fontSize = 13;
        countStyle.fontStyle = FontStyle.Bold;
        countStyle.alignment = TextAnchor.MiddleCenter;
        countStyle.normal.textColor = Color.white;

        foreach (CardDefinition card in CardDatabase.AllCards)
        {
            if (!counts.TryGetValue(card, out int count)) continue;

            Rect iconRect = new Rect(x, area.y, iconSize, iconSize);
            Texture2D icon = card.icon;
            if (icon != null) GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);
            else UiBackdrop.Draw(iconRect, 0.5f);

            string countText = "x" + count;
            Vector2 countSize = countStyle.CalcSize(new GUIContent(countText));
            Rect countRect = new Rect(iconRect.xMax - countSize.x - 2f, iconRect.yMax - countSize.y - 2f, countSize.x + 8f, countSize.y + 2f);
            UiBackdrop.Draw(countRect, 0.75f);
            LocGUI.Label(countRect, countText, countStyle);

            x += iconSize + spacing;
        }
    }

    // Public so DeckEditUI (and anything else that wants to show a card
    // without duplicating field lookups) can build the exact same
    // RewardCardData TriggerLevelUpChoice uses, straight from the asset.
    // Public so DeckEditUI's Deck-slot preview can build the same data
    // TriggerLevelUpChoice used to, straight from the asset. Card UI /
    // Rarity Frame pass, item 18 ("Deck -> Lv.3") - Deck itself stores only
    // a cardId (see GameManager.deckCards, unchanged - item 19 forbids
    // touching that), so LevelLine here is a pure display lookup of the
    // HIGHEST level this card happens to be owned at, not anything Deck
    // itself tracks; empty (hidden) if this card isn't owned at all (a
    // corrupted-deck fallback entry from CardDatabase.UnlockedCards, see
    // RunLevelUpChoice's own comment on that same fallback).
    public RewardCardData MakeCardData(CardDefinition card)
    {
        int highest = CardInventory.GetHighestLevel(card.cardId);
        bool max = highest >= CardInventory.MaxCardLevel;
        return new RewardCardData
        {
            CardId = card.cardId,
            Icon = card.icon,
            Title = card.cardName,
            Description = card.DisplayDescription,
            Rarity = card.rarity,
            LevelLine = highest > 0 ? $"Lv.{highest}" : "",
            Category = card.category,
            // カード長期育成(2026-10-04): Lv9 MAX のカードには★、AWAKENED は専用の光
            ShowMastery = max,
            MasteryStars = max ? CardMastery.MasteryLevel(card.cardId) : 0,
            Awakened = max && CardMastery.IsAwakened(card.cardId)
        };
    }

    // Bugfix 2026-09-05, item 3 / Card UI / Rarity Frame pass, item 3 -
    // "同名カードが複数候補に出た場合、現在何Lv相当か/選んだら何Lvになる
    // か分からない". Used ONLY by the Level Up/Boss Reward 3-card choice
    // (RunLevelUpChoice/RunBossRewardChoice) - MakeCardData itself is left
    // untouched since it's also used by the Deck Edit screen's plain
    // deck-slot preview outside of any Run, where a "current Run stack"
    // number wouldn't mean anything.
    RewardCardData MakeChoiceCardData(CardDefinition card)
    {
        if (card != null && FinalEvolution.IsChoiceId(card.cardId)) return FinalEvolution.ChoiceCardData(FinalEvolution.AbilityOfChoice(card.cardId));
        int currentStack = GetCurrentRunStack(card.cardId);
        // カードVisual最終調整依頼(2026-09-18), item1 - 候補として表示
        // されているだけの段階では「NEW」を出さない(実際に選んで初めて
        // 取得した時だけがNEW - CardInventory.AddCard/MakeOwnedCardData
        // 参照)。以前はここで"NEW  Lv.1"と表示しており、「候補に出た＝
        // NEW」という誤った意味になっていた。
        int mainStacks = 1;
        foreach (var a in AbilitiesOf(card.cardId)) { mainStacks = a.stacks; break; }
        int nextStack = Mathf.Min(MaxRunCardLevel, currentStack + mainStacks); // 2026-10-03: 主能力のLv(9で止まる)
        string stackLabel = (currentStack > 0 ? $"Lv.{currentStack} -> Lv.{nextStack}" : $"Lv.{nextStack}") + (nextStack >= MaxRunCardLevel ? " MAX" : "");
        // 合成カード: 取得すると主能力と全サブ能力が各強化量ぶん適用される(説明文に全能力)。
        CardVariant variant = CardVariant.IsVariantKey(card.cardId) ? CardVariant.Parse(card.cardId) : null;
        if (variant != null) stackLabel = $"合成Lv.{variant.level}  能力{variant.AbilityCount}種";
        return new RewardCardData
        {
            CardId = card.cardId,
            Icon = card.icon,
            Title = card.cardName,
            // 2026-12-05 世界共有カード: マルチでは「敵の強化は全員の合算・報酬は倒した人へ」の 1 行を足す(訳は行ごと)
            Description = card.DisplayDescription + (MapCardRules.Multiplayer && WorldCards.IsWorldCard(card.cardId) ? "\n" + LocWorld.W(LocWorld.MpCardNote, "Multiplayer: every player's world-card Lv adds up to power up enemies. Rewards go to whoever defeats them (shared in CO-OP).") : ""),
            Rarity = card.rarity,
            LevelLine = stackLabel,
            Category = card.category,
            // レベルアップ選択UI改修(2026-09-11) - 横長3択UI右端の「主要な
            // 強化数値」。CardEffectFormat参照。
            ValueLine = variant != null ? "" : CardEffectFormat.FormatPrimaryValue(card) // 2026-10-13: 合成カードは説明文の各能力の行に Lv ぶんの実際の値を出す(1つ目の効果だけの値は誤解を招いた)
        };
    }

    // Character Card equip (Lv.N = N stacks, see ApplyCharacterCardEffects)
    // plus how many times this cardId already appears in upgradeHistory
    // (each entry = exactly one ApplyCardEffects call, see
    // ApplyUpgradeByCardId) - the same two sources RunCheckpoint's Build-
    // reconstruction replay already treats as the complete stack count for
    // a card this Run, just read back out instead of replayed.
    // RUN BUILD HUD用の読み取り専用アクセサ(2026-09-29)。カードの状態/ロジック/保存は変えない。
    // 並び順 = このRunで初めて持った順(Run開始時のCharacter Card → Level Up/Boss Rewardで取った順)。
    public void CollectRunCardIds(List<string> into)
    {
        into.Clear();
        for (int i = 0; i < CharacterCardSlotCount; i++)
        {
            string id = characterCardIds[i];
            if (!string.IsNullOrEmpty(id) && !into.Contains(id) && CardDatabase.FindById(id) != null) into.Add(id);
        }
        foreach (CardDefinition c in upgradeHistory)
            if (c != null && !into.Contains(c.cardId)) into.Add(c.cardId);
    }

    // 現在Lv = Level Up選択画面の「Lv.N -> Lv.N+1」と同じ数え方(Character CardのLv + このRunで取った回数)。
    public int GetRunCardLevel(string cardId) => GetCurrentRunStack(cardId);

    // RUN BUILD HUD(2026-10-01): キャラに最初から付いているカードか / このランのLevel Up等で取った回数
    public bool IsRunCharacterCard(string cardId)
    {
        for (int i = 0; i < CharacterCardSlotCount; i++) if (characterCardIds[i] == cardId) return true;
        return false;
    }
    public int GetRunPickCount(string cardId)
    {
        int n = 0;
        foreach (CardDefinition c in upgradeHistory) if (c != null && c.cardId == cardId) n++;
        return n;
    }

    // ===== カードLvの上限(2026-10-02) =====
    // Run中のカードLv = キャラカード枠のLv + 取得したLv。通常カードは1回の取得で+1、合成カードは1回で合成Lvぶん
    // (合成Lv.3なら1回で+3。中身も能力×強化量で約3回分なので、どのカードもLv9=約9回分が上限になる)。
    // Lv9に届いたカードは候補に出さず、届いた後に何かの経路で選ばれても効果を重ねない。
    // 将来の最終強化(Final Evolution)はLv9の「次」に別の仕組みとして出す予定(恒久的なLv10にはしない)。
    public const int MaxRunCardLevel = CardVariant.MaxLevel; // 9
    public static int PickLevelOf(CardDefinition c)
    {
        if (c == null || !CardVariant.IsVariantKey(c.cardId)) return 1;
        CardVariant v = CardVariant.Parse(c.cardId);
        return v != null ? Mathf.Clamp(v.level, 1, MaxRunCardLevel) : 1;
    }
    // 2026-10-03: 主能力のLvがまだ9未満なら候補に出せる(合成カードは能力ごとに空きの分だけ効く。GameManager.CardCap.cs)
    public bool CanStillPick(CardDefinition c) => c != null && GetCurrentRunStack(c.cardId) < MaxRunCardLevel && SacrificeAllowsNextLevel(c.cardId) && UltimateArt.Offerable(c) && MapCardRules.Offerable(c); // 2026-11-06: マルチで成り立たないマップ専用カード
    public int MaxedCardSkips { get; private set; } // Lv9のカードが選ばれて効果を重ねなかった回数(確認用)

    // カードのラン中Lv = そのカードの主能力を、このランで(キャラカード枠/取得/合成のどの表記からでも)何回分適用したか。
    // 以前はカードIDの文字列ごとに数えていて、同じ能力を別表記で重ねると9を超えられた。
    public int GetCurrentRunStack(string cardId) => GetAbilityRunStack(MainAbilityOf(cardId));

    // Reward/Card Ownership/Gacha/Fusion System Ver.1 - same card data, for
    // the Card Edit screen's owned-cards grid, Character Card slots, and
    // CardFusionUI's owned-cards list. Card Level Ver.1, item 8 - Lv is
    // always shown now (even Lv.1, not just once above 1), with an explicit
    // "MAX" tag at CardInventory.MaxCardLevel. Card UI / Rarity Frame pass,
    // item 5/18 - `equipped` distinguishes Collection ("Lv.3 x2", no badge)
    // from Character Card ("Lv.3" - no x-count, since a slot only ever
    // holds one equipped copy - plus the EQUIPPED badge).
    public RewardCardData MakeOwnedCardData(CardDefinition card, int level, int count, bool equipped = false)
    {
        string levelLabel = level >= CardInventory.MaxCardLevel ? $"Lv.{level} MAX" : $"Lv.{level}";
        // Card UI改修(2026-09-08) - 所持枚数はもうLevelLine文字列へ埋め込
        // まず、RewardCardData.Count(タイトル帯右端固定表示)へ分離した。
        // equipped(Character Card装備中)はスロットに1枚しか入らない概念
        // なのでCountは常に0(非表示)のまま。
        return new RewardCardData
        {
            CardId = card.cardId,
            Icon = card.icon,
            Title = card.cardName,
            Description = card.DisplayDescription,
            Rarity = card.rarity,
            LevelLine = levelLabel,
            Count = equipped ? 0 : count,
            ShowEquippedBadge = equipped,
            Category = card.category,
            // カードVisual最終調整依頼(2026-09-18), item1 - Collection/
            // Character Cardスロットで「実際に新規取得済みだが未確認」の
            // カードにだけNEWを出す。EQUIPPED状態の方が情報として優先度が
            // 高いため、RewardCardUI側でEQUIPPEDと同時にはならないよう
            // 一本化して扱う(両方trueでもEQUIPPED表示が勝つ)。
            ShowNewBadge = !equipped && CardInventory.IsNewUnconfirmed(card.cardId),
            // カード長期育成(2026-10-04): Lv9 MAX の束には Mastery の★、AWAKENED は専用の光/表記(通常の性能は変わらない)
            ShowMastery = level >= CardInventory.MaxCardLevel,
            MasteryStars = level >= CardInventory.MaxCardLevel ? CardMastery.MasteryLevel(card.cardId) : 0,
            Awakened = level >= CardInventory.MaxCardLevel && CardMastery.IsAwakened(card.cardId)
        };
    }

    // 2026-09-27: 位置を受け取り、描いた下端のYを返す(DEBUG TOOLSを開いた時だけ出す)。
    float DrawDebugSpeedReadout(float x, float y)
    {
        bool autoRun = PlayerController.Instance != null && PlayerController.Instance.autoRunEnabled;
        // 通常のSPEED表示と同じ換算(m/s×3.6=km/h)。括弧内は実測(dx/dt)のm/s。
        float shownKmh = PlayerController.Instance != null ? SpeedKmh(PlayerController.Instance.CurrentAutoRunSpeed) : 0f;
        string text = $"P-speed {shownKmh:F1} km/h (measured {measuredPlayerSpeed:F2} m/s)   AutoRun {(autoRun ? "ON" : "OFF")}";

        if (debugDragon != null && PlayerController.Instance != null)
        {
            float gap = debugDragon.transform.position.x - PlayerController.Instance.transform.position.x;
            text += $"\nD-speed {measuredDragonSpeed:F2}   Gap {gap:F2}";
        }
        else
        {
            text += "\n(no dragon)";
        }

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 12;
        style.alignment = TextAnchor.UpperLeft;
        style.normal.textColor = Color.yellow;

        Vector2 size = style.CalcSize(new GUIContent(text));
        Rect rect = new Rect(x, y, size.x + 10f, size.y + 6f);
        UiBackdrop.Draw(rect, 0.55f);
        LocGUI.Label(rect, text, style);
        return rect.yMax;
    }

    // Distance Level Design Ver.1, item 10/11 - Development Build / Editor
    // only (Debug.isDebugBuild is false in a Release build - the actual
    // hard gate; DebugMode is this project's existing on/off toggle for
    // debug displays in general, so this only shows when BOTH are true,
    // same pattern as DrawDebugSpeedReadout). Jumping sets MaxDistance
    // directly and teleports the player's own X (distance == player.x in
    // this project - see PlayerController.Update's ReportDistance call) -
    // deliberately NOT routed through ReportDistance/GainExp, which would
    // otherwise award a huge EXP lump sum and cascade into dozens of Level
    // Up screens for a single warp.
    // デバッグ列の配置(2026-09-27 改修) - 以前は左上のBEST/DISTANCE/SPEEDのHUDに重なっていた。
    // SPEEDパネルの下から始め、常に出すのは自動スローの確認に使う「SPD」「SLOW」の2行と
    // 「DEBUG TOOLS」の開閉ボタンだけ。距離ワープ/MILE/CARD/状態表示は開いた時だけ出す
    // (プレイ画面を広く見渡せるように)。
    static bool debugToolsOpen;

    void DrawDistanceWarpDebugUI()
    {
        float bw = 62f, bh = 26f, gap = 4f;
        float x0 = SafeLeft() + UiMargin;
        float y = HudLeftColumnBottom + HudPanelGap + 4f;

        // ---- SPD(走行速度のデバッグ倍率)----
        float scale = PlayerController.DebugSpeedScale;
        (string label, System.Action action)[] speedButtons =
        {
            ("SPD -", () => PlayerController.DebugSpeedScale = StepDebugSpeed(scale, -1)),
            ("SPD +", () => PlayerController.DebugSpeedScale = StepDebugSpeed(scale, +1)),
            ("SPD x1", () => PlayerController.DebugSpeedScale = 1f),
        };
        for (int i = 0; i < speedButtons.Length; i++)
        {
            Rect r = new Rect(x0 + i * (bw + gap), y, bw, bh);
            if (DrawStyledButton(r, speedButtons[i].label, 11f, primary: i == 2 && Mathf.Abs(scale - 1f) > 0.001f))
            {
                speedButtons[i].action();
            }
        }
        float kmh = PlayerController.Instance != null ? SpeedKmh(PlayerController.Instance.CurrentAutoRunSpeed) : 0f;
        string speedText = $"x{PlayerController.DebugSpeedScale:0.##} ({kmh:F0}km/h)";
        GUIStyle speedStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
        speedStyle.normal.textColor = Mathf.Abs(PlayerController.DebugSpeedScale - 1f) > 0.001f ? new Color(1f, 0.85f, 0.3f) : new Color(0.6f, 1f, 0.7f);
        Rect speedRect = new Rect(x0 + speedButtons.Length * (bw + gap), y, speedStyle.CalcSize(new GUIContent(speedText)).x + 14f, bh);
        UiBackdrop.Draw(speedRect, 0.55f);
        LocGUI.Label(new Rect(speedRect.x + 6f, speedRect.y, speedRect.width - 6f, speedRect.height), speedText, speedStyle);
        y += bh + gap;

        // ---- RUN(速度だけのデバッグ倍率、2026-09-29)----
        // SPD+は「距離の伸び/配置の間隔」も一緒に変わる(SpeedRatioに含まれる)。RUNは走る速さだけを変え、
        // 敵/障害物の配置間隔・出現頻度・経験値は通常速度のまま(補助の発動/解除や、同じ配置での比較の確認用)。
        float runOnly = PlayerController.DebugRunOnlyScale;
        (string label, System.Action action)[] runButtons =
        {
            ("RUN -", () => PlayerController.DebugRunOnlyScale = StepDebugSpeed(runOnly, -1)),
            ("RUN +", () => PlayerController.DebugRunOnlyScale = StepDebugSpeed(runOnly, +1)),
            ("RUN x1", () => PlayerController.DebugRunOnlyScale = 1f),
        };
        for (int i = 0; i < runButtons.Length; i++)
        {
            Rect r = new Rect(x0 + i * (bw + gap), y, bw, bh);
            if (DrawStyledButton(r, runButtons[i].label, 11f, primary: i == 2 && Mathf.Abs(runOnly - 1f) > 0.001f)) runButtons[i].action();
        }
        string runText = $"速度のみ x{PlayerController.DebugRunOnlyScale:0.##}(配置間隔は変えない)";
        Rect runRect = new Rect(x0 + runButtons.Length * (bw + gap), y, speedStyle.CalcSize(new GUIContent(runText)).x + 14f, bh);
        UiBackdrop.Draw(runRect, 0.55f);
        GUIStyle runStyle = new GUIStyle(speedStyle);
        runStyle.normal.textColor = Mathf.Abs(PlayerController.DebugRunOnlyScale - 1f) > 0.001f ? new Color(1f, 0.85f, 0.3f) : new Color(0.6f, 1f, 0.7f);
        LocGUI.Label(new Rect(runRect.x + 6f, runRect.y, runRect.width - 6f, runRect.height), runText, runStyle);
        y += bh + gap;

        // ---- ASSIST(高速時の自動操作補助、2026-09-28)----
        // ON/OFFは端末ごと(マルチでも自分のキャラにだけ効く)。小さな1〜2行: 状態・判定速度・直近の自動行動と理由・
        // 行動できなかった主な理由。停止/カード選択/ポーズの時間制御には関与しない。
        HighSpeedAssist assist = HighSpeedAssist.Instance;
        if (assist != null)
        {
            Rect toggleRect = new Rect(x0, y, bw * 1.6f, bh);
            if (DrawStyledButton(toggleRect, assist.assistEnabled ? "ASSIST ON" : "ASSIST OFF", 11f, primary: assist.assistEnabled))
            {
                assist.SetEnabled(!assist.assistEnabled);
            }
            float now = Time.time;
            string last = !string.IsNullOrEmpty(assist.LastAction) && now - assist.LastActionTime < 3f ? $" 直近:{assist.LastAction}({assist.LastActionReason})" : "";
            string fail = !string.IsNullOrEmpty(assist.LastFailure) && now - assist.LastFailureTime < 4f ? $"\n不可:{assist.LastFailure}" : "";
            if (!string.IsNullOrEmpty(assist.LastBreakWhy)) fail += $"\n障害物:{assist.LastBreakWhy} 壊す{assist.ObstacleBreakPlans}/跳ぶ{assist.ObstacleJumpPlans}/無理{assist.ObstacleNoPlan}";
            string assistText = $"{assist.StatusText()} 判定{assist.JudgedKmh:F0}km/h(ON≧{assist.engageKmh:F0}/OFF<{assist.releaseKmh:F0}){last}{fail}";
            GUIStyle assistStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
            assistStyle.normal.textColor = assist.CurrentStatus == HighSpeedAssist.Status.Active ? new Color(0.55f, 0.9f, 1f)
                : assist.CurrentStatus == HighSpeedAssist.Status.ManualPriority ? new Color(1f, 0.85f, 0.4f) : new Color(0.6f, 1f, 0.7f);
            Vector2 sz = assistStyle.CalcSize(new GUIContent(assistText));
            Rect assistRect = new Rect(toggleRect.xMax + gap, y, sz.x + 14f, Mathf.Max(bh, sz.y + 4f));
            UiBackdrop.Draw(assistRect, 0.55f);
            LocGUI.Label(new Rect(assistRect.x + 6f, assistRect.y, assistRect.width - 6f, assistRect.height), assistText, assistStyle);
            y += Mathf.Max(bh, assistRect.height) + gap;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // ---- CARD TEST(カード能力調整用のテストパネル、2026-10-01)----
        CardBalanceTest cardTest = CardBalanceTest.Instance;
        if (cardTest != null)
        {
            if (DrawStyledButton(new Rect(x0, y, bw * 1.9f, bh - 4f), cardTest.IsOpen ? "CARD TEST ▲" : (cardTest.AnyActive ? "CARD TEST ●" : "CARD TEST ▼"), 10f, primary: cardTest.IsOpen || cardTest.AnyActive))
            {
                cardTest.Toggle();
            }
            y += bh;
        }
#endif

        // ---- DEBUG TOOLS(開いた時だけ: 状態表示/距離ワープ/MILE/CARD)----
        if (DrawStyledButton(new Rect(x0, y, bw * 1.9f, bh - 4f), debugToolsOpen ? "DEBUG TOOLS ▲" : "DEBUG TOOLS ▼", 10f, primary: debugToolsOpen))
        {
            debugToolsOpen = !debugToolsOpen;
        }
        y += bh;
        if (!debugToolsOpen) return;

        string statusText = $"Distance: {Mathf.FloorToInt(MaxDistance)}"
            + (DistanceTierManager.Instance != null ? $"   EnemyHP: {DistanceTierManager.Instance.CurrentEnemyHp}   Tier: {(DistanceTierManager.Instance.CurrentTier != null ? DistanceTierManager.Instance.CurrentTier.tierName : "-")}" : "")
            + (WorldTimeCycle.Instance != null ? $"\nTime: {WorldTimeCycle.Instance.CurrentTimeName}" : "")
            + (BossManager.Instance != null ? $"   BossPhase: {(BossManager.Instance.IsBossPhase ? "ON" : "off")}   NextBoss: {Mathf.FloorToInt(BossManager.Instance.NextBossDistance)}" : "")
            // Reward/Card Ownership/Gacha/Fusion System Ver.1, item 16.
            + $"\nMILE: {TotalOwnedMile}   OwnedCardStacks: {CardInventory.Stacks.Count}";
        GUIStyle statusStyle = new GUIStyle(GUI.skin.label);
        statusStyle.fontSize = 12;
        statusStyle.alignment = TextAnchor.UpperLeft;
        statusStyle.normal.textColor = new Color(0.6f, 1f, 0.7f);
        Vector2 statusSize = statusStyle.CalcSize(new GUIContent(statusText));
        Rect statusRect = new Rect(x0, y, statusSize.x + 10f, statusSize.y + 6f);
        UiBackdrop.Draw(statusRect, 0.55f);
        LocGUI.Label(statusRect, statusText, statusStyle);
        y = statusRect.yMax + gap;
        y = DrawDebugSpeedReadout(x0, y) + gap;

        float[] stops = DistanceTierManager.DebugWarpStops;
        for (int i = 0; i < stops.Length; i++)
        {
            Rect r = new Rect(x0 + i * (bw + gap), y, bw, bh);
            string label = stops[i] >= 1000f ? $"{stops[i] / 1000f:0.#}K" : $"{stops[i]:0}";
            if (DrawStyledButton(r, label, 12f, primary: false))
            {
                DebugWarpToDistance(stops[i]);
            }
        }
        y += bh + gap;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        y = DrawSceneryDebugRow(x0, y, bw, bh, gap);
#endif

        // Reward/Card Ownership/Gacha/Fusion System Ver.1, item 16 - Dev
        // Build-only debug tools for repeatedly testing MILE/Gacha/Fusion/
        // Convert without needing to actually grind runs.
        (string label, System.Action action)[] mileButtons =
        {
            ("MILE +500", () => AddMile(500)),
            ("MILE +5000", () => AddMile(5000)),
            ("MILE RESET", () => { TotalOwnedMile = 0; SaveMile(); }),
            ("CARD +1 ALL", () => CardInventory.DebugAddOneOfEvery()),
            ("CARD RESET", () => CardInventory.ResetAll()),
        };
        for (int i = 0; i < mileButtons.Length; i++)
        {
            Rect r = new Rect(x0 + i * (bw + gap), y, bw, bh);
            if (DrawStyledButton(r, mileButtons[i].label, 10f, primary: false))
            {
                mileButtons[i].action();
            }
        }
    }
    static readonly float[] DebugSpeedSteps = { 0.25f, 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f, 2.5f, 3f, 4f, 5f, 6f, 8f };

    static float StepDebugSpeed(float current, int dir)
    {
        int nearest = 0;
        for (int i = 1; i < DebugSpeedSteps.Length; i++)
        {
            if (Mathf.Abs(DebugSpeedSteps[i] - current) < Mathf.Abs(DebugSpeedSteps[nearest] - current)) nearest = i;
        }
        return DebugSpeedSteps[Mathf.Clamp(nearest + dir, 0, DebugSpeedSteps.Length - 1)];
    }

    // Directly sets/persists BestDistance (same PlayerPrefs key a real new
    // best writes to) rather than routing through ReportDistance/GainExp -
    // a pure debug shortcut, not a simulated run, so it doesn't touch MaxDistance,
    // EXP, or anything else a real run would.
    public void DebugSetBestDistance(float value)
    {
        if (!DevGate.On) return; // Release Build safety net, same pattern as DebugWarpToDistance
        BestDistance = value;
        SaveStore.SetFloat(BestDistanceKey, BestDistance);
        SaveStore.Save();
        Debug.Log($"[Debug] BestDistance set to {value}m -> Gacha Stage {CurrentGachaStage} ({GachaStage.StageNames[CurrentGachaStage - 1]})");
    }

    void DebugLogGachaPool()
    {
        List<CardDefinition> pool = BuildGachaPool();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"[Debug] Gacha Pool @ BEST {Mathf.FloorToInt(BestDistance)}m, Stage {CurrentGachaStage}: {pool.Count} cards");
        foreach (CardDefinition card in pool)
        {
            sb.AppendLine($"  {card.cardId}  {card.cardName}  {card.RarityStars}  gachaStage={card.gachaStage}  unlockDistance={card.unlockDistance}m");
        }
        Debug.Log(sb.ToString());
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 距離で進む背景(SceneryCycle)の確認用(2026-10-01)。プレビューは背景だけを切り替える(ゲームの距離は変えない)。
    //  背景◀/▶ … 景色×時間帯を1区間ずつ / 移行 … 次の区間への移り変わりの途中(25→50→75%) / 通常 … プレビュー解除
    //  境目へ … 次の移り変わりが始まる300m手前へ実際に距離ワープ
    int sceneryPreviewSeg = -1;
    float sceneryPreviewBlend;
    float DrawSceneryDebugRow(float x0, float y, float bw, float bh, float gap)
    {
        if (!SceneryCycle.Active) return y;
        int n = SceneryCycle.SegmentCount;
        string label = $"背景: {SceneryCycle.CurrentName}" + (SceneryCycle.DebugPreviewDistance.HasValue ? " [プレビュー]" : "")
            + $"  読込{SceneryCycle.LoadedCount}枚 {SceneryCycle.LoadedTextureBytes / 1024f / 1024f:F1}MB";
        GUIStyle st = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
        st.normal.textColor = new Color(0.75f, 0.9f, 1f);
        Vector2 sz = st.CalcSize(new GUIContent(label));
        Rect lr = new Rect(x0, y, sz.x + 10f, sz.y + 4f);
        UiBackdrop.Draw(lr, 0.55f);
        LocGUI.Label(lr, label, st);
        y = lr.yMax + gap;
        string[] names = { "背景◀", "背景▶", "移行", "通常", "境目へ" };
        for (int i = 0; i < names.Length; i++)
        {
            Rect r = new Rect(x0 + i * (bw + gap), y, bw, bh);
            if (!DrawStyledButton(r, names[i], 11f, primary: false)) continue;
            if (i <= 1)
            {
                if (sceneryPreviewSeg < 0) sceneryPreviewSeg = Mathf.Max(0, SceneryCycle.CurrentSegment);
                else sceneryPreviewSeg = (sceneryPreviewSeg + (i == 0 ? -1 : 1) + n) % n;
                sceneryPreviewBlend = 0f;
                SceneryCycle.DebugPreviewDistance = SceneryCycle.DistanceForSegment(sceneryPreviewSeg);
            }
            else if (i == 2)
            {
                if (sceneryPreviewSeg < 0) sceneryPreviewSeg = Mathf.Max(0, SceneryCycle.CurrentSegment);
                sceneryPreviewBlend = sceneryPreviewBlend >= 0.74f ? 0.25f : sceneryPreviewBlend + 0.25f;
                SceneryCycle.DebugPreviewDistance = SceneryCycle.DistanceForSegment(sceneryPreviewSeg, sceneryPreviewBlend);
            }
            else if (i == 3) { sceneryPreviewSeg = -1; SceneryCycle.DebugPreviewDistance = null; }
            else { SceneryCycle.DebugPreviewDistance = null; sceneryPreviewSeg = -1; DebugWarpToDistance(Mathf.Max(0f, SceneryCycle.NextBlendStart(MaxDistance) - 300f)); }
        }
        return y + bh + gap;
    }
#endif

    public void DebugWarpToDistance(float targetDistance)
    {
        if (!DevGate.On) return; // Release Build safety net - a stray call can never actually warp outside a dev build (or the store capture build)
        UnlockRules.RunSkipped = true; // 距離を飛ばしたランは解放に数えない(2026-10-07)
        RunLedger.MarkDebug("warp"); // 2026-10-08: このランは正式記録/ランキングの対象外(OFF に戻しても)
        MaxDistance = targetDistance;
        MaxDistanceExact = targetDistance;
        // 2026-09-29: ボスの関門もワープ先へ合わせる(以前は1,000mの関門が残っていて、ワープ直後に1,000mのボスが出て距離が戻された)。
        // ワープ先ちょうどの関門(10,000m等)はこれから来る扱いのまま。
        if (BossManager.Instance != null) BossManager.Instance.RestoreNextBossDistance(targetDistance - 1f);
        if (PlayerController.Instance != null)
        {
            // Floating Origin(2026-09-22) - プレイヤーを何万ユニットも実際に動かすと、地形チャンクを大量生成
            // してしまううえ座標精度も落ちる。論理距離だけを加算してその場で「N mに来た」ことにする
            // (地形/配置/ボスは論理距離で判断するので、その後は通常どおり進む)。
            float current = PlayerController.Instance.DistanceFromStart;
            // 2026-10-01: ボス戦で除外した移動ぶんも足す(以前は除外ぶんの距離だけワープ後に距離が止まっていた)
            FloatingOrigin.LogicalWarp(targetDistance + distanceExclusionOffset - current);
            // 2026-12-01: マルチ: 全端末で同じ論理X へ置き、同じ所から地形を作り直す(ずらす量が端末ごとに違い、その先の地形がずっと食い違っていた)
            if (WorldRng.IsDeterministic && TerrainManager.Instance != null)
            {
                var pcW = PlayerController.Instance;
                float pl = FloatingOrigin.ToLogical(pcW.transform.position.x);
                FloatingOrigin.LogicalWarp(targetDistance - pl);
                TerrainManager.Instance.DevRestartAtLogical(Mathf.Floor((targetDistance - 120f) / 10f) * 10f, targetDistance + 80f);
                pcW.PlaceOnGroundForResume();
            }
        }
        Debug.Log($"[Debug] Warped to {targetDistance}m");
    }

    // Sizes a backdrop box to the text's own measured size (via CalcSize)
    // rather than the whole label rect, so it hugs the text instead of
    // drawing one giant bar across the screen.
    void DrawCenteredBackdrop(Rect labelRect, string text, GUIStyle style)
    {
        Vector2 size = style.CalcSize(new GUIContent(text));
        Rect bg = new Rect(
            labelRect.x + labelRect.width / 2f - size.x / 2f - 12f,
            labelRect.y + (labelRect.height - size.y) / 2f - 4f,
            size.x + 24f,
            size.y + 8f);
        UiBackdrop.Draw(bg);
    }

    void DrawLeftBackdrop(Rect labelRect, string text, GUIStyle style)
    {
        Vector2 size = style.CalcSize(new GUIContent(text));
        Rect bg = new Rect(
            labelRect.x - 10f,
            labelRect.y + (labelRect.height - size.y) / 2f - 4f,
            size.x + 20f,
            size.y + 8f);
        UiBackdrop.Draw(bg);
    }

    // ホーム/リザルトの設定系ボタン(2026-10-01)。以前の「⚙で開く設定/DEBUG列」(音量の段階ボタン・向き・無敵・DEBUG・
    // GAMEFEEL・スコアリセット)は、プレイヤー向けは設定画面(SettingsPanel)、開発用はDEBUGパネル(開発版のみ)へ分けた。
    //  ・ホーム: 右上の所持MILEの下に「設定」「マルチ」。開発版は床の上に「DEBUG」。
    //  ・リザルト: 左下の⚙で設定画面。
    // ホームでは入力判定を部屋のホットスポットより先に、見た目はRepaintで手前に描く(呼び出し元のコメント参照)。
    void DrawHomeChrome()
    {
        if (HasStarted)
        {
            BeginHud();
            if (DrawStyledButton(V(GetGearButtonRect()), "", 26f, primary: false)) SettingsPanel.OpenStatic();
            UiKit.DrawGear(V(GetGearButtonRect()), 0.62f, new Color(1f, 0.9f, 0.6f));
            EndHud();
            return;
        }
        if (NetDebugUI.PanelOpen) return; // マルチのパネル(手前)を開いている間は出さない
        float fs = Mathf.Round(HomeButtonHeight * 0.32f);
        if (HomePortrait) fs = Mathf.Round(Mathf.Min(PortraitHome().chrome.height * 0.38f, PortraitChromeSlot(0).width * 0.17f)); // 縦: 4つ並びの幅に収まる字の大きさ
        Rect setRect = GetHomeSettingsButtonRect();
        // 2026-10-22: 設定/マルチ/ランキング/闘技場 は同じ決まりのボタン(アイコン+名前、並び方と字の大きさは4つで1つ)。
        //  以前の設定ボタンの工夫(長い言語では字を歯車の右の空きに収める・飾りの四隅から離す)は DrawHomeIconButton の横並びに引き継いだ
        bool arenaOpen = UnlockRules.IsArenaUnlocked;
        bool showMulti = Platform.Online.LanMultiplayer, showArena = arenaOpen && !NetSession.IsActive, showRanking = !NetSession.IsActive;
        var chromeRow = new System.Collections.Generic.List<(Rect, string)> { (setRect, "設定") };
        Rect profRect = GetHomeProfileButtonRect(); // 2026-11-07 プロフィール
        chromeRow.Add((profRect, LocProfile.Title));
        if (showMulti) chromeRow.Add((GetHomeMultiButtonRect(), NetDebugUI.HomeButtonLabel));
        if (showArena) chromeRow.Add((GetHomeArenaButtonRect(), "闘技場"));
        if (showRanking) chromeRow.Add((GetHomeRankingButtonRect(), "ランキング"));
        bool showExit = AppExit.HasExitButton;
        if (showExit) chromeRow.Add((GetHomeExitButtonRect(), AppExit.ButtonLabel));
        HomeIconPlan chromePlan = PlanHomeIconRow(chromeRow, fs);
        if (DrawHomeIconButton(setRect, UiIcons.Gear, "設定", chromePlan, primary: false)) SettingsPanel.OpenStatic();
        if (DrawHomeIconButton(profRect, BadgeArt.ProfileIcon, LocProfile.Title, chromePlan, primary: false)) ProfilePanel.OpenStatic(); // 2026-11-07 プロフィール
        if (showMulti && DrawHomeIconButton(GetHomeMultiButtonRect(), UiIcons.Home("multi"), NetDebugUI.HomeButtonLabel, chromePlan, primary: NetSession.IsActive)) NetDebugUI.OpenPanel();
        // 闘技場(2026-10-06 正式版): キャラやカードを自由に試せる練習場。マルチの部屋にいる間は出さない(ソロ用)
        // 闘技場: 天空回廊で30,000m到達+帰還で解放。2026-10-08: 未解放の間はボタンごと出さない(存在を見せない)。解放直後は NEW
        if (showArena)
        {
            Rect ar = GetHomeArenaButtonRect();
            if (DrawHomeIconButton(ar, UiIcons.Home("arena"), "闘技場", chromePlan, primary: false)) { UnlockRules.MarkStageSeen(UnlockRules.Arena); ArenaConfigStore.Load(); ArenaLauncher.Launch("home", true); }
            if (UnlockRules.NewArena) DrawNewDot(ar);
        }
        // ランキング(2026-10-08): 設定の下の段。参加は任意(ランキングの画面で)
        if (showRanking && DrawHomeIconButton(GetHomeRankingButtonRect(), UiIcons.Home("ranking"), "ランキング", chromePlan, primary: false)) RankingPanel.OpenStatic();
        // 2026-10-31: 終了の入口(PC = ゲーム終了 / Android = 端末のホームへ。iOS は置かない)。押すと確認(初めはキャンセル)
        if (showExit && DrawHomeIconButton(GetHomeExitButtonRect(), UiIcons.Home("exit"), AppExit.ButtonLabel, chromePlan, primary: false)) AppExit.RequestFromHome();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 2026-10-09(依頼G-2): 開発版だけの入口。小さく薄く、ポップアップ(ガチャの結果など)が開いている間は出さない
        if (Debug.isDebugBuild && !gachaResultOpen && !UiInputGate.ModalOpen && !NetDebugUI.PanelOpen)
        {
            Rect dr = GetHomeDebugButtonRect();
            Color keepC = GUI.color; GUI.color = new Color(keepC.r, keepC.g, keepC.b, keepC.a * 0.7f);
            if (DrawStyledButton(dr, "DEBUG", Mathf.Round(dr.height * 0.42f), primary: DebugMode)) DebugPanel.OpenStatic();
            GUI.color = keepC;
        }
#endif
    }

    // 2026-10-08: 解放したばかりの物がある入口に付ける小さな光(右上に NEW)。見た目だけで入力は取らない
    GUIStyle newDotStyle;
    void DrawNewDot(Rect anchor)
    {
        if (Event.current.type != EventType.Repaint) return;
        float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f);
        float h = Mathf.Clamp(anchor.height * 0.16f, 20f, 34f), w = h * 2.3f;
        Texture2D badge = UiIcons.NewBadge; // 2026-10-20: 正式な絵(金橙の札)。明滅は札の明るさで
        if (badge != null) w = h * UiIcons.NewBadgeAspect;
        Rect r = new Rect(anchor.xMax - w * 0.85f, anchor.y - h * 0.25f, w, h);
        Color keep = GUI.color;
        if (badge != null)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.8f + 0.2f * k);
            UiIcons.Draw(r, badge);
            r = new Rect(r.x + w * 0.12f, r.y, w * 0.76f, h); // 文字は両端の斜めを除いた中央に
        }
        else
        {
            GUI.color = new Color(1f, 0.85f, 0.3f, 0.25f + 0.25f * k);
            GUI.DrawTexture(new Rect(r.x - h * 0.3f, r.y - h * 0.3f, r.width + h * 0.6f, r.height + h * 0.6f), Texture2D.whiteTexture);
            GUI.color = new Color(1f, Mathf.Lerp(0.72f, 0.92f, k), 0.2f, 0.95f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
        }
        GUI.color = keep;
        if (newDotStyle == null) newDotStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        newDotStyle.fontSize = Mathf.RoundToInt(h * 0.62f);
        newDotStyle.normal.textColor = new Color(0.2f, 0.08f, 0.02f);
        GUI.Label(r, "NEW", newDotStyle);
    }

    // Visual Style Ver.1 button: a UiBackdrop box (navy fill + thin gold
    // edge) with centered bold text, standing in for Unity's default IMGUI
    // button chrome (a plain gray bevel that doesn't match anything else in
    // the game). primary gives the screen's main call-to-action a fuller
    // fill and a warm gold-white text tint; secondary buttons pass false
    // for a visually quieter presence - e.g. START vs DECK on the title
    // screen, or a screen's own "back" button.
    // ornate opts into OrnateUi's decorative navy+gold+blue-accent frame
    // (see its class comment for why this is a separate treatment) instead
    // of UiBackdrop's plain thin-edge one - only the TOP screen's START/
    // DECK use it; the settings/debug column and every in-run element stay
    // on the plainer look, unchanged.
    // flashAlpha (0-1) draws an extra warm-white glow overlay on top of the
    // button, for a brief "just tapped this" flash (see startPressFlashTimer)
    // rather than any built-in Button transition - GUI.Button's own
    // hover/active tint doesn't reliably fire on touch devices the same way
    // it does with a mouse, so this is driven explicitly from the caller
    // instead.
    // 2026-10-19 見た目の完成度向上: UiKit.Button と同じ描き方へ(以前は文字の金と板の濃さが少し違う、ほぼ同じ別の描き方だった)。
    // 選択中の上塗りは出さない(今までどおり)
    bool DrawStyledButton(Rect rect, string text, float fontSize, bool primary, bool ornate = false, float flashAlpha = 0f)
        => UiKit.ButtonCore(rect, text, fontSize, primary, ornate, true, false, flashAlpha);

    // ===== Home Room UI reconstruction pass ===== //

    // A Rect defined as fractions [x0,y0]-[x1,y1] of `bounds` (itself a
    // screen-space Rect, e.g. bgRoomRect) - lets every room hotspot be
    // authored as "roughly this % across, this % down the background
    // image" instead of hand-computed pixel math, and keeps them aligned
    // with the painted room at any aspect ratio (bounds already accounts
    // for the background's own cover-scale crop).
    static Rect FracRect(Rect bounds, float x0, float y0, float x1, float y1)
    {
        return new Rect(
            bounds.x + bounds.width * x0,
            bounds.y + bounds.height * y0,
            bounds.width * (x1 - x0),
            bounds.height * (y1 - y0));
    }

    // Home画面改善依頼④(2026-09-15) - 「地図から出たような旅先表示」演出用。
    // outerの中に、指定アスペクト比(例: 地図フレーム画像自身の縦横比)を
    // 保ったまま最大サイズで収まる中央寄せのRectを返す(GUI.DrawTextureの
    // ScaleToFitと同じ考え方を、後段でその領域の内側にさらに写真を重ね
    // 描きしたい場合など、実際のRect自体が必要なケース向けに関数化した)。
    static Rect FitRectPreserveAspect(Rect outer, float aspect)
    {
        float outerAspect = outer.width / Mathf.Max(1f, outer.height);
        float w, h;
        if (outerAspect > aspect)
        {
            h = outer.height;
            w = h * aspect;
        }
        else
        {
            w = outer.width;
            h = w / aspect;
        }
        return new Rect(outer.x + (outer.width - w) / 2f, outer.y + (outer.height - h) / 2f, w, h);
    }

    // Home画面改善依頼②(2026-09-15), item 4 - 「タップ可能箇所の分かり
    // やすさ」への対応。Character/NEXT STAGEは既にOrnateUi.DrawPanel+常時
    // ゆるい金色パルスでタップ可能だと伝わっていたが、Door(背景に完全に
    // 溶け込んだ透明ホットスポット)とGacha機(タップ後のフラッシュのみ)
    // には常時の手がかりが一切無かった。マスター指示「常時派手に光らせ
    // たり大きなボタンを追加する必要はない」「薄いシアンまたは金の縁取
    // り」どおり、細い金色の枠線を控えめな不透明度で常時描画する軽量な
    // 共通ヘルパー。点滅させず一定の明るさに留める(「常時点滅する演出
    // は不要」)。
    static void DrawTapAffordanceBorder(Rect rect, float roomFadeAlpha, float thickness = 2f)
    {
        Color prev = GUI.color;
        GUI.color = new Color(HudGoldColor.r, HudGoldColor.g, HudGoldColor.b, 0.45f * roomFadeAlpha);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), Texture2D.whiteTexture);
        GUI.color = prev;
    }

    // Home画面改善依頼⑤(2026-09-16) - 「常時表示の枠線や判定枠っぽい見た目
    // は貼り付け感の原因になる」への対応。DrawTapAffordanceBorderの矩形の
    // 縁取り(いかにも「ここがボタンです」という見た目)をやめ、形状全体へ
    // 重ねるごく薄い明滅に置き換えた - 縁が無いぶん「UIのボタン」ではなく
    // 「そこにある物がわずかに息づいている」ように見える。Door/Gacha機/
    // NEXT STAGE地図など、各hotspotの見た目そのもの(扉の絵・機械の実写・
    // 地図の装飾フレーム)がすでに存在を主張しているため、常時の強い枠は
    // もう不要という判断。
    static void DrawAmbientGlow(Rect rect, float roomFadeAlpha, float minAlpha = 0.03f, float maxAlpha = 0.09f, float speed = 1.6f)
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed);
        Color prev = GUI.color;
        GUI.color = new Color(1f, 0.9f, 0.6f, Mathf.Lerp(minAlpha, maxAlpha, pulse) * roomFadeAlpha);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = prev;
    }

    // Home画面改善依頼⑪(2026-09-17), item4-5 - 「動くイラスト背景」の
    // ような控えめな環境アニメーション一式。共通ルール(派手にしない/
    // 周期を長く/振れ幅を小さく/同時に主張させすぎない)を守るため、
    // どの要素もTime.unscaledTimeベースの緩やかなSin波のみで変化させる。
    // 新規アセットは増やさない方針(既存のTexture2D.whiteTexture、または
    // 下のSoftGlowTex - 手続き的に1回だけ生成してキャッシュする柔らかい
    // 円形グラデーション、CreateRadialGlowSprite<Editor/SceneBuilder.cs>
    // と同じ発想をランタイム側で再実装したもの)だけで組んでいる。
    static Texture2D softGlowTexCache;
    static Texture2D SoftGlowTex()
    {
        if (softGlowTexCache != null) return softGlowTexCache;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color[size * size];
        Vector2 center = new Vector2(size / 2f, size / 2f);
        float maxDist = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center) / maxDist;
                float alpha = Mathf.Clamp01(1f - dist);
                alpha *= alpha;
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        softGlowTexCache = tex;
        return softGlowTexCache;
    }

    // Home待機演出(2026-09-21)へ置き換え: 背景装飾(カーテンの揺れ/窓の光
    // 明滅/ランタンの揺らぎ/旧埃)のアニメは停止した(カーテンは静止表示のまま)。
    // 代わりに操作対象5か所の待機演出と光の粒子をHomeIdleFxで描く。
    void DrawHomeAmbientAnimations(float roomFadeAlpha, Rect[] quietZones)
    {
        if (bgRoomRect.width <= 0f || roomFadeAlpha <= 0.001f) return;
        HomeIdleFx fx = GetIdleFx();
        fx.Tick();
#if UNITY_EDITOR
        // 確認用(Editor専用): Home表示中に数字キー1..5で 扉/ガチャ/肖像画/カード/本 を即再生。
        if (Event.current != null && Event.current.type == EventType.KeyDown && Event.current.keyCode >= KeyCode.Alpha1 && Event.current.keyCode <= KeyCode.Alpha5)
            fx.DebugStart((int)Event.current.keyCode - (int)KeyCode.Alpha1);
        if (Event.current != null && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Alpha6)
            homeIdle.playbackSpeed = homeIdle.playbackSpeed < 0.5f ? 1f : 0.15f;
#endif

        // 2026-11-06(マスター): ガチャの台と青いカーテンが重なって台が浮いて見えるので、カーテンは描かない(背景はカーテンを消して窓/壁を描き足した版)
        if (ShowHomeCurtain) DrawCurtainSway(roomFadeAlpha, 0f);
        fx.DrawDoor(bgRoomRect, roomFadeAlpha);
        fx.DrawCards(bgRoomRect, roomFadeAlpha);
        fx.DrawBookGlow(bgRoomRect, roomFadeAlpha);
        fx.DrawMotes(bgRoomRect, roomFadeAlpha, quietZones);
    }

    // A. カーテンの揺れ - 環境アニメーション構造修正依頼(2026-09-18):
    // 旧実装は背景テクスチャ自身をカーテンの範囲だけ切り出してもう一度
    // 重ね描きする方式だったが、背景に元々描かれた静止カーテンの上に
    // 動くカーテンが重なり「二重に見える」不自然さがあった。今回、
    // topBackground自体をカーテンを取り除いた版へ差し替え、カーテンは
    // 完全に独立した透過素材(homeCurtain、元画像からAI背景除去で切り出し
    // た同一アセットなので色/質感のズレが無い)を別レイヤーとして重ね、
    // その素材だけを上端(レール)を軸に回転させる、背景と分離した構造へ
    // 変更した。
    public static bool ShowHomeCurtain = false; // 2026-11-06: ホームのカーテンを描かない(戻すなら true)
    void DrawCurtainSway(float roomFadeAlpha, float t)
    {
        if (homeCurtain == null) return;
        // bgRoomRectはcover-scaleの都合で画面の外側へはみ出すことがある
        // (背景素材とScreenのアスペクト比の組み合わせ次第で、上下方向・
        // 左右方向のどちらにもはみ出し得る - 実機で2048x1024として読み
        // 込まれるNPOTスケール後の実寸で確認済み)。bgRoomRectの右端の
        // フラクションをそのまま基準にすると、はみ出し方向によっては
        // カーテンが画面外へ出て見切れてしまうため、実際に画面に見えて
        // いる範囲(bgRoomRectとScreenの共通部分)を基準にする。
        float visibleLeft = Mathf.Max(bgRoomRect.x, 0f);
        float visibleTop = Mathf.Max(bgRoomRect.y, 0f);
        float visibleRight = Mathf.Min(bgRoomRect.xMax, Screen.width);
        float visibleBottom = Mathf.Min(bgRoomRect.yMax, Screen.height);
        float visibleWidth = visibleRight - visibleLeft;
        float visibleHeight = visibleBottom - visibleTop;
        if (visibleWidth <= 0f || visibleHeight <= 0f) return;

        // 素材の実寸(縦横比)をそのまま使い、歪めずに配置する。
        float destHeight = visibleHeight * 0.55f;
        float destWidth = destHeight * (homeCurtain.width / (float)homeCurtain.height);
        Rect curtainRect = new Rect(
            visibleRight - visibleWidth * 0.005f - destWidth,
            visibleTop,
            destWidth,
            destHeight);
        if (curtainRect.width <= 0f || curtainRect.height <= 0f) return;

        // Home環境アニメーション強化依頼(2026-09-17) - 「目で分かる程度に
        // 揺れていることが分かるように」との指摘で振れ幅を約1.4°→3.8°へ
        // 拡大(周期はほぼ据え置き、速すぎる/激しい揺れにはしない)。
        float swayAngle = 0f; // 2026-09-21 揺れは停止(静止表示)。tは互換のため残す

        Matrix4x4 prevMatrix = GUI.matrix;
        Vector2 pivot = new Vector2(curtainRect.x + curtainRect.width * 0.5f, curtainRect.y);
        GUIUtility.RotateAroundPivot(swayAngle, pivot);
        Color prevColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, roomFadeAlpha);
        GUI.DrawTexture(curtainRect, homeCurtain, ScaleMode.StretchToFill);
        GUI.color = prevColor;
        GUI.matrix = prevMatrix;
    }

    // C. 埃/光の粒。位置・速度・周期をindexから決定論的に散らし(乱数を
    // 毎フレーム引かない)、下端から上端へゆっくり上昇しながらループする。
    // 上昇の前半/後半でSin(π×phase)によりフェードイン/アウトするため、
    // ループの継ぎ目が瞬間的に消える/現れることはない。
    static void DrawDustMotes(Rect area, float roomFadeAlpha, float t)
    {
        if (area.width <= 0f || area.height <= 0f) return;
        Texture2D glow = SoftGlowTex();
        // Home環境アニメーション強化依頼(2026-09-17) - 「埃/光粒を少し
        // 増やして空気が流れている感を出す」に対応し6→11粒へ増量。
        const int moteCount = 11;
        for (int i = 0; i < moteCount; i++)
        {
            float seed = i * 12.9898f;
            float frac01 = seed - Mathf.Floor(seed);
            float cycle = 16f + (i % 4) * 4f; // 16〜28秒かけて1往復
            float phase = Mathf.Repeat(t + seed * 3f, cycle) / cycle; // 0..1
            float driftX = Mathf.Sin(t * 0.12f + seed) * area.width * 0.05f;
            float baseX = area.x + area.width * Mathf.Repeat(0.1f + frac01 * 0.8f, 1f) + driftX;
            float y = area.yMax - phase * area.height;
            float fade = Mathf.Sin(phase * Mathf.PI);
            float size = Mathf.Lerp(3f, 6f, frac01);
            Rect moteRect = new Rect(baseX - size * 0.5f, y - size * 0.5f, size, size);
            Color prev = GUI.color;
            GUI.color = new Color(1f, 0.96f, 0.85f, 0.4f * fade * roomFadeAlpha);
            GUI.DrawTexture(moteRect, glow);
            GUI.color = prev;
        }
    }

    // E. ロゴのハイライト - 数秒に一度だけ、金属光沢のような細い帯を
    // ロゴの上を左から右へ流す。GUI.BeginGroupでロゴ自身のrectにクリップ
    // するため、帯が外へはみ出したりロゴ以外を明るくしたりしない。
    static void DrawHomeLogoHighlight(Rect logoRect, float logoFadeAlpha)
    {
        if (logoFadeAlpha <= 0.001f || logoRect.width <= 0f || logoRect.height <= 0f) return;
        // Home環境アニメーション強化依頼(2026-09-17) - 「5〜8秒に1回程度」
        // に合わせ周期を6→7秒へ、帯自体もやや明るく太くした。
        const float cycle = 7f;
        const float sweepWindow = 0.18f; // 周期のうちこの割合の間だけ帯が発生する
        float phase = Mathf.Repeat(Time.unscaledTime, cycle) / cycle;
        if (phase > sweepWindow) return;

        float sweepT = phase / sweepWindow;
        float travel = Mathf.Lerp(-logoRect.width * 0.3f, logoRect.width * 1.3f, sweepT);
        float streakAlpha = Mathf.Sin(sweepT * Mathf.PI) * 0.32f * logoFadeAlpha;
        if (streakAlpha <= 0.001f) return;

        GUI.BeginGroup(logoRect);
        Matrix4x4 prevMatrix = GUI.matrix;
        Vector2 pivotLocal = new Vector2(travel, logoRect.height * 0.5f);
        GUIUtility.RotateAroundPivot(20f, pivotLocal);
        Color prevColor = GUI.color;
        GUI.color = new Color(1f, 0.97f, 0.85f, streakAlpha);
        GUI.DrawTexture(new Rect(travel - logoRect.height * 0.19f, -logoRect.height, logoRect.height * 0.38f, logoRect.height * 3f), Texture2D.whiteTexture);
        GUI.color = prevColor;
        GUI.matrix = prevMatrix;
        GUI.EndGroup();
    }

    // A completely invisible tap target (no backdrop, no label - "大きな
    // メニューボタンとして見えないように") with a brief "少し光る" flash on
    // tap (item 3). flashTimer is one of the per-hotspot fields in Update's
    // UpdateHomeRoom - passed by ref so this one method drives all four.
    // interactable=false (while the Gacha Result popup is open) skips the
    // GUI.Button call entirely rather than just ignoring its result, so a
    // tap over a hotspot can't "consume" the event out from under the
    // popup's own OK button drawn later this same OnGUI pass.
    // 2026-10-31(Windows の操作): 名前の札がある時は、キー/パッドの候補は札だけ(部屋の物は大きく重なっていて、矢印での移動が飛び飛びになっていた)
    bool HomeSignsTakeFocus => !HomePortrait && UiIcons.Home(HomeSignIcons[0]) != null;
    bool DrawRoomHotspot(Rect rect, ref float flashTimer, bool interactable = true)
    {
        bool tapped = interactable && ((!HomeSignsTakeFocus && PadNav.Button(rect)) | GUI.Button(rect, GUIContent.none, GUIStyle.none));
        if (tapped)
        {
            flashTimer = roomHotspotFlashDuration;
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySfx(AudioManager.Se(SeId.Door) ?? roomTapSe); // 扉(無ければ従来のタップ音)
        }

        if (flashTimer > 0f)
        {
            float f = flashTimer / roomHotspotFlashDuration;
            Color prev = GUI.color;
            GUI.color = new Color(1f, 0.95f, 0.75f, f * 0.35f * prev.a);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = prev;
        }
        return tapped;
    }

    // Home画面改善依頼⑦(2026-09-16), item 9 - 扉専用のタップ反応。ドア
    // 自体は背景アートに焼き込まれた1枚絵のため、取っ手だけ/縁だけを
    // 独立して光らせたり本当に拡大したりすることはできない。代わりに、
    // ①中心付近(取っ手のおおよその位置)を暖色でほんのり明るくする、
    // ②矩形の縁だけを金色でなぞる、③その縁をタップ直後だけrectよりひと
    // まわり大きく描いて一瞬膨らんだように見せる、の3つを組み合わせて
    // 「常時強く発光/点滅はしない、タップ時だけ軽く反応する」を近似する。
    bool DrawDoorHotspot(Rect rect, ref float flashTimer, bool interactable, float roomFadeAlpha)
    {
        bool tapped = interactable && ((!HomeSignsTakeFocus && PadNav.Button(rect)) | GUI.Button(rect, GUIContent.none, GUIStyle.none));
        if (tapped)
        {
            flashTimer = roomHotspotFlashDuration;
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySfx(roomTapSe);
        }

        if (flashTimer > 0f)
        {
            float f = flashTimer / roomHotspotFlashDuration;
            // 取っ手付近(扉のやや右寄り下側)をほんのり明るく。
            float handleSize = Mathf.Min(rect.width, rect.height) * 0.22f;
            Rect handleRect = new Rect(rect.x + rect.width * 0.62f - handleSize / 2f, rect.y + rect.height * 0.55f - handleSize / 2f, handleSize, handleSize);
            Color prevHandle = GUI.color;
            GUI.color = new Color(1f, 0.9f, 0.55f, f * 0.5f * roomFadeAlpha);
            GUI.DrawTexture(handleRect, Texture2D.whiteTexture);
            GUI.color = prevHandle;

            // 縁を金色でなぞり、タップ直後ほど少し外側へ膨らませる(軽い
            // Scale反応の近似)。
            float bulge = f * rect.width * 0.02f;
            Rect edgeRect = new Rect(rect.x - bulge, rect.y - bulge, rect.width + bulge * 2f, rect.height + bulge * 2f);
            float thickness = 2f + f * 2f;
            Color prevEdge = GUI.color;
            GUI.color = new Color(1f, 0.85f, 0.35f, f * 0.8f * roomFadeAlpha);
            GUI.DrawTexture(new Rect(edgeRect.x, edgeRect.y, edgeRect.width, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(edgeRect.x, edgeRect.yMax - thickness, edgeRect.width, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(edgeRect.x, edgeRect.y, thickness, edgeRect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(edgeRect.xMax - thickness, edgeRect.y, thickness, edgeRect.height), Texture2D.whiteTexture);
            GUI.color = prevEdge;
        }
        return tapped;
    }

    // Home画面 / Stage Select改善依頼(2026-09-16), item2 - Characterカード
    // UI(半透明パネル+見出し+アイコン)をHomeから撤去し、「壁に飾られた
    // 額縁付きの肖像画」として見せる。portraitFrameTexture(ChatGPT生成、
    // 中央が実アルファ透明)を自身のアスペクト比のまま中央寄せし、その
    // 内側の透明窓へ選択中キャラクターのportraitを重ねる - Home画面改善
    // 依頼④のNEXT STAGE地図フレーム+写真と全く同じ「フレームを描いた後
    // その無地/透明領域だけに絵を重ねる」合成パターン。常時の判定枠・
    // パルスするパネル地色は廃止し、フレーム全体へのごく薄い息づき
    // (DrawAmbientGlow)だけに絞った - 「タップ可能」は伝えつつ、主役は
    // あくまで肖像画自身であることを優先している。
    void DrawCharacterHotspot(Rect rect, bool roomInteractable, float roomFadeAlpha)
    {
        Rect frameRect = portraitFrameTexture != null
            ? FitRectPreserveAspect(rect, (float)portraitFrameTexture.width / Mathf.Max(1, portraitFrameTexture.height))
            : rect;

        // Home待機演出(2026-09-21) - 肖像画は額縁上中央の吊り位置を軸に、影・背景・
        // キャラ・質感・額縁をすべて同じ回転で一体に揺らす(キャラ切替後も同じ)。
        // タップ判定(下のGUI.Button(rect))と名前ラベルは回転させない。
        Matrix4x4 idlePrevMatrix = GUI.matrix;
        float idleAngle = GetIdleFx().PortraitAngle();
        if (Mathf.Abs(idleAngle) > 0.0001f) GUIUtility.RotateAroundPivot(idleAngle, new Vector2(frameRect.center.x, frameRect.y + frameRect.height * 0.035f));

        // 壁に掛かっている説得力のための、ごく薄い設置影(単色近似)。
        Color prevShadow = GUI.color;
        Rect shadowRect = new Rect(frameRect.x + frameRect.width * 0.035f, frameRect.y + frameRect.height * 0.03f, frameRect.width, frameRect.height);
        GUI.color = new Color(0f, 0f, 0f, 0.22f * roomFadeAlpha);
        GUI.DrawTexture(shadowRect, Texture2D.whiteTexture);
        GUI.color = prevShadow;

        CharacterDefinition selectedDef = CharacterDatabase.FindById(SelectedCharacterId);
        Texture2D portrait = selectedDef != null ? selectedDef.portrait : null;
        if (portrait != null)
        {
            // フレーム画像自身の内側の透明窓(実測、幅80.2%×高さ79.5%、
            // x=9.85%〜90.06%/y=13.02%〜92.51%)へポートレートを重ねる。
            // フレーム未設定時はrect全体を窓として扱う(Acceptance Test -
            // 画像未設定でも壊れない)。
            Rect windowRect = portraitFrameTexture != null
                ? new Rect(frameRect.x + frameRect.width * 0.0985f, frameRect.y + frameRect.height * 0.1302f, frameRect.width * 0.802f, frameRect.height * 0.795f)
                : frameRect;
            Rect portraitRect = FitRectPreserveAspect(windowRect, (float)portrait.width / Mathf.Max(1, portrait.height));
            Color prevIcon = GUI.color;

            // 肖像画背景追加依頼(2026-09-17) - portrait自身は透明背景の
            // 切り抜きなので、先に窓いっぱい(portraitRectではなくwindow
            // Rect全体 - キャラの周囲に隙間なく)へ共通の油彩風背景を敷く。
            // 「キャラの切り抜き」ではなく「額縁の中の1枚の絵」に見せる
            // ための下地 - portraitBackdropTextureが未生成の間はnullを
            // 許容し安全にスキップする。
            if (portraitBackdropTexture != null)
            {
                GUI.color = new Color(0.9f, 0.86f, 0.8f, roomFadeAlpha);
                GUI.DrawTexture(windowRect, portraitBackdropTexture, ScaleMode.StretchToFill);
            }

            // Home画面改善依頼⑨(2026-09-17), item1 - 「きれいな画像を額に
            // 貼った感」を減らし「壁に長く飾られた装飾画」に寄せるための
            // 2段構成。(a)わずかに拡大して低alphaで下敷きにした同じ
            // ポートレートがソフトフォーカス/ハレーションのように輪郭を
            // にじませる(IMGUIには本物のガウスぼかしが無いための代替)。
            // (b)本体は彩度/コントラストを落とす暖色寄りの乗算Tintで描く。
            // portraitAgingOverlayTexture(紙/キャンバス質感、ChatGPT生成
            // 予定)が用意でき次第(c)としてさらに重ねる - 現状はnullなので
            // 安全にスキップされる。
            Rect softRect = new Rect(
                portraitRect.x - portraitRect.width * 0.015f,
                portraitRect.y - portraitRect.height * 0.015f,
                portraitRect.width * 1.03f,
                portraitRect.height * 1.03f);
            GUI.color = new Color(0.82f, 0.78f, 0.7f, roomFadeAlpha * 0.35f);
            GUI.DrawTexture(softRect, portrait, ScaleMode.ScaleToFit);

            GUI.color = new Color(0.86f, 0.82f, 0.74f, roomFadeAlpha);
            GUI.DrawTexture(portraitRect, portrait, ScaleMode.ScaleToFit);

            if (portraitAgingOverlayTexture != null)
            {
                GUI.color = new Color(1f, 1f, 1f, roomFadeAlpha * 0.4f);
                GUI.DrawTexture(portraitRect, portraitAgingOverlayTexture, ScaleMode.ScaleToFit);
            }

            GUI.color = prevIcon;
        }

        if (portraitFrameTexture != null)
        {
            Color prevFrame = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, roomFadeAlpha);
            GUI.DrawTexture(frameRect, portraitFrameTexture, ScaleMode.ScaleToFit);
            GUI.color = prevFrame;
        }

        // 常時のごく控えめな息づき - 扉(DrawAmbientGlow既定値)よりさらに
        // 控えめな上限にして、視覚優先順位「ドア>肖像画」を保つ。

        GUI.matrix = idlePrevMatrix; // ここから先(名前/タップ判定)は回転させない

        // 主役はあくまで肖像画自身なので、名前はフレーム下にごく小さく
        // 添えるだけに留める(常時の大きな「CHARACTER」見出しは撤去)。
        GUIStyle nameStyle = new GUIStyle(GUI.skin.label);
        nameStyle.fontSize = 13;
        nameStyle.fontStyle = FontStyle.Bold;
        nameStyle.alignment = TextAnchor.UpperCenter;
        nameStyle.normal.textColor = new Color(HudGoldColor.r, HudGoldColor.g, HudGoldColor.b, roomFadeAlpha * 0.85f);
        string nameLabel = selectedDef != null ? selectedDef.displayName : "";
        // 2026-10-11: 名前は「キャラ選択」の札の2行目へまとめた(重なっていた)。ここでは出さない
        _ = nameLabel; _ = nameStyle;
        if (roomFadeAlpha > 0.5f && UnlockRules.AnyNewCharacter) DrawNewDot(frameRect); // 2026-10-08: 新しい仲間が増えた

        bool tapped = roomInteractable && ((!HomeSignsTakeFocus && PadNav.Button(rect)) | GUI.Button(rect, GUIContent.none, GUIStyle.none));
        if (tapped)
        {
            characterHotspotFlashTimer = roomHotspotFlashDuration;
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySfx(roomTapSe);
        }

        if (characterHotspotFlashTimer > 0f)
        {
            float f = characterHotspotFlashTimer / roomHotspotFlashDuration;
            Color prevFlash = GUI.color;
            GUI.color = new Color(1f, 0.95f, 0.75f, f * 0.35f * roomFadeAlpha);
            GUI.DrawTexture(frameRect, Texture2D.whiteTexture);
            GUI.color = prevFlash;
        }

        if (tapped && roomFadeAlpha > 0.99f)
        {
            OpenCharacterSelect();
        }
    }

    // Home画面 / Stage Select改善依頼(2026-09-16), item4 - NEXT STAGE
    // ホットスポット(旧DrawStageHotspot)はHomeから撤去した。行き先選択は
    // 出発専用のStage Select画面(StageSelectUI)へ完全に分離している。
    // Gacha Result popup (item 4) - "NEW CARD / SPEED UP / Lv.1 / OWNED x3
    // / OK", closing straight back to the room (no forced navigation to
    // Card Edit). A fresh Gacha draw is always Lv.1, so this doesn't need
    // CardInventory.MaxCardLevel's "MAX" tag logic at all.
    // ガチャの確認の表示: GameManager.Gacha.cs(2026-10-07 大きく/どこでも閉じる/本体は押せる)

    // Item 5 - a brief toast, no dedicated screen/dialog.
    void DrawInsufficientMileToast()
    {
        if (gachaInsufficientMessageTimer <= 0f) return;
        if (gachaResultOpen) return; // 確認中は本体の下の「MILE不足」で知らせる(カードに重ねない)

        float alpha = Mathf.Clamp01(gachaInsufficientMessageTimer / 0.3f); // quick fade at the very end
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 22;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = new Color(1f, 0.7f, 0.6f, alpha);

        string text = $"NOT ENOUGH MILE\n{GachaCostMile} MILE REQUIRED";
        Rect rect = new Rect(0f, Screen.height * 0.42f, Screen.width, 70f);
        Color prevBg = GUI.color;
        GUI.color = new Color(prevBg.r, prevBg.g, prevBg.b, prevBg.a * alpha);
        DrawCenteredBackdrop(rect, text, style);
        GUI.color = prevBg;
        LocGUI.Label(rect, text, style);
    }

    // Home画面 / Stage Select改善依頼(2026-09-16), item5/6/10 - 扉の
    // タップ動作。Active Runがあればそのまま再開(Continue)、無ければ
    // Stage Selectへ直接遷移する(以前はここで即Runを開始していたが、
    // 「出発時だけの専用画面」というStage Select方針に伴い、行き先を
    // 選んでから出発する流れへ変更した - 実際のRun開始はStage Select側の
    // 出発ボタン、DepartFromStageSelect参照)。
    // Androidの戻る操作(2026-10-01)。1回押すと一番手前のものだけを閉じる(設定を閉じるのと背後の画面を戻すのが同時に起きない)。
    // 遷移中は何もしない(連打で二重に開閉しない)。ホームではアプリを終了させない。
    void HandleBackButton()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Input.GetKeyDown(KeyCode.Escape) || GameInput.MouseBackDown() || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Tab))
            Debug.Log($"[KeyNav] esc={Input.GetKeyDown(KeyCode.Escape)} back={GameInput.MouseBackDown()} enter={Input.GetKeyDown(KeyCode.Return)} tab={Input.GetKeyDown(KeyCode.Tab)} screen={ScreenKeyNow()} capture={SettingsPanel.CapturingInput} text={GameInput.TextInputActive} focus={PadNav.HasFocus} menu={PadNav.MenuActive}");
#endif
        // キー設定の待ち受け中(2026-10-25): 押したキー/ボタンは割り当てに使う。Esc だけ取り消し(戻る)
        if (SettingsPanel.CapturingInput) { if (Input.GetKeyDown(KeyCode.Escape) || GameInput.MouseBackDown()) DoBack(); return; }
        // 2026-10-31(Windows の操作): マウスの戻るボタンは Esc と同じ(1回で一番手前を1段だけ戻す。ラン中は一時停止を開く)
        if (Input.GetKeyDown(KeyCode.Escape) || GameInput.MouseBackDown()) { DoBack(); return; }
        // ゲームパッドの B / Backspace(2026-10-06): メニューを操作している時/ホームだけ(ラン中の B は下攻撃)
        if (GameInput.Down(GameAction.Cancel) && (PadNav.MenuActive || !HasStarted)) DoBack();
        // START / P: 一時停止(II と同じ条件)。闘技場では設定を開く/閉じる
        if (GameInput.Down(GameAction.Pause)) PadPause();
    }

    // 初めて開いた画面で最初に選ぶ項目: ホームは「出発/続きから」(主な操作)。ほかは左上の項目のまま
    Vector2? DefaultFocusFor(string key)
    {
        if (key == "home" && LastHomeSignRects != null && LastHomeSignRects.Length > 4 && LastHomeSignRects[4].width > 0f) return LastHomeSignRects[4].center;
        if (key == "result" && LastResultHomeRect.width > 0f) return LastResultHomeRect.center; // RESULT は「ホームへ戻る」から(画面の画素の矩形)
        if (key == "pause") return null; // 一時停止: 一番上の「再開」(左上から = 既定)
        if (key == "exit") return AppExit.CancelRect.width > 0f ? AppExit.CancelRect.center : (Vector2?)null; // 2026-10-31: 終了の確認は「キャンセル」から
        if (key == "guide") return ScreenGuide.PrimaryButtonRect.width > 0f ? ScreenGuide.PrimaryButtonRect.center : (Vector2?)null; // 2026-12-11: 初回ガイドは「次へ」(最後は「OK」)から
        return null;
    }

    // 今の画面の名前(キーボード/パッドのフォーカスを画面ごとに覚えて、戻った時に前の項目へ戻すため)
    string ScreenKeyNow()
    {
        if (AppExit.Open) return "exit"; // 2026-10-31: 終了の確認(初めはキャンセル)
        if (ScreenGuide.Open) return "guide#" + ScreenGuide.Showing + ScreenGuide.StepIndex; // 2026-12-11: 初回ガイド(手順ごと。閉じたら元の画面の項目へ戻る)
        if (SettingsPanel.IsVisible) return SettingsPanel.CapturingInput ? "keys" : "settings";
        if (LicensesUi.IsOpen) return "licenses";
        if (RankingPanel.IsOpen) return "ranking";
        if (NetDebugUI.PanelOpen) return "multi";
        if (!HasStarted)
        {
            if (deckEditOpen) return "deck";
            if (cardFusionOpen) return "fusion";
            if (characterSelectOpen) return "char";
            if (stageSelectOpen) return "stage";
            if (gachaResultOpen) return "gacha";
            if (showNewRunConfirm) return "newrun";
            return "home";
        }
        if (IsGameOver) return "result";
        if (showReturnHomeConfirm) return "returnhome";
        if (showPauseMenu) return "pause";
        if (levelUpPending) return "choice";
        return "run";
    }

    void PadPause()
    {
        if (!HasStarted || IsGameOver) return;
        if (ArenaMode.Active && ArenaController.Instance != null) { ArenaController.Instance.SetPanel(!ArenaController.Instance.PanelOpen); return; }
        if (showReturnHomeConfirm) return;
        if (showPauseMenu) { DoBack(); return; }
        if (!levelUpPending && !IsBossPresentationActive() && !AnyOverlayOpen && !ResumeGateActive) DoBack();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public void HandleBackButtonForTest() => DoBack(); // 自動テスト用(キー入力の代わり)
#endif

    void DoBack()
    {
        if (ScreenTransitionManager.Instance != null && ScreenTransitionManager.Instance.IsTransitioning) return;
        if (ScreenGuide.HandleBack()) return; // 2026-12-11: 初回ガイドを開いている時はガイドだけを閉じる(背後の画面は戻さない)
        if (AppExit.Open) { AppExit.Cancel(); return; } // 2026-10-31: 終了の確認はキャンセル(1段だけ)
        if (PatchNotesUi.IsOpen) { PatchNotesUi.Close(); return; } // 2026-11-14: お知らせを閉じてタイトルへ
        if (UpdateCheck.PromptOpen) { UpdateCheck.Later(); return; } // 2026-11-14: 更新の案内は「あとで」と同じ
        if (GachaOddsPanel.IsOpen) { GachaOddsPanel.Close(); return; } // 2026-11-15: 提供割合を閉じる
        if (TitleScreen.Showing) { AppExit.RequestFromTitle(); return; } // 2026-10-31: タイトルの戻る = 終了/端末のホームへの確認(後ろのホームへは通さない。iOS は何もしない)
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (DebugPanel.Instance != null && DebugPanel.Instance.Back()) return;
#endif
        // 2026-10-19: 設定の上に開く画面(データの削除/広告なしパス)を先に閉じる(以前は戻るで後ろの設定ごと閉じていた)
        if (LicensesUi.IsOpen) { LicensesUi.Close(); return; }
        if (DataDeletionUi.IsOpen) { if (AccountDeletion.State == AccountDeletion.Phase.Confirm) AccountDeletion.CancelConfirm(); else DataDeletionUi.Close(); return; }
        if (MonetizationUi.Open) { MonetizationUi.Close(); return; }
        if (SettingsPanel.LangListOpen) { SettingsPanel.CloseLangList(); return; } // 言語の一覧だけを閉じる(2026-10-09)
        if (SettingsPanel.HandleBack()) return; // キー設定の待ち受け/確認の窓/キー設定のページ/画面の確認(2026-10-25)
        if (SettingsPanel.IsVisible) { SettingsPanel.CloseStatic(); return; }
        if (ProfilePanel.HandleBack()) return; // 2026-11-07 プロフィール: サブページ → プロフィール → 閉じる
        if (NetDebugUI.PanelOpen) { NetDebugUI.ClosePanel(); return; }
        if (!HasStarted)
        {
            if (gachaResultOpen) { CloseGachaResult(); return; }
            if (showNewRunConfirm) { showNewRunConfirm = false; return; }
            if (deckEditOpen && deckEditUI != null) { deckEditUI.HandleBack(); return; }
            if (cardFusionOpen && cardFusionUI != null) { cardFusionUI.HandleBack(); return; }
            if (characterSelectOpen && characterSelectUI != null) { characterSelectUI.Close(); return; }
            if (stageSelectOpen && stageSelectUI != null) { stageSelectUI.Close(); return; }
            // 2026-10-31: ホームの一番上の階層 = 終了/端末のホームへの確認(手前に別の窓がある時は出さない。iOS は何もしない)
            if (!UiInputGate.ModalOpen && !AnyOverlayOpen) AppExit.RequestFromHome();
            return;
        }
        if (IsGameOver) return;
        if (showReturnHomeConfirm) { showReturnHomeConfirm = false; return; }
        if (ArenaMode.Active && ArenaController.Instance != null && ArenaController.Instance.PanelOpen && !showPauseMenu) { ArenaController.Instance.SetPanel(false); return; }
        if (showPauseMenu)
        {
            showPauseMenu = false;
            TimeControl.Resume(pauseMenuTimeOwner);
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.Cancel);
            return;
        }
        // ポーズボタン(II)と同じ条件でポーズを開く
        if (!levelUpPending && !IsBossPresentationActive() && !AnyOverlayOpen)
        {
            showPauseMenu = true;
            if (!MpRun.PauseOnlyMe) TimeControl.Pause(pauseMenuTimeOwner); // 2026-11-24: マルチは自分だけ止まる(IsLocalNetHoldOpen)
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.Decide);
        }
    }

    Rect lastDoorRect;

    void OnDoorTapped()
    {
        GetIdleFx().Reset(); // 扉の待機の開閉アニメーションと出発の光を重ねない
        // マルチプレイ接続中はCONTINUE(シングルの中断データ)ではなく、Stage Selectから全員で出発する。
        if (RunCheckpoint.HasActiveRun && !NetSession.IsActive)
        {
            ContinueActiveRun();
        }
        else
        {
            if (FirstRunGuide.TryDoorPrompt()) return; // 新規のデータで初めて: 「操作を練習する/そのまま始める」(2026-10-07)
            OpenStageSelect();
        }
    }

    // Item 13 - "現在のRunと未確定MILEを破棄します" confirm, shown only
    // when the player deliberately taps "NEW RUN" despite an Active Run
    // already existing.
    void DrawNewRunConfirm()
    {
        if (!showNewRunConfirm) return;

        Color dimPrev = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.6f * dimPrev.a);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = dimPrev;

        // 2026-10-14: 画面の大きさに合わせて拡大(以前は固定の画素数で、高解像度の端末では小さかった)。ボタンも高く
        float s = UiScalePref.Menu(Mathf.Clamp(Mathf.Min(Screen.width, Screen.height) / 720f, 1f, 2.6f));
        Matrix4x4 keepM = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f)) * keepM;
        float vw = Screen.width / s, vh = Screen.height / s;
        float panelWidth = Mathf.Min(560f, vw * 0.9f);
        // 2026-10-14(エステルのレビュー): 長い言語(ビルマ語など)で本文がスクロールになっていた → 字は縮めず、本文の高さに合わせて枠を高くする
        GUIStyle msgStyle = new GUIStyle(GUI.skin.label);
        msgStyle.fontSize = 21;
        msgStyle.alignment = TextAnchor.MiddleCenter;
        msgStyle.wordWrap = true;
        msgStyle.normal.textColor = Color.white;
        // 2026-10-14(マスター指定): 「はじめから」= 新しいランを出発(所持カード/MILE/解放などは初期化しない)。中断データだけを終える
        // 9997 と 9998 は必ず並べて出す(エステルのレビュー: 9997 だけを単独で出さない)
        string newRunMsg = Loc.T("中断中のランを終了して、はじめから出発しますか？") + "\n\n" + Loc.T("持ち帰り予定の MILE は受け取れません。") + "\n" + Loc.T("所持カード・所持MILE・解放状況は維持されます。");
        string[] paras = { Loc.T("中断中のランを終了して、はじめから出発しますか？"), Loc.T("持ち帰り予定の MILE は受け取れません。"), Loc.T("所持カード・所持MILE・解放状況は維持されます。") };
        float[] paraW = new float[paras.Length], paraH = new float[paras.Length];
        float gapH = msgStyle.CalcHeight(new GUIContent("A"), panelWidth - 48f), total = gapH; // 1文目と2文目の間は1行あける
        for (int i = 0; i < paras.Length; i++) { paraW[i] = BalancedWrapWidth(paras[i], msgStyle, panelWidth - 48f); paraH[i] = msgStyle.CalcHeight(new GUIContent(paras[i]), paraW[i]); total += paraH[i]; }
        float panelHeight = Mathf.Min(Mathf.Max(320f, total + 22f + 96f + 8f), vh - 24f);
        Rect panelRect = new Rect(vw / 2f - panelWidth / 2f, vh / 2f - panelHeight / 2f, panelWidth, panelHeight);
        OrnateUi.DrawPanel(panelRect, 0.92f);
        Rect msgRect = new Rect(panelRect.x + 24f, panelRect.y + 22f, panelRect.width - 48f, panelHeight - 22f - 96f);
        // 2026-10-14(エステルのレビュー): 最後の1語だけが次の行に残る(英語の "unlocks." / "are.")→ 文ごとに、行の数が変わらない一番狭い幅で折り返して行の長さを揃える。
        //   文言と改行は変えない。文はもう表示用に変換済み(Loc.T)なので、もう一度 Loc.Auto を通さずに描く。収まらない時だけ今までどおりスクロール
        LastNewRunMsgHeight = total; LastNewRunMsgAreaHeight = msgRect.height; // 確認用: 本文が枠に収まるか
        if (total <= msgRect.height)
        {
            float y = msgRect.y + (msgRect.height - total) * 0.5f;
            for (int i = 0; i < paras.Length; i++)
            {
                GUI.Label(new Rect(msgRect.center.x - paraW[i] * 0.5f, y, paraW[i], paraH[i]), paras[i], msgStyle);
                y += paraH[i] + (i == 0 ? gapH : 0f);
            }
        }
        else confirmScroll.Text(msgRect, newRunMsg, msgStyle, "newrun"); // 2026-10-08: 長い言語はスクロール

        Rect yesRect = new Rect(panelRect.x + 24f, panelRect.yMax - 84f, panelRect.width / 2f - 36f, 62f);
        Rect noRect = new Rect(panelRect.x + panelRect.width / 2f + 12f, panelRect.yMax - 84f, panelRect.width / 2f - 36f, 62f);
        LastNewRunYesRect = new Rect(yesRect.x * s, yesRect.y * s, yesRect.width * s, yesRect.height * s); // 確認用(画面の座標)
        LastNewRunNoRect = new Rect(noRect.x * s, noRect.y * s, noRect.width * s, noRect.height * s);
        string yes = Loc.Auto("はじめから出発");
        if (DrawStyledButton(yesRect, "はじめから出発", FitFont(yes, yesRect.width - 16f, 18f), primary: true))
        {
            showNewRunConfirm = false;
            RunCheckpoint.Clear();
            // item5/6 - 破棄後はStage Selectへ遷移し、そこで行き先を
            // 選んでから出発する(DepartFromStageSelect参照)。
            OpenStageSelect();
        }
        if (DrawStyledButton(noRect, "キャンセル", 18f, primary: false))
        {
            showNewRunConfirm = false;
        }
        GUI.matrix = keepM;
    }
    public Rect LastNewRunYesRect { get; private set; }
    public Rect LastNewRunNoRect { get; private set; }
    public bool NewRunConfirmOpen => showNewRunConfirm;
    public float LastNewRunMsgHeight { get; private set; }
    public float LastNewRunMsgAreaHeight { get; private set; }

    // Item 9 - small Gameplay Pause/Menu button (bottom-right, mirroring
    // the title screen's gear icon at bottom-left).
    Rect GetPauseButtonRect()
    {
        bool keep = hudScaleOff; hudScaleOff = true; // 2026-10-31: HUD の大きさの設定に関係なく同じ大きさ(押せる範囲を保つ)
        var r = HudReal(VW - VSafeRight - UiMargin - 52f, VH - VSafeBottom - UiMargin - 52f, 52f, 52f);
        hudScaleOff = keep;
        return r;
    }
    // タップ攻撃(2026-10-23): ラン中の画面のボタン(一時停止/取得カードの欄/COMBO の印)の上で始まった指は攻撃にしない。
    // screenPos は Input の座標(左下が原点)
    // 確認用(-qaHomeLayout): ガチャ機械の絵の範囲(押せる範囲)と、右上のボタンの範囲(IMGUI の座標)
    public Rect DebugGachaMachineRect => lastGachaMachineHitRect;
    Rect lastGachaMachineHitRect;
    public Rect[] DebugHomeChromeRects() => new[] { GetHomeSettingsButtonRect(), Platform.Online.LanMultiplayer ? GetHomeMultiButtonRect() : Rect.zero, GetHomeRankingButtonRect(), UnlockRules.IsArenaUnlocked ? GetHomeArenaButtonRect() : Rect.zero };
    public static bool PointerOnRunHudButton(Vector2 screenPos)
    {
        var gm = Instance;
        Vector2 p = new Vector2(screenPos.x, Screen.height - screenPos.y);
        if (gm != null && gm.HasStarted)
        {
            Rect pr = gm.GetPauseButtonRect();
            if (new Rect(pr.x - 12f, pr.y - 12f, pr.width + 24f, pr.height + 24f).Contains(p)) return true;
        }
        var hud = RunBuildHud.Instance;
        if (hud != null && hud.isActiveAndEnabled && hud.IsVisible)
        {
            Rect g = hud.LastGridRect;
            if (g.width > 0f && new Rect(g.x - 8f, g.y - 8f, g.width + 16f, g.height + 16f).Contains(p)) return true;
            foreach (var r in hud.ComboRects) if (new Rect(r.x - 8f, r.y - 8f, r.width + 16f, r.height + 16f).Contains(p)) return true;
        }
        // 2026-12-05 WORLD EFFECT の行と詳細の板(マルチ)
        Rect wl = NetMatch.LastWorldLineRect;
        if (wl.width > 0f && new Rect(wl.x - 6f, wl.y - 6f, wl.width + 12f, wl.height + 12f).Contains(p)) return true;
        if (NetMatch.WorldDetailOpen && NetMatch.LastWorldDetailRect.Contains(p)) return true;
        // 2026-12-11 初回アップデート: マルチの脱落の板(観戦/RESULT のボタン・観戦中の小さな札)と CO-OP の復活の欄で始まった指は攻撃にしない
        Rect ep = NetMatch.LastElimPanelRect;
        if (ep.width > 0f && new Rect(ep.x - 8f, ep.y - 8f, ep.width + 16f, ep.height + 16f).Contains(p)) return true;
        Rect rv = NetMatch.LastRevivePanelRect;
        if (rv.width > 0f && rv.Contains(p)) return true;
        return false;
    }

    void DrawPauseMenu()
    {
        // 音/表示/操作の設定は共通の設定画面へ(2026-10-01、以前は音量の段階ボタンが2×2で並んでいた)
        // 2026-10-10(全体点検): ボタンが小さく、「ホームへ戻る」だけ文字が小さかった → 一回り大きく、3つとも同じ大きさの文字(入らない言語だけ縮める)
        const float pw = 290f, bh = 62f, gap = 10f;
        BeginHud(); // II のボタンと同じ k 倍(設計の単位で並べる)
        int nb = 4; // 再開 / ホームへ戻る / 設定 / 終了・中断(2026-10-31)
        Rect panelRect = new Rect(VW - VSafeRight - UiMargin - pw, VH - VSafeBottom - UiMargin - 52f - (bh * nb + gap * (nb - 1) + 24f) - 6f, pw, bh * nb + gap * (nb - 1) + 24f);
        OrnateUi.DrawPanel(panelRect, 0.92f);
        // 2026-10-11: 帰還の判断のための今回の持ち帰り/帰還後の所持/ガチャの回数(一時停止のホームへ戻るは中断。受け取りは脱出の時)
        if (ShowTakeHomeHud)
        {
            float sw = Mathf.Min(360f, VW - VSafeLeft - VSafeRight - UiMargin * 2f);
            float shh = TakeHomeSummaryHeightFor(sw); // 2026-10-28: 注意の文が折り返す幅では高くする(縦画面で枠の下の線をはみ出していた)
            float sx = VW - VSafeRight - UiMargin - sw, sy = panelRect.y - shh - 10f;
            // 2026-10-28: 横画面で上に置くと右上の HP の表示に重なる高さ(高さの低い横画面)では、ボタンの左に置く
            float hpBottom = VSafeTop + UiMargin + HudPanelHeight + 8f;
            if (!HudStacked && sy < hpBottom && panelRect.x - sw - 12f >= VSafeLeft + UiMargin) { sx = panelRect.x - sw - 12f; sy = Mathf.Max(hpBottom, panelRect.yMax - shh); }
            sy = Mathf.Max(VSafeTop + UiMargin, sy);
            if (!HudStacked || sy >= HudLeftColumnBottom / HudK + 6f)
                DrawTakeHomeSummary(new Rect(sx, sy, sw, shh), "持ち帰り予定MILE");
        }
        float bw = panelRect.width - 24f, fs = 20f;
        Rect resumeRect = new Rect(panelRect.x + 12f, panelRect.y + 12f, bw, bh);
        Rect returnRect = new Rect(panelRect.x + 12f, resumeRect.yMax + gap, bw, bh);
        Rect settingsRect = new Rect(panelRect.x + 12f, returnRect.yMax + gap, bw, bh);
        Rect exitRect = new Rect(panelRect.x + 12f, settingsRect.yMax + gap, bw, bh);
        // 2026-10-31: PC = ゲーム終了 / Android = 中断して端末のホームへ / iOS = 中断を保存(閉じない)。どれも確認か結果の案内を出す
        if (DrawStyledButton(exitRect, AppExit.PauseLabel, FitFont(AppExit.PauseLabel, bw - 24f, fs), primary: false)) AppExit.RequestFromPause();
        // 2026-10-28: 歯車と文字をひと組にして中央へ(以前は歯車を決まった位置に置き、長い訳(Einstellungen 等)で文字の頭に重なっていた)
        float sfs = FitFont("設定", bw - 70f, fs);
        if (DrawStyledButton(settingsRect, "", sfs, primary: false)) SettingsPanel.OpenStatic();
        {
            fitFontStyle.fontSize = Mathf.RoundToInt(sfs);
            float tw = fitFontStyle.CalcSize(new GUIContent(Loc.Auto("設定"))).x, gw = 30f, gp = 10f;
            float gx = settingsRect.center.x - (gw + gp + tw) * 0.5f;
            UiKit.DrawGear(new Rect(gx, settingsRect.y + (bh - 30f) * 0.5f, gw, gw), 1f, new Color(1f, 0.88f, 0.55f));
            LocGUI.Label(new Rect(gx + gw + gp, settingsRect.y, tw + 8f, bh), "設定", UiKit.Label(sfs, TextAnchor.MiddleLeft, true, Color.white));
        }

        if (DrawStyledButton(resumeRect, "RESUME", FitFont("RESUME", bw - 24f, fs), primary: true))
        {
            showPauseMenu = false;
            TimeControl.Resume(pauseMenuTimeOwner);
        }

        if (DrawStyledButton(returnRect, "RETURN TO HOME", FitFont("RETURN TO HOME", bw - 24f, fs), primary: false))
        {
            showReturnHomeConfirm = true;
        }
        EndHud();
    }

    // Item 9 - "RETURN TO HOMEを選択した場合は、確認ダイアログを表示して
    // ください". Explicitly states this is NOT a Finish (Run MILE stays
    // unconfirmed, Checkpoint is unaffected).
    float returnHomeCpAt = -1f; // 確認の画面を開いている間の、直前のチェックポイントの距離(毎フレーム読まない)
    void DrawReturnHomeConfirm()
    {
        if (!showReturnHomeConfirm) { returnHomeCpAt = -1f; return; }

        Color dimPrev = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.6f * dimPrev.a);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = dimPrev;

        float panelWidth = Mathf.Min(480f, Screen.width * 0.85f);
        float panelHeight = 270f; // 2026-10-15: 再開の説明が4行になったので高く(以前 240)
        Rect panelRect = new Rect(Screen.width / 2f - panelWidth / 2f, Screen.height / 2f - panelHeight / 2f, panelWidth, panelHeight);
        OrnateUi.DrawPanel(panelRect, 0.92f);

        GUIStyle msgStyle = new GUIStyle(GUI.skin.label);
        msgStyle.fontSize = 19;
        msgStyle.alignment = TextAnchor.MiddleCenter;
        msgStyle.wordWrap = true;
        msgStyle.normal.textColor = Color.white;
        // 2026-10-15 第3弾: 再開は中断の時点ではなく直前のチェックポイントから(その後の獲得は取り消し)なので、それが分かる文へ。
        // 新しい文はエステルのレビュー待ち(LocPendingReview の ID 10010)。訳が入るまで他言語は前の文
        if (returnHomeCpAt < 0f) { var cpd = RunCheckpoint.Load(); returnHomeCpAt = cpd != null && cpd.active ? cpd.checkpointDistance : 0f; }
        string rhMsg = LocPendingReview.ReturnHomeText(returnHomeCpAt);
        confirmScroll.Text(new Rect(panelRect.x + 24f, panelRect.y + 22f, panelRect.width - 48f, 165f), rhMsg, msgStyle, "returnhome"); // 2026-10-08

        Rect yesRect = new Rect(panelRect.x + 28f, panelRect.yMax - 68f, panelRect.width / 2f - 42f, 50f);
        Rect noRect = new Rect(panelRect.x + panelRect.width / 2f + 14f, panelRect.yMax - 68f, panelRect.width / 2f - 42f, 50f);
        if (DrawStyledButton(yesRect, "RETURN TO HOME", 15f, primary: true))
        {
            showReturnHomeConfirm = false;
            showPauseMenu = false;
            TimeControl.Resume(pauseMenuTimeOwner);
            ReturnToHome();
        }
        if (DrawStyledButton(noRect, "キャンセル", 16f, primary: false))
        {
            showReturnHomeConfirm = false;
        }
    }

    // Item 3 - one-shot "ESCAPE AVAILABLE" banner the first time 1000m is
    // crossed (see ReportDistance).
    void DrawEscapeAvailableBanner()
    {
        if (escapeAvailableBannerTimer <= 0f || CardChoiceShowing) return; // 2026-10-14: カード選択の上に出さない

        float alpha = Mathf.Clamp01(escapeAvailableBannerTimer / 0.4f); // quick fade at the very end
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 26;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = new Color(0.6f, 0.95f, 1f, alpha); // Cyan/Light Blue, matching the escape presentation's palette

        string text = "ESCAPE AVAILABLE";
        Rect rect = new Rect(0f, Screen.height * 0.3f, Screen.width, 50f);
        Color prevBg = GUI.color;
        GUI.color = new Color(prevBg.r, prevBg.g, prevBg.b, prevBg.a * alpha);
        DrawCenteredBackdrop(rect, text, style);
        GUI.color = prevBg;
        LocGUI.Label(rect, text, style);
    }
}
