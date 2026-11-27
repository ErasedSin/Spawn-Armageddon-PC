# Spawn: Armageddon — PC

A native PC port of **Spawn: Armageddon** (GameCube, USA, `GPWEAF`), made by static recompilation: the game's PowerPC code is translated to C++ and built as a Windows program. No emulator.

**This repository has no game code and no game files.** To play you need your own copy of the game (ISO or GCM).

[Português abaixo](#português)

## Features

- D3D11 renderer for the GX graphics: internal resolution up to 4K, 16:9 widescreen, anisotropic filtering, optional 60 FPS in-between frames.
- Sound through XAudio2 (the AX microcode in high-level emulation), with an adjustable buffer.
- XInput controllers and keyboard, remappable, with rumble.
- Memory card saves.
- A launcher (green and black, Portuguese/English) for all the settings.

## Building

Windows, with Visual Studio 2022 Build Tools (C++), CMake, Ninja and LLVM/clang-cl.

1. Clone with the submodule, then apply our changes to gcrecomp:
   ```
   git clone --recursive https://github.com/ErasedSin/Spawn-Armageddon-PC
   cd Spawn-Armageddon-PC
   git -C gcrecomp apply ../patches/gcrecomp.patch
   ```
2. Extract your disc into `disc\` (in Dolphin: right-click the game, Properties, Filesystem, Extract Entire Disc), so that `disc\sys\main.dol` exists.
3. Build the recompiler (`gcrecomp\build`, target `gcrecomp_recompiler`) and generate the game code with `regen.sh`. It goes to `spawn\recompiled\` and stays on your PC.
4. Build the game in `spawn\` with clang-cl (`build_pgo.bat` builds with profile-guided optimization, which is the fastest).
5. Build the launcher with `launcher\build.ps1`, and the player folder with `launcher\package.ps1`.

The scripts use the paths of the PC this was made on (`C:\dev\spawn-native`); adjust them to yours.

## Credits and license

- [gcrecomp](https://github.com/sp00nznet/gcrecomp) and [ikaruga](https://github.com/sp00nznet/ikaruga) by sp00nznet (MIT): the recompiler and the base of the `spawn\` runtime. Our changes to gcrecomp are in `patches\gcrecomp.patch`.
- Our code is MIT as well (`LICENSE`).
- Fan project, not affiliated with Namco or Todd McFarlane Productions. Spawn is a trademark of Todd McFarlane Productions.

---

## Português

Port nativo para PC do **Spawn: Armageddon** (GameCube, EUA, `GPWEAF`), feito por recompilação estática: o código PowerPC do jogo é traduzido para C++ e compilado como programa do Windows. Sem emulador.

**Este repositório não tem código nem arquivos do jogo.** Para jogar é preciso a sua própria cópia (ISO ou GCM).

- Renderizador D3D11: resolução interna até 4K, widescreen 16:9, filtro anisotrópico e 60 FPS com quadros intermediários (opcional).
- Som pelo XAudio2, com folga ajustável.
- Controle (XInput) e teclado com remapeamento e vibração.
- Saves no memory card.
- Launcher em português e inglês.

Para compilar, siga os passos em inglês acima. O código gerado do jogo (`spawn\recompiled\`) e o disco ficam só no seu PC.

Projeto de fãs, sem ligação com a Namco ou a Todd McFarlane Productions.
