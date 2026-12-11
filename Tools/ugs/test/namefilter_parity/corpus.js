// JS と C# の判定の照合用の例文を作り、JS の判定を書き出す(2026-12-11)
//   node corpus.js <out.tsv>   1行 = 例文(JSON 文字列) TAB 判定("" / word / contact)
const fs = require("fs");
const f = require("../../moderation/name_filter.js");
const kata = s => s.replace(/[ぁ-ゖ]/g, c => String.fromCharCode(c.charCodeAt(0) + 0x60));
const leet = s => s.replace(/o/g, "0").replace(/i/g, "1").replace(/e/g, "3").replace(/a/g, "4").replace(/s/g, "$");
const spaced = s => [...s].join(" ");
const stretch = s => { const a = [...s]; if (a.length < 2) return s; a.splice(1, 0, a[1], a[1], a[1]); return a.join(""); };
const words = [...f.NG_SUBSTR, ...f.NG_TOKEN];
const set = new Set();
for (const w of words) {
  [w, w.toUpperCase(), kata(w), leet(w), spaced(w), stretch(w), "xX" + w + "Xx", "Runner " + w, w + "_99", "ー" + w + "ー",
   "Sir" + w + "ington", "good " + w.slice(0, Math.max(1, w.length - 1))].forEach(x => set.add(x));
}
const extra = [
  "", " ", "ルカ", "マジル旅人", "シオ", "Runner", "Speedy", "Scunthorpe", "shiitake", "Classic", "assassin", "Sussex", "cocktail",
  "Dickens", "analysis", "パスタ", "しねま", "シネマ", "ちょんまげ", "gmail", "GMT", "Bass", "glass", "Hancock", "Essex",
  "abc.com", "my.site.jp", "www.example", "http://x", "https://y.io", "line.me/abc", "t.me/xyz", "discordgg",
  "a@b.co", "foo@bar.org", "090-1234-5678", "09012345678", "1234567", "12345678", "１２３４５６７８", "電話 0120 123 456",
  "Ｆｕｃｋ", "ｆｕｃｋ", "ＦＵＣＫ", "Fück", "fǔck", "ƒuck", "f.u.c.k", "f u c k", "fuuuuck", "ffuucckk", "phuck",
  "運 営", "公式ちゃん", "OFFICIAL", "0ff1c14l", "Admin", "admin123", "badminton", "gm", "GM_Taro", "agm", "ドラゴン",
  "😀😀😀", "👍🏽", "𠮷野家", "𠮷𠮷𠮷𠮷", "Ⅻ", "①②③④⑤⑥⑦⑧", "١٢٣٤٥٦٧٨", "مرحبا", "שלום", "Привет", "сукааа", "Сука",
  "Ññ", "ß", "İstanbul", "ﬁfuck", "ｶﾀｶﾅ", "ﾁﾝｺ", "ﾏﾝｺ", "まんこ", "おまんじゅう", "シネ", "シネシネ", "kontol", "ngentot",
  "nazi", "Nazir", "Nazi-hunter", "sex", "Essex", "sextet", "rape", "grape", "Rape Seed", "cum", "cumin", "xxx", "XXX",
  "tab\there", "new\nline", "ab.cd", ".com", "x.comあ", "x.comA", "x.com1", "mail@ドメイン.jp",
];
extra.forEach(x => set.add(x));
const lines = [];
for (const s of set) lines.push(JSON.stringify(s) + "\t" + f.nameIssue(s));
fs.writeFileSync(process.argv[2], lines.join("\n") + "\n", "utf8");
console.log(`corpus: ${lines.length} names`);
