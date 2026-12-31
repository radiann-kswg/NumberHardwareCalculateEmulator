#!/usr/bin/env bash
# Unity をバッチで動かす。使い方: tools/unity.sh test | build
# CPU を占有しないよう、優先度を下げて使うコアを絞る。
cd "$(dirname "$0")/.." || exit 1
unity="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.3.25f1/Editor/Unity.exe}"
mkdir -p Logs
case "$1" in
  test) set -- -runTests -testPlatform EditMode -testResults Logs/tests.xml ;;
  build) set -- -quit -buildTarget WebGL -executeMethod NumberHardware.WebBuild.Run ;;
  *) echo "test か build を指定する" >&2; exit 2 ;;
esac
# 子プロセス（IL2CPP や wasm のコンパイル）にも引き継がれるように、このシェル自身を先頭の 4 スレッドに限る
powershell.exe -NoProfile -Command "(Get-Process -Id $(cat /proc/$$/winpid)).ProcessorAffinity = 0xF"
nice -n 19 "$unity" -batchmode -projectPath "$(cygpath -w "$PWD")" -logFile Logs/batch.log -job-worker-count 1 "$@"
code=$?
grep -hE "error CS|Exception:|warning CS|Build result" Logs/batch.log | sort -u | head -40
[ -f Logs/tests.xml ] && [ "$3" = EditMode ] && grep -oE '<test-run [^>]*' Logs/tests.xml | grep -oE '(total|passed|failed|skipped)="[0-9]+"' | tr '\n' ' '
exit $code
