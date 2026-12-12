using UnityEngine;

// 走行中の操作ヒント(2026-12-12、GameManager.ControlHint.cs)のための、今のキャラの実際の操作の種類。
//  ヒントの文はここで決めた種類だけを出す(実際に無い技を案内しない)。入力の処理そのものは変えない。
//  ・ジャンプ: 魔法使い(浮遊)以外は上フリックでジャンプ。二段ジャンプは maxJumps が 2 以上の時だけ
//  ・下フリック: canUseDownAttack の時だけ。キャラごとに中身が違う(Move() / HandleAttackInput / HandleKitInput と同じ分け方)
public partial class PlayerController
{
    public enum HintDown
    {
        None,          // 下フリックの技が無い(canUseDownAttack = false)
        AirDive,       // 空中で下: 急降下攻撃(剣士/双剣士/お嬢様 DoDiveAttack、格闘家 DiveKick、忍者 DownDash、吸血鬼 Dive、ルカ PounceDive、ペンタ Stomp)
        AirDownAttack, // 空中で下: 下攻撃(ガンスリンガーの斜め下射撃とホバー、弓使いの空中の下射ち)
        DownAttack,    // 地上でも空中でも下: 下攻撃(竜騎士の前方下への突き、竜人のブレス)
        Barrier,       // 下: 結界を張る(巫女。地上でも空中でも)
    }

    public bool HintIsMage => kit == CharacterKit.Mage;      // 魔法使い: ジャンプの代わりに上下フリックで高度を変える
    public bool HintHasDoubleJump => !HintIsMage && maxJumps >= 2;

    public HintDown HintDownKind
    {
        get
        {
            if (!canUseDownAttack || HintIsMage) return HintDown.None; // 魔法使いの下は「高度を下げる」(別の行)
            switch (kit)
            {
                case CharacterKit.Archer: return HintDown.AirDownAttack;
                case CharacterKit.Dragonkin: return HintDown.DownAttack;
                case CharacterKit.Miko: return HintDown.Barrier;
                case CharacterKit.Fighter: case CharacterKit.Ninja: case CharacterKit.Vampire: case CharacterKit.Cat: case CharacterKit.Cloud: return HintDown.AirDive;
            }
            if (isRangedCharacter) return HintDown.AirDownAttack;
            if (isLancerCharacter) return HintDown.DownAttack;
            return HintDown.AirDive;
        }
    }

    // 画面上の体の範囲(IMGUI の座標: 左上が原点)。ヒントの板と重なったら板を薄くするのに使う
    public bool HintScreenRect(Camera cam, out Rect r)
    {
        r = default;
        if (cam == null) return false;
        Bounds b = sr != null && sr.sprite != null ? sr.bounds : new Bounds(transform.position, new Vector3(1f, 1.6f, 0f));
        return WorldBoundsToGui(cam, b, out r);
    }

    public static bool WorldBoundsToGui(Camera cam, Bounds b, out Rect r)
    {
        Vector3 a = cam.WorldToScreenPoint(b.min), c = cam.WorldToScreenPoint(b.max);
        r = Rect.MinMaxRect(Mathf.Min(a.x, c.x), Screen.height - Mathf.Max(a.y, c.y), Mathf.Max(a.x, c.x), Screen.height - Mathf.Min(a.y, c.y));
        return a.z > 0f || c.z > 0f;
    }
}
