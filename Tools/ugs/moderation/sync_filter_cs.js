// name_filter.js(サーバー側のコードネームのフィルター)の語の一覧を、アプリ側の NameFilter.cs へ写す(2026-12-11)
//   写す:     node Tools/ugs/moderation/sync_filter_cs.js
//   確かめる: node Tools/ugs/moderation/sync_filter_cs.js --check   (ずれていたら 1 で終わる)
const fs = require("fs");
const path = require("path");
const f = require("./name_filter.js");

const CS = path.join(__dirname, "..", "..", "..", "Unity", "2ndAction", "Assets", "Scripts", "Safety", "NameFilter.cs");
const BEGIN = "    // >>> NG LISTS";
const END = "    // <<< NG LISTS";

const BS = String.fromCharCode(92);
const q = s => '"' + s.split(BS).join(BS + BS).split('"').join(BS + '"') + '"';
function wrap(list) {
  const out = [];
  let line = "       ";
  for (const w of list) {
    const t = " " + q(w) + ",";
    if (line.length + t.length > 130) { out.push(line); line = "       "; }
    line += t;
  }
  if (line.trim()) out.push(line);
  return out.join("\n");
}

const block = [
  "    // >>> NG LISTS (Tools/ugs/moderation/sync_filter_cs.js が name_filter.js から写す。ここを直接書き換えない)",
  "    static readonly string[] NgSubstr = {",
  wrap(f.NG_SUBSTR),
  "    };",
  "    static readonly string[] NgToken = {",
  wrap(f.NG_TOKEN),
  "    };",
  `    // name_filter.js v${f.NAME_FILTER_VERSION}: ${f.NG_SUBSTR.length} + ${f.NG_TOKEN.length} 語`,
].join("\n");

const src = fs.readFileSync(CS, "utf8");
const a = src.indexOf(BEGIN), b = src.indexOf(END);
if (a < 0 || b < 0 || b < a) { console.error("markers not found in " + CS); process.exit(2); }
const next = src.slice(0, a) + block + "\n" + src.slice(b);
const verMatch = /public const int Version = (\d+);/.exec(src);
const verOk = verMatch && Number(verMatch[1]) === f.NAME_FILTER_VERSION;

if (process.argv.includes("--check")) {
  const ok = next === src && verOk;
  console.log(ok ? "NameFilter.cs: in sync" : `NameFilter.cs: OUT OF SYNC${verOk ? "" : " (Version)"}`);
  process.exit(ok ? 0 : 1);
}
let out = next;
if (!verOk) out = out.replace(/public const int Version = \d+;/, `public const int Version = ${f.NAME_FILTER_VERSION};`);
fs.writeFileSync(CS, out, "utf8");
console.log(`NameFilter.cs: wrote ${f.NG_SUBSTR.length} + ${f.NG_TOKEN.length} words (v${f.NAME_FILTER_VERSION})`);
