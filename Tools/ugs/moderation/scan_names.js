// ランキングに載っている表示名を、サーバーと同じフィルターで調べる(2026-12-08、読むだけ)。
//  1. Unity(画面あり): -executeMethod UgsDevDeploy.BatchModScan -ugsModEnv <env> -ugsModOut <リポジトリの外の tsv>
//  2. node Tools/ugs/moderation/scan_names.js <tsv> [--words <追加の語を1行1つ>]
//  3. (引っかかった人の名前を空にする)--ids <file> で PlayerId の一覧を書き、Unity: BatchModApply -ugsModCheckFile <file>
//  出力は件数と、引っかかった行(表・順位・PlayerId・理由)。名前は --show-names の時だけ出す(報告書には名前を貼らない)。
const fs = require("fs");
const path = require("path");
const F = require(path.join(__dirname, "name_filter.js"));
const file = process.argv[2];
if (!file) { console.log("usage: node scan_names.js <tsv> [--words <file>] [--show-names] [--ids <out file>]"); process.exit(2); }
const wi = process.argv.indexOf("--words");
const words = wi > 0 ? fs.readFileSync(process.argv[wi + 1], "utf8").split(/\r?\n/).map(s => s.trim()).filter(Boolean) : [];
const show = process.argv.includes("--show-names");
const lines = fs.readFileSync(file, "utf8").split(/\r?\n/).slice(1).filter(Boolean);
let named = 0, empty = 0;
const hits = [];
const byBoard = {};
for (const l of lines) {
  const [board, rank, pid, score, name = ""] = l.split("\t");
  byBoard[board] = (byBoard[board] || 0) + 1;
  if (!name) { empty++; continue; }
  named++;
  const why = F.nameIssue(name, words);
  if (why) hits.push({ board, rank, pid, score, why, name });
}
console.log(`records: ${lines.length} (${Object.entries(byBoard).map(([b, n]) => `${b} ${n}`).join(", ") || "none"})`);
console.log(`with a name: ${named}, empty name: ${empty}`);
console.log(`flagged by the filter v${F.NAME_FILTER_VERSION}: ${hits.length}`);
const ii = process.argv.indexOf("--ids");
if (ii > 0) { fs.writeFileSync(process.argv[ii + 1], [...new Set(hits.map(h => h.pid))].join("\n") + "\n"); console.log(`ids → ${process.argv[ii + 1]} (for BatchModApply -ugsModCheckFile)`); }
for (const h of hits) console.log(`  ${h.board} #${h.rank} ${h.pid} ${h.score}m: ${h.why}${show ? "  '" + h.name + "'" : ""}`);
