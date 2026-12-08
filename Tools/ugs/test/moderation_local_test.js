// コードネームのフィルターと運営の制限の手元の試験(2026-12-08)。UGS の SDK を置き換える(本物のサービスへは繋がない)。
//  使い方: node Tools/ugs/test/moderation_local_test.js
const Module = require("module");
const path = require("path");
const { execFileSync } = require("child_process");

let fails = 0;
function check(ok, msg) { console.log((ok ? "OK  " : "NG  ") + msg); if (!ok) fails++; }

// ---- 1. 写した部分が元と同じ
try { execFileSync(process.execPath, [path.join(__dirname, "..", "moderation", "sync_filter.js"), "--check"], { stdio: "pipe" }); check(true, "the filter in the Cloud Code scripts is the same as name_filter.js"); }
catch (e) { check(false, "the filter in the Cloud Code scripts differs from name_filter.js (run sync_filter.js)"); }

// ---- 2. 判定
const F = require(path.join(__dirname, "..", "moderation", "name_filter.js"));
const bad = [
  ["fuck", "word"], ["FUCK you", "word"], ["f.u.c.k", "word"], ["Fuuuuck", "word"], ["ｆｕｃｋ", "word"], ["sh1t", "word"], ["a55", "word"],
  ["big ass", "word"], ["ass", "word"], ["n1gger", "word"], ["シネ", "word"], ["死ね", "word"], ["ちんこ", "word"], ["チンコ", "word"],
  ["ﾁﾝｺ", "word"], ["殺すぞ", "word"], ["씨발", "word"], ["傻逼", "word"], ["hurensohn", "word"], ["cabrón", "word"], ["хуй", "word"],
  ["運営です", "word"], ["公式GM", "word"], ["admin", "word"], ["OneMoreMile", "word"], ["s3x", "word"],
  ["www.example", "contact"], ["abc@ex.com", "contact"], ["090-1234-5678", "contact"], ["discord.gg/x", "contact"], ["site.com", "contact"],
];
for (const [n, want] of bad) { const got = F.nameIssue(n, []); check(got === want, `NG: '${n}' → ${got || "(none)"}`); }
// 既知の誤検出(受け入れる): 地名 Scunthorpe(cunt を含む)など。運営が個別に判断する
const good = ["アイリーン", "Blade", "Ninja01", "classic", "assassin", "Essex", "shiitake", "grape", "peacock", "cockpit",
  "badminton", "シネマ", "しねま", "がいじん", "computadora", "Dickens", "Player 2024", "ミライ☆", "R2-D2", "Nazir", "ゆうき", "勇者", "용사", "Héroe", "Ωmega", "黒剣士"];
for (const n of good) { const got = F.nameIssue(n, []); check(got === "", `OK: '${n}' → ${got || "(none)"}`); }
check(F.nameIssue("bananaman", ["banana"]) === "extra", "a word added by the operator is caught");
check(F.nameIssue("バナナ", ["ばなな"]) === "extra", "an added word matches katakana/hiragana alike");
check(F.nameIssue("", []) === "", "an empty name is fine");

// ---- 3. スクリプト(SDK の置き換え)
let rules = null, rulesFail = 0;
const board = {};      // board -> { score, metadata }
class DataApi {
  async getItems() { return { data: { results: [] } }; }
  async setItem() { }
  async getProtectedItems(p, pl, keys) { return { data: { results: [{ key: "omm_tickets", value: tickets, writeLock: "L" }] } }; }
  async setProtectedItem(p, pl, it) { tickets = it.value; }
  async getCustomItems(p, id, keys) {
    if (rulesFail) { const e = new Error("x"); e.response = { status: rulesFail }; throw e; }
    if (id !== "omm_moderation" || !rules) { const e = new Error("nf"); e.response = { status: 404 }; throw e; }
    return { data: { results: [{ key: "rules", value: rules }] } };
  }
}
let tickets = [];
class LeaderboardsApi {
  async getLeaderboardPlayerScore(p, b) { if (!(b in board)) { const e = new Error("nf"); e.response = { status: 404 }; throw e; } return { data: { score: board[b].score, metadata: board[b].metadata } }; }
  async addLeaderboardPlayerScore(p, b, pl, d) { board[b] = { score: d.score, metadata: d.metadata }; }
}
const origLoad = Module._load;
Module._load = function (req) {
  if (req === "@unity-services/cloud-save-1.4") return { DataApi };
  if (req === "@unity-services/leaderboards-1.1") return { LeaderboardsApi };
  return origLoad.apply(this, arguments);
};
const dir = path.join(__dirname, "..", "cloudcode");
const setName = require(path.join(dir, "omm_set_name.js"));
const submit = require(path.join(dir, "omm_submit_run.js"));
const apply = require(path.join(dir, "omm_moderation_apply.js"));
const logs = [];
const logger = { info(m) { logs.push(m); }, error(m) { logs.push(m); }, warning(m) { logs.push(m); } };
const ctx = { projectId: "p", playerId: "player123456", serviceToken: "t", environmentName: "development" };
const nowS = Math.floor(Date.now() / 1000);
let seq = 0;
function run(meters, name) {
  const id = (++seq).toString(16).padStart(32, "a");
  tickets.push({ id, t: nowS - 3600, st: "wasteland_road", ch: "swordsman" });
  return { run: { runId: (seq + 1000).toString(16).padStart(32, "b"), stageId: "wasteland_road", characterId: "swordsman", meters, playSeconds: 600, sprintFrom: 0,
    usedAuto: false, usedSprint: false, startedUtc: nowS - 700, committedUtc: nowS, appVersion: "1.0", name, partySize: 1, allies: "", buildKind: "dev", env: "development", ticket: id } };
}
const W = "omm_best_wasteland_road";
(async () => {
  let r = await submit({ params: run(1000, "Blade"), context: ctx, logger });
  check(r.status === "accepted" && board[W].metadata.n === "Blade", `a clean name is written as it is (${r.status}, n='${board[W] && board[W].metadata.n}')`);
  r = await submit({ params: run(2000, "fuck"), context: ctx, logger });
  check(r.status === "accepted" && board[W].metadata.n === "" && board[W].score === 2000, `a bad name: the record is kept, the name is empty (${r.status}, n='${board[W].metadata.n}')`);
  check(!logs.some(l => /fuck/.test(l)) && logs.some(l => /name hidden .*: word/.test(l)), "the log has the reason only, not the name");
  r = await setName({ params: { name: "Blade2" }, context: ctx, logger });
  check(r.status === "ok" && board[W].metadata.n === "Blade2" && board[W].metadata.c === "swordsman" && board[W].score === 2000, `rename to a clean name (n='${board[W].metadata.n}', score ${board[W].score})`);
  r = await setName({ params: { name: "死ね" }, context: ctx, logger });
  check(r.status === "ok" && board[W].metadata.n === "", `rename to a bad name → empty, still "ok" for Build 9 (${r.status}, n='${board[W].metadata.n}')`);
  // 運営の制限
  rules = { v: 1, players: { player123456: { a: "hide", t: nowS, r: "report" } }, words: [] };
  r = await setName({ params: { name: "Blade3" }, context: ctx, logger });
  check(board[W].metadata.n === "", `hide: even a clean name is empty (n='${board[W].metadata.n}')`);
  r = await submit({ params: run(3000, "Blade3"), context: ctx, logger });
  check(r.status === "accepted" && board[W].metadata.n === "" && board[W].score === 3000, `hide: records are still accepted, name empty (${r.status})`);
  rules = { v: 1, players: { player123456: { a: "ban", t: nowS, r: "report" } }, words: [] };
  r = await submit({ params: run(4000, "Blade3"), context: ctx, logger });
  check(r.status === "rejected" && r.message === "restricted" && board[W].score === 3000, `ban: new records are rejected (${r.status} ${r.message})`);
  rules = { v: 1, players: {}, words: ["banana"] };
  r = await setName({ params: { name: "BananaKing" }, context: ctx, logger });
  check(board[W].metadata.n === "", `an operator word hides the name (n='${board[W].metadata.n}')`);
  rules = { v: 1, players: { other: { a: "ban" } }, words: [] };
  r = await setName({ params: { name: "Blade4" }, context: ctx, logger });
  check(board[W].metadata.n === "Blade4", `a restriction on another player does not affect this one (n='${board[W].metadata.n}')`);
  rulesFail = 503;
  r = await setName({ params: { name: "shit" }, context: ctx, logger });
  check(r.status === "ok" && board[W].metadata.n === "", `rules unreadable: the built-in words still work (n='${board[W].metadata.n}')`);
  r = await setName({ params: { name: "Blade5" }, context: ctx, logger });
  check(r.status === "ok" && board[W].metadata.n === "Blade5", `rules unreadable: a clean name still goes through (n='${board[W].metadata.n}')`);
  rulesFail = 0;
  // 運営の反映(omm_moderation_apply)
  rules = { v: 1, players: {}, words: [] };
  await setName({ params: { name: "Clean6" }, context: ctx, logger });
  r = await apply({ params: {}, context: { projectId: "p", serviceToken: "t" }, logger });
  check(r.status === "ok" && r.changed === 0 && board[W].metadata.n === "Clean6", `apply with no restriction changes nothing (${r.changed}, n=${board[W].metadata.n})`);
  rules = { v: 1, players: { player123456: { a: "hide", t: nowS } }, words: [] };
  r = await apply({ params: {}, context: { projectId: "p", serviceToken: "t" }, logger });
  check(r.status === "ok" && r.changed === 1 && board[W].metadata.n === "" && board[W].metadata.c === "swordsman" && board[W].score === 3000, `apply blanks a hidden player at once, keeps score and marks (${r.changed}, ${JSON.stringify(board[W])})`);
  rules = { v: 1, players: {}, words: [] };
  await setName({ params: { name: "Clean7" }, context: ctx, logger });
  r = await apply({ params: { players: ["player123456"] }, context: { projectId: "p", serviceToken: "t" }, logger });
  check(r.changed === 0 && board[W].metadata.n === "Clean7", `check list: a clean name is not changed (n=${board[W].metadata.n})`);
  board[W].metadata.n = "fuck"; // フィルターより前に載った名前の代わり
  r = await apply({ params: { players: JSON.stringify(["player123456", "bad id!"]) }, context: { projectId: "p", serviceToken: "t" }, logger });
  check(r.changed === 1 && r.checked === 1 && board[W].metadata.n === "", `check list: an old bad name is emptied, bad ids skipped (${r.changed}/${r.checked})`);
  rulesFail = 503;
  r = await apply({ params: {}, context: { projectId: "p", serviceToken: "t" }, logger });
  check(r.status === "error", `apply stops when the rules cannot be read (${r.status})`);
  rulesFail = 0;
  console.log(fails ? `FAILED ${fails}` : "ALL PASSED");
  process.exit(fails ? 1 : 0);
})();
