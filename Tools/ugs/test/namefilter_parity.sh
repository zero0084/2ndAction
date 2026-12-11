#!/bin/bash
# JS(サーバー)と C#(アプリ)のコードネームのフィルターの判定が同じか照合する(2026-12-11)
set -e
cd "$(dirname "$0")/namefilter_parity"
node ../../moderation/sync_filter_cs.js --check
OUT="${TEMP:-/tmp}/omm_namefilter_corpus.tsv"
node corpus.js "$OUT"
dotnet run -c Release --project parity.csproj -- "$OUT"
