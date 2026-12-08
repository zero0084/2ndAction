/*
 * One More Mile - コードネームのサーバー側フィルターと運営の制限(2026-12-08、Apple Guideline 1.2 対応・Build 9 を変えない対策)
 *
 * これが元の1か所。「>>> NAME FILTER」〜「<<< NAME FILTER」の間を Cloud Code の omm_set_name.js / omm_submit_run.js へ写す
 * (Cloud Code の JavaScript は1ファイルずつ配置され、自前のファイルを require できないため)。
 *   写す:     node Tools/ugs/moderation/sync_filter.js
 *   確かめる: node Tools/ugs/moderation/sync_filter.js --check   (Tools/ugs/test/moderation_local_test.js も確かめる)
 *
 * 決まり:
 *  - 引っかかった名前は保存しない(ランキングの表示名を空にする → アプリは「-」と表示。Build 9 のまま効く)。記録(距離)は残す。
 *  - 理由はログへ短い種類だけ出す(名前そのものはログに出さない)。
 *  - 運営の制限は Cloud Save のカスタムデータ(ゲームのデータ)omm_moderation / rules に置く。プレイヤーは Access Control で読めない・書けない
 *    (Tools/ugs/access/omm_moderation.ac と omm_leaderboards.ac。非公開のカスタムデータは管理の API から書けなかった: development で 404):
 *      { "v": 1, "players": { "<PlayerId>": { "a": "hide" | "ban", "t": <unix秒>, "r": "<理由の短い記号>" } }, "words": ["追加の NG 語", ...] }
 *    hide = その人の名前をいつも空にする(記録は載る)/ ban = 名前を空にし、新しい記録を受け付けない("rejected")。
 *    書くのは管理の道具(Unity/2ndAction/Assets/Editor/UgsModeration.cs)だけ。読めない時は組み込みの語だけで判定する。
 *  - 語の一覧は「よくある強い語」の最小限。誤検出を避けるため、短く普通の語に含まれやすい語は「語として単独の時だけ」(NG_TOKEN)。
 *    足りない語は運営が words に足す(配置し直し不要)。
 */
// >>> NAME FILTER v1 (Tools/ugs/moderation/name_filter.js から写す。ここを直接書き換えない)
const NAME_FILTER_VERSION = 1;
// どこに含まれていても NG(正規化の後の形: 小文字・カタカナ→ひらがな・記号/空白を除く・ラテン文字の発音記号を除く)
const NG_SUBSTR = [
  // 英語
  "fuck", "shit", "cunt", "nigger", "nigga", "faggot", "bitch", "whore", "slut", "rapist", "penis", "vagina", "pussy",
  "porn", "hentai", "hitler", "killyourself", "asshole", "bastard", "dildo", "blowjob", "cumshot", "jizz", "masturbat", "orgasm",
  "pedophil", "paedophil", "molest", "tranny", "wetback", "motherfuck",
  // 日本語
  "死ね", "殺す", "ころす", "ぶっころ", "ちんこ", "ちんぽ", "まんこ", "せっくす", "れいぷ", "強姦", "きちがい", "気違い", "基地外",
  "自殺しろ", "めくら", "つんぼ", "ふぁっく", "ぺにす", "ばいた", "売女", "ぽるの",
  // 中国語
  "操你", "肏", "傻逼", "傻屄", "他妈的", "鸡巴", "屄", "婊子", "草泥马", "去死",
  // 韓国語
  "씨발", "시발", "병신", "개새끼", "좆",
  // スペイン語・ポルトガル語・フランス語・ドイツ語・イタリア語・ロシア語・トルコ語・インドネシア語
  "mierda", "pendejo", "cabron", "caralho", "fodase", "maricon", "putain", "salope", "connard", "encule",
  "fotze", "hurensohn", "wichser", "schlampe", "arschloch", "cazzo", "vaffanculo", "stronzo",
  "хуй", "пизд", "ебат", "ебан", "бляд", "блят", "orospu", "siktir", "kontol", "ngentot",
  // 運営・公式を名乗る
  "運営", "公式", "official", "moderator", "administrator", "gamemaster", "onemoremile",
];
// 名前の中の1語として単独の時(または名前全体がその語の時)だけ NG(普通の語の一部になりやすい語)
const NG_TOKEN = [
  "ass", "sex", "rape", "dick", "cock", "tits", "nazi", "kkk", "pedo", "spic", "chink", "kike", "fag", "cum", "xxx", "retard",
  "admin", "gm", "puta", "pute", "porra", "сука", "amk", "しね", "ちょん", "かたわ", "보지", "자지",
];
const LEET = { "0": "o", "1": "i", "3": "e", "4": "a", "5": "s", "7": "t", "8": "b", "@": "a", "$": "s", "!": "i" };

function nfBase(s) {
  let t = String(s || "");
  try { t = t.normalize("NFKC"); } catch (e) { /* 正規化できない環境ではそのまま */ }
  t = t.toLowerCase();
  // ラテン文字の発音記号だけ外す(ひらがなの濁点 U+3099/309A は外さない)
  try { t = t.normalize("NFKD").replace(/[\u0300-\u036f]/g, "").normalize("NFKC"); } catch (e) { }
  // カタカナ → ひらがな
  t = t.replace(/[\u30a1-\u30f6]/g, c => String.fromCharCode(c.charCodeAt(0) - 0x60));
  return t;
}
function nfLeet(t) { return t.replace(/[0134578@$!]/g, c => LEET[c]); }
function nfLetters(t) { return t.replace(/[^\p{L}\p{N}]/gu, ""); }
function nfCollapse(t) { return t.replace(/(.)\1{2,}/gu, "$1"); } // 3文字以上の繰り返しを1文字に(fuuuck → fuck。shiitake は変えない)
function nfFold(s) { return nfCollapse(nfLetters(nfLeet(nfBase(s)))); }

// 返り値: "" = 問題なし / "word" = NG 語 / "contact" = URL・メール・電話番号らしい / "extra" = 運営が足した語
function nameIssue(name, extraWords) {
  const base = nfBase(name);
  if (base.trim() === "") return "";
  const compact = base.replace(/[\s\-‐‑–—_.()（）]/g, "");
  if (/https?:|www\.|discord|line\.me|t\.me\/|\.(com|net|org|jp|io|gg|me|ly|co|tv|xyz|info|biz)(\b|$)/u.test(base)) return "contact";
  if (/[^@\s]+@[^@\s]+\.[a-z]{2,}/u.test(base)) return "contact";
  if (/\p{N}{8,}/u.test(compact)) return "contact";
  const loose = nfLetters(nfLeet(base));
  const forms = [loose, nfCollapse(loose)];
  const hasAny = list => list.some(w => { const f = nfFold(w); return f !== "" && forms.some(x => x.includes(f)); });
  if (hasAny(NG_SUBSTR)) return "word";
  const tokens = new Set(nfLeet(base).split(/[^\p{L}\p{N}]+/u).filter(Boolean).flatMap(x => [x, nfCollapse(x)]));
  forms.forEach(x => tokens.add(x));
  if (NG_TOKEN.some(w => tokens.has(nfFold(w)))) return "word";
  if (Array.isArray(extraWords) && hasAny(extraWords.filter(w => typeof w === "string" && w.trim() !== ""))) return "extra";
  return "";
}

// 運営の制限を読む(Cloud Save のカスタムデータ)。読めない時は ok=false(組み込みの語だけで判定を続ける)
const MOD_ID = "omm_moderation", MOD_KEY = "rules";
async function loadModeration(cs, projectId, logger) {
  const empty = { players: {}, words: [], ok: true };
  try {
    const r = await cs.getCustomItems(projectId, MOD_ID, [MOD_KEY]);
    const item = ((r && r.data && r.data.results) || []).find(x => x && x.key === MOD_KEY);
    const v = item && item.value && typeof item.value === "object" ? item.value : {};
    return {
      players: v.players && typeof v.players === "object" && !Array.isArray(v.players) ? v.players : {},
      words: Array.isArray(v.words) ? v.words.filter(w => typeof w === "string").slice(0, 2000) : [],
      ok: true,
    };
  } catch (e) {
    const st = e && e.response ? e.response.status : 0;
    if (st === 404) return empty;
    if (logger) logger.info(`moderation rules not readable (${st || (e && e.name) || "error"}): built-in words only`);
    return { players: {}, words: [], ok: false };
  }
}
// "" / "hide" / "ban"
function restriction(mod, playerId) {
  const p = mod && mod.players ? mod.players[playerId] : null;
  const a = p && typeof p === "object" ? p.a : p;
  return a === "ban" ? "ban" : a === "hide" ? "hide" : "";
}
// 表示名を決める(問題があれば空 = アプリは「-」)。理由は [名前, 理由]
function moderatedName(name, mod, playerId) {
  const r = restriction(mod, playerId);
  if (r) return ["", r];
  const issue = nameIssue(name, mod ? mod.words : []);
  return issue ? ["", issue] : [name, ""];
}
// <<< NAME FILTER

module.exports = { NAME_FILTER_VERSION, NG_SUBSTR, NG_TOKEN, nfFold, nameIssue, loadModeration, restriction, moderatedName, MOD_ID, MOD_KEY };
