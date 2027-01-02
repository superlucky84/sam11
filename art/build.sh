#!/bin/sh
# 모델을 다시 만든다. 이름을 주면 그 이름으로 시작하는 것만 만든다. 예: art/build.sh city_plain spear
# 깃발 글자까지 다시 그리려면 SAM11_HAN_FONT에 한자 글꼴(OFL) 파일의 경로를 준다.
set -eu
blender=$(command -v blender || echo /Applications/Blender.app/Contents/MacOS/Blender)
exec "$blender" --background --factory-startup --python-exit-code 1 --python "$(dirname "$0")/build.py" -- "$@"
