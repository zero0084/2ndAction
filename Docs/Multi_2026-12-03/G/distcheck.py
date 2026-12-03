# 依頼G: 各端末の NATRESULT の shown(画面左上/RESULT の距離 = HudDistanceExact)が順位表の自分の行と同じか、順位表が全端末で同じか
import re,sys,glob,os
D=sys.argv[1]; rows=set(); ok=True; exc=0
for f in sorted(glob.glob(D+'/p*_*.log')):
    t=open(f,encoding='utf-8',errors='replace').read()
    s=re.findall(r'SUMMARY reason=(.*?) role=(\w+) exceptions=(\d+)',t); exc+=int(s[-1][2]) if s else 0
    n=re.findall(r'NATRESULT .*?me=P(\d+) kind=(\S+).*?dist=([\d.]+) hud=([\d.]+).*?vs=(\S+).*?rows=\[([^\]]*)\]',t)
    seg=len(re.findall(r'boss segment closed',t))
    if not n: print(os.path.basename(f), s[-1] if s else 'NO SUMMARY', 'NO NATRESULT'); ok=False
    for pn,kind,dist,hud,vs,r in n:
        rows.add(r); mine=re.search(r'P%s:\w+:([\d.]+)/([\d.]+)'%pn,r)
        match = (mine and abs(float(mine.group(2))-float(hud))<0.05) if kind.startswith('versus') else None
        if match is False or (kind.startswith('versus') and not mine): ok=False
        print(os.path.basename(f), s[-1] if s else 'NO SUMMARY', f'P{pn} {kind} {vs} progress={dist} shown={hud} table={mine.group(2) if mine else "?"} match={match} bossSegs={seg}')
print('tables identical across devices:', len(rows)==1, '| shown==table:', ok, '| exceptions:', exc)
