// コードネームのフィルターと運営の制限を、本物の development 環境で確かめる(2026-12-08)。
//  アプリと同じ道(匿名サインイン → Cloud Code → Leaderboards の読み出し)を REST で通る。production では動かない。
//  使い方: node Tools/ugs/test/moderation_dev_test.js <段> <状態のフォルダ(リポジトリの外 / work/)>
//   a     新しい試験プレイヤーを作り、記録の送信と名前の変更でフィルターを確かめる(PlayerId を state.json に控える)
//   hide  (運営の道具で hide にした後)名前がすぐ空になり、きれいな名前に変えても空のまま・記録は残る
//   ban   (運営の道具で ban + アカウント無効にした後)記録が消え、新しい記録は "restricted"、新しいサインインは失敗
//   words (運営の道具で clear + アカウント有効 + 語の追加 qamodword の後)サインインでき、追加した語が効き、きれいな名前は戻る
//   clean 試験プレイヤーのデータとアカウントを消す
//  秘密は使わない(プレイヤーのトークンは state.json にだけ置き、表示しない)。
const fs = require("fs");
const path = require("path");
const PROJECT = "8568059a-fddf-40c3-8e3f-53c041143997";
// 2026-12-08: production の確認(マスター承認の後)だけ --env production --confirm OMM-PRODUCTION-SMOKE で動く。
//  production では製品版と同じ値(buildKind release / env production)で送る。試験の記録は段 clean で必ず消す
const argAt = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : undefined; };
const ENV = argAt("--env") || "development";
const PROD = ENV === "production";
if (PROD && argAt("--confirm") !== "OMM-PRODUCTION-SMOKE") { console.log("refused: production needs --confirm OMM-PRODUCTION-SMOKE"); process.exit(2); }
const BUILD_KIND = PROD ? "release" : "dev";
const AUTH = "https://player-auth.services.api.unity.com/v1";
const CC = `https://cloud-code.services.api.unity.com/v1/projects/${PROJECT}/scripts`;
const LB = `https://leaderboards.services.api.unity.com/v1/projects/${PROJECT}/leaderboards`;
const BOARD = "omm_best_wasteland_road";

const [phase, dir] = process.argv.slice(2);
if (!phase || !dir || phase.startsWith("--") || dir.startsWith("--")) { console.log("usage: node moderation_dev_test.js a|hide|ban|words|back|clean <state dir> [--env production --confirm OMM-PRODUCTION-SMOKE]"); process.exit(2); }
fs.mkdirSync(dir, { recursive: true });
const statePath = path.join(dir, "state.json");
let st = fs.existsSync(statePath) ? JSON.parse(fs.readFileSync(statePath, "utf8")) : {};
const save = () => fs.writeFileSync(statePath, JSON.stringify(st, null, 1));
let fails = 0;
function check(ok, msg) { console.log((ok ? "OK  " : "NG  ") + msg); if (!ok) fails++; }
const sleep = ms => new Promise(r => setTimeout(r, ms));

async function http(method, url, body, token) {
  const headers = { "Content-Type": "application/json", ProjectId: PROJECT, UnityEnvironment: ENV };
  if (token) headers.Authorization = "Bearer " + token;
  const r = await fetch(url, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  let j = null; const text = await r.text();
  try { j = text ? JSON.parse(text) : null; } catch (e) { }
  return { status: r.status, ok: r.ok, json: j, text: text.slice(0, 200) };
}
async function signUp() {
  const r = await http("POST", `${AUTH}/authentication/anonymous`, {});
  if (!r.ok) throw new Error("anonymous sign-in failed " + r.status);
  st = { playerId: r.json.userId, idToken: r.json.idToken, sessionToken: r.json.sessionToken, n: 0 }; save();
}
async function signIn() {
  const r = await http("POST", `${AUTH}/authentication/session-token`, { sessionToken: st.sessionToken });
  if (r.ok) { st.idToken = r.json.idToken; st.sessionToken = r.json.sessionToken || st.sessionToken; save(); }
  return r;
}
async function call(script, params) {
  const r = await http("POST", `${CC}/${script}`, { params }, st.idToken);
  return r.ok ? (r.json && r.json.output) || {} : { status: "http " + r.status, message: (r.json && (r.json.detail || r.json.title)) || r.text };
}
async function entry() {
  const r = await http("GET", `${LB}/${BOARD}/scores/players/${st.playerId}?includeMetadata=true`, undefined, st.idToken);
  if (r.status === 404) return null;
  if (!r.ok) return { error: r.status };
  let m = r.json.metadata; try { if (typeof m === "string") m = JSON.parse(m); } catch (e) { }
  return { score: r.json.score, n: m ? m.n : undefined, c: m ? m.c : undefined };
}
async function submit(meters, name) {
  const s = await call("omm_start_run", { run: { stageId: "wasteland_road", characterId: "swordsman", speedPercent: 100, appVersion: "qa-mod", buildKind: BUILD_KIND, env: ENV } });
  if (s.status !== "ok") return { status: "start " + s.status, message: s.message };
  await sleep(1500);
  const now = Math.floor(Date.now() / 1000);
  const runId = require("crypto").randomBytes(16).toString("hex");
  return call("omm_submit_run", { run: { runId, stageId: "wasteland_road", characterId: "swordsman", meters, playSeconds: 60, sprintFrom: 0, usedAuto: false, usedSprint: false,
    startedUtc: now - 70, committedUtc: now, appVersion: "qa-mod", name, partySize: 1, allies: "", buildKind: BUILD_KIND, env: ENV, ticket: s.ticket, continuation: false } });
}
const nextM = () => { st.n = (st.n || 0) + 1; save(); return 1000 + st.n * 10; };

(async () => {
  if (phase === "a") {
    await signUp();
    console.log(`test player ${st.playerId} (development)`);
    let r = await submit(nextM(), "fuck");
    let e = await entry();
    check(r.status === "accepted" && e && e.n === "", `bad name in a record: accepted, name empty on the board (${r.status} ${r.message || ""}, n='${e && e.n}')`);
    r = await call("omm_set_name", { name: "QA Blade" }); e = await entry();
    check(r.status === "ok" && e.n === "QA Blade" && e.c === "swordsman", `rename to a clean name (${r.status}, n='${e.n}', c=${e.c})`);
    r = await call("omm_set_name", { name: "死ね" }); e = await entry();
    check(r.status === "ok" && e.n === "", `rename to a bad name: "ok" for the app, name empty (${r.status}, n='${e.n}')`);
    r = await call("omm_set_name", { name: "ｼﾈ" }); e = await entry();
    check(e.n === "", `half-width katakana is caught too (n='${e.n}')`);
    r = await submit(nextM(), "www.example.com"); e = await entry();
    check(r.status === "accepted" && e.n === "", `a URL as a name: empty (${r.status}, n='${e.n}', ${e.score}m)`);
    r = await submit(nextM(), "QA Mod"); e = await entry();
    check(r.status === "accepted" && e.n === "QA Mod", `a clean name in a record stays (${r.status}, n='${e.n}', ${e.score}m)`);
    st.scoreA = e.score; save();
    fs.writeFileSync(path.join(dir, "player.txt"), st.playerId + "\n");
  } else if (phase === "hide") {
    let e = await entry();
    check(e && e.n === "" && e.score === st.scoreA, `after hide: the name is empty right away, the record is kept (n='${e && e.n}', ${e && e.score}m)`);
    let r = await call("omm_set_name", { name: "Clean Name" }); e = await entry();
    check(r.status === "ok" && e.n === "", `hidden player renames to a clean name: still empty (n='${e.n}')`);
    r = await submit(nextM(), "Clean Name"); e = await entry();
    check(r.status === "accepted" && e.n === "", `hidden player's new record: accepted with an empty name (${r.status}, n='${e.n}', ${e.score}m)`);
    st.scoreB = e.score; save();
  } else if (phase === "ban") {
    let e = await entry();
    check(e === null, `after ban: the record is gone from the board (${JSON.stringify(e)})`);
    let r = await submit(nextM(), "Clean Name");
    // アカウントの無効の後も、発行済みのトークン(最長1時間)は通ることがある → その時は ban の "restricted"、通らなければ認証で止まる
    check(r.status === "rejected" && r.message === "restricted" || /^start http 40[13]|^http 40[13]/.test(r.status), `banned player's record is not accepted (${r.status} ${r.message || ""})`);
    e = await entry();
    check(e === null || (e && e.error), `... and nothing appears on the board (${JSON.stringify(e)})`);
    const s = await signIn();
    check(!s.ok, `a disabled account cannot sign in again (${s.status})`);
  } else if (phase === "words") {
    const s = await signIn();
    check(s.ok, `after enable: the account can sign in again (${s.status})`);
    let r = await submit(nextM(), "qamodword99"); let e = await entry();
    check(r.status === "accepted" && e && e.n === "", `a word added by the operator hides the name (${r.status}, n='${e && e.n}')`);
    r = await call("omm_set_name", { name: "QA Back" }); e = await entry();
    check(e && e.n === "QA Back", `after clear: a clean name shows again (n='${e && e.n}')`);
  } else if (phase === "back") {
    // production 用(追加の語は試さない): clear + 有効にした後、サインインでき、きれいな名前で記録が載る
    const s = await signIn();
    check(s.ok, `after enable: the account can sign in again (${s.status})`);
    const r = await submit(nextM(), "QA Back"); const e = await entry();
    check(r.status === "accepted" && e && e.n === "QA Back", `after clear: a new record with a clean name is shown (${r.status} ${r.message || ""}, n='${e && e.n}')`);
  } else if (phase === "clean") {
    if (!(await signIn()).ok) { console.log("cannot sign in (disabled?) — enable first"); process.exit(1); }
    const d = await call("omm_delete_player", {});
    check(d.ok === true, `test data deleted (${JSON.stringify(d)})`);
    const r = await http("DELETE", `${AUTH}/users/${st.playerId}`, undefined, st.idToken);
    check(r.ok, `test account deleted (${r.status})`);
  }
  console.log(fails ? `FAILED ${fails}` : "ALL PASSED");
  process.exit(fails ? 1 : 0);
})().catch(e => { console.log("ERROR " + e.message); process.exit(1); });
