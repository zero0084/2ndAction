/*
 * One More Mile - コードネームの変更を、掲載中の自分の記録の表示名へ反映する(Cloud Code, JavaScript)。2026-10-08
 * 距離は変えない(同じ距離・同じ metadata のキャラ/オート/疾走のまま、名前だけ差し替えて書き直す)。
 * Leaderboards の更新の種類は "Keep latest score"(omm_submit_run.js の前提と同じ)。
 * 2026-10-26: development で本物で確認(metadata を頼む修正の後)。
 * 2026-12-08: コードネームのフィルターと運営の制限(Tools/ugs/moderation/name_filter.js から写した部分)。
 *   引っかかった名前・制限中のプレイヤーの名前は空で書く(アプリは「-」と表示)。返り値は今まで通り "ok"(Build 9 のアプリはそのまま)。
 */
const { LeaderboardsApi } = require("@unity-services/leaderboards-1.1");
const { DataApi } = require("@unity-services/cloud-save-1.4");

const STAGES = ["wasteland_road", "natural_cave", "sky_corridor", "last_corridor"];
const NAME_MAX = 16;

function sanitizeName(raw) {
  if (typeof raw !== "string") return "";
  let out = "", space = false;
  for (const ch of raw) {
    if (/\s/u.test(ch)) { space = true; continue; }
    if (/[\p{Cc}]/u.test(ch)) continue;
    if (/[\p{Cf}]/u.test(ch) && ch !== "‍") continue;
    if (ch === "<" || ch === ">" || ch === "|") continue;
    if (space && out.length > 0) out += " ";
    space = false;
    out += ch;
  }
  const seg = typeof Intl !== "undefined" && Intl.Segmenter ? [...new Intl.Segmenter().segment(out)].map(s => s.segment) : [...out];
  return seg.slice(0, NAME_MAX).join("").trim();
}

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

module.exports = async ({ params, context, logger }) => {
  const { projectId, playerId, serviceToken } = context;
  const lb = new LeaderboardsApi({ accessToken: serviceToken });
  const mod = await loadModeration(new DataApi({ accessToken: serviceToken }), projectId, logger);
  const [name, why] = moderatedName(sanitizeName(params.name), mod, playerId);
  if (why) logger.info(`name hidden for ${playerId.substring(0, 6)}: ${why}`); // 名前そのものはログに出さない
  let updated = 0;
  for (const board of STAGES.map(s => "omm_best_" + s)) { // 2026-10-14: ランキングはソロの表だけ
    let entry = null;
    // 2026-10-26: metadata は頼まないと返らない(development で確認: 名前の変更でキャラ/オート/疾走が消えていた)
    try { entry = (await lb.getLeaderboardPlayerScore(projectId, board, playerId, { params: { includeMetadata: true } })).data; } catch (e) { continue; }
    let meta = {};
    try { meta = typeof entry.metadata === "string" ? JSON.parse(entry.metadata) : (entry.metadata || {}); } catch (e) { meta = {}; }
    meta.n = name;
    await lb.addLeaderboardPlayerScore(projectId, board, playerId, { score: entry.score, metadata: meta });
    updated++;
  }
  logger.info(`renamed ${playerId} on ${updated} boards`);
  return { status: "ok", message: String(updated) };
};

module.exports.params = { name: { type: "String", required: true } };
