#!/bin/bash
# Biên dịch + chạy kiểm thử logic trận đấu ngoài Unity, bằng Roslyn và .NET đi kèm Unity 6000.5.6f1 (không cần mở Unity).
set -e
cd "$(dirname "$0")/../.."
U=/Applications/Unity/Hub/Editor/6000.5.6f1/Unity.app/Contents/Resources/Scripting
R=$U/DotNetSdk
REF=$R/packs/Microsoft.NETCore.App.Ref/8.0.21/ref/net8.0
OUT=${TMPDIR:-/tmp}/rune_battle_tests
mkdir -p "$OUT"
REFS=""
for f in "$REF"/*.dll; do REFS="$REFS -r:$f"; done
"$R/dotnet" "$R/sdk/8.0.318/Roslyn/bincore/csc.dll" -nologo -nowarn:1701,1702,0169,0414,0649,0618,0067,8632 -langversion:9.0 \
  -target:exe -out:"$OUT/BattleTests.dll" -nostdlib+ $REFS \
  -r:"$U/Managed/UnityEngine/UnityEngine.CoreModule.dll" -r:"$U/Managed/UnityEngine/UnityEngine.JSONSerializeModule.dll" \
  Tools/battle_tests/BattleTests.cs Assets/Scripts/AI/Glyphs.cs Assets/Scripts/Battle/GameConfig.cs \
  Assets/Scripts/Battle/BattleSession.cs Assets/Scripts/Data/QuestionData.cs Assets/Scripts/Data/Storage.cs Assets/Scripts/Data/CharacterCatalog.cs
cp "$U/Managed/UnityEngine/UnityEngine.CoreModule.dll" "$U/Managed/UnityEngine/UnityEngine.JSONSerializeModule.dll" "$OUT/"
cat > "$OUT/BattleTests.runtimeconfig.json" <<JSON
{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.21"}}}
JSON
"$R/dotnet" "$OUT/BattleTests.dll"
