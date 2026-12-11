// NameFilter.cs を Unity 抜きで動かし、corpus.js が書いた JS の判定と照合する(2026-12-11)
using System;
using System.IO;
using System.Text.Json;
class P
{
    static int Main(string[] a)
    {
        int n = 0, bad = 0;
        foreach (var line in File.ReadAllLines(a[0]))
        {
            if (line.Length == 0) continue;
            int tab = line.LastIndexOf('\t');
            string name = JsonSerializer.Deserialize<string>(line.Substring(0, tab));
            string js = line.Substring(tab + 1);
            var r = NameFilter.Check(name);
            string cs = r == NameFilter.Issue.None ? "" : r == NameFilter.Issue.Word ? "word" : "contact";
            n++;
            if (cs != js) { bad++; Console.WriteLine($"MISMATCH js={js,-7} cs={cs,-7} {line.Substring(0, tab)}"); }
        }
        Console.WriteLine($"parity: {n - bad}/{n} same ({NameFilter.WordCount} words)");
        return bad == 0 ? 0 : 1;
    }
}
