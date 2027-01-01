#!/bin/sh
# Mac용 확대 입력 플러그인을 만든다. zoom.m을 고쳤을 때만 돌린다.
set -eu
cd "$(dirname "$0")"
clang -dynamiclib -fobjc-arc -O2 -arch arm64 -arch x86_64 -mmacosx-version-min=12.0 -framework AppKit \
  -install_name @rpath/Sam11Zoom.dylib -o ../Assets/Plugins/macOS/Sam11Zoom.dylib zoom.m
