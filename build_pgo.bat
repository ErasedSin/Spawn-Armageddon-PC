@echo off
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" >nul 2>nul
set PATH=C:\Program Files\LLVM\bin;%PATH%
set RT=C:/Program Files/LLVM/lib/clang/23/lib/windows/clang_rt.profile-x86_64.lib
cd /d C:\dev\spawn-native\spawn
set STAGE=%1
if "%STAGE%"=="gen" (
  if not exist build-pgo-gen\build.ninja (
    cmake -S . -B build-pgo-gen -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=clang-cl -DCMAKE_CXX_COMPILER=clang-cl -DCMAKE_LINKER=lld-link "-DCMAKE_CXX_FLAGS_RELEASE=/O2 /Ob2 /DNDEBUG -march=native -Wno-everything -fprofile-instr-generate -DGC_PGO_GEN" "-DCMAKE_C_FLAGS_RELEASE=/O2 /DNDEBUG -Wno-everything -fprofile-instr-generate" "-DCMAKE_EXE_LINKER_FLAGS=\"%RT%\"" || exit /b 1
  )
  cmake --build build-pgo-gen --target ik_launcher -- -j4 2>&1 | findstr /i /c:"error" /c:"FAILED" /c:"Linking CXX executable"
)
if "%STAGE%"=="use" (
  llvm-profdata merge -output=C:/dev/spawn-native/spawn/build-pgo-gen/spawn.profdata C:/dev/spawn-native/spawn/build-pgo-gen/spawn.profraw || exit /b 1
  if not exist build-pgo\build.ninja (
    cmake -S . -B build-pgo -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=clang-cl -DCMAKE_CXX_COMPILER=clang-cl -DCMAKE_LINKER=lld-link "-DCMAKE_CXX_FLAGS_RELEASE=/O2 /Ob2 /DNDEBUG -march=native -Wno-everything -fprofile-instr-use=C:/dev/spawn-native/spawn/build-pgo-gen/spawn.profdata" "-DCMAKE_C_FLAGS_RELEASE=/O2 /DNDEBUG -Wno-everything" || exit /b 1
  )
  cmake --build build-pgo --target ik_launcher -- -j4 2>&1 | findstr /i /c:"error" /c:"FAILED" /c:"Linking CXX executable"
)
