#!/bin/sh
# 규칙 엔진 시험. balance를 붙이면 AI끼리 싸운 승률을, watch를 붙이면 한 판의 흐름을, world를 붙이면 모든 나라를 AI에게 맡긴 천하를 보여 준다. 따로 설치한 .NET 10 SDK가 없으면 Unity 안에 든 것을 쓴다.
set -eu
cd "$(dirname "$0")"
sdk=$(command -v dotnet || true)
if [ -z "$sdk" ]; then
  for candidate in /Applications/Unity/Hub/Editor/*/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet; do
    [ -x "$candidate" ] && sdk=$candidate
  done
fi
[ -n "$sdk" ] || { echo ".NET SDK를 찾지 못했습니다." >&2; exit 1; }
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_HOME="$PWD/obj"
"$sdk" build -v quiet -c Release Sam11.CoreTests.csproj
exec "$sdk" bin/Release/net10.0/Sam11.CoreTests.dll "$@"
