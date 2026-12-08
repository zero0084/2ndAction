// コードネームのフィルター(name_filter.js の「>>> NAME FILTER」〜「<<< NAME FILTER」)を Cloud Code のスクリプトへ写す(2026-12-08)。
//  node Tools/ugs/moderation/sync_filter.js          写す
//  node Tools/ugs/moderation/sync_filter.js --check  写した物が元と同じか確かめるだけ(違えば終了コード 1)
const fs = require("fs");
const path = require("path");
const START = "// >>> NAME FILTER", END = "// <<< NAME FILTER";
const src = fs.readFileSync(path.join(__dirname, "name_filter.js"), "utf8").replace(/\r\n/g, "\n");
function block(text, file) {
  const a = text.indexOf(START), b = text.indexOf(END);
  if (a < 0 || b < a) throw new Error(`markers not found in ${file}`);
  return [a, b + END.length];
}
const [sa, sb] = block(src, "name_filter.js");
const want = src.slice(sa, sb);
const targets = ["omm_set_name.js", "omm_submit_run.js", "omm_moderation_apply.js"].map(f => path.join(__dirname, "..", "cloudcode", f));
const check = process.argv.includes("--check");
let bad = 0;
for (const f of targets) {
  const text = fs.readFileSync(f, "utf8").replace(/\r\n/g, "\n");
  const [a, b] = block(text, path.basename(f));
  const same = text.slice(a, b) === want;
  if (check) { console.log(`${same ? "OK" : "DIFFERENT"}  ${path.basename(f)}`); if (!same) bad++; continue; }
  if (!same) { fs.writeFileSync(f, text.slice(0, a) + want + text.slice(b), "utf8"); console.log(`updated ${path.basename(f)}`); }
  else console.log(`same    ${path.basename(f)}`);
}
process.exit(bad ? 1 : 0);
