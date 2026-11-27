// =============================================================================
// Spawn Static Recompilation - Main Launcher
//
// "I... I'M GOING IN!"
//
// Entry point for the recompiled game. Initializes the runtime, mounts the
// disc image, brings up GX/audio/input via gcrecomp, then jumps into the
// recompiled DOL.
// =============================================================================

#include "ikaruga/runtime.h"
#include "gcrecomp/interrupts.h"
#include "gcrecomp/settings.h"
#include "gcrecomp/exi.h"
#include "gcrecomp/gx/fifo_gpu.h"
#include "ikaruga/dol.h"
#include "ikaruga/gx/gx.h"
#include "ikaruga/audio/audio.h"
#include "ikaruga/input/input.h"
#include <atomic>
#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <filesystem>
#include <string>
#include <algorithm>
#include <thread>
#include <unordered_map>
#include <vector>

#ifdef _WIN32
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include <mmsystem.h>
#include <fcntl.h>
#include <io.h>
#include <shellapi.h>
#include <string>
#pragma comment(lib, "winmm.lib")
#pragma comment(lib, "shell32.lib")
#endif

#ifdef IK_HAS_RECOMPILED
extern void register_recompiled_functions(ikaruga::FuncTable& table);
void spawn_register_hooks();
#endif

using namespace ikaruga;

// Written as spawn.ini in the game folder the first time the game runs.
static const char kDefaultSettings[] =
    "; Spawn: Armageddon - configuracoes. Apague este arquivo para voltar aos padroes.\n"
    "; O launcher (Spawn.exe) grava este arquivo; da para editar a mao tambem.\n"
    "\n"
    "[game]\n"
    "; Caminho do ISO do jogo (GameCube, USA, GPWEAF). Vazio = spawn.iso nesta pasta.\n"
    "iso =\n"
    "\n"
    "[video]\n"
    "; Resolucao interna: native (480p do console), 720, 1080, 1440 ou 2160 (4K).\n"
    "resolution = 1080\n"
    "; 16:9 com a camera 3D mais larga (0 = 4:3 do console).\n"
    "widescreen = 1\n"
    "; Tela cheia ao abrir (F11 ou Alt+Enter alternam; Esc sai da tela cheia).\n"
    "fullscreen = 0\n"
    "vsync = 0\n"
    "; 60 FPS na imagem: desenha um quadro intermediario entre dois do jogo (a logica continua em 30).\n"
    "; Experimental; pesa mais na placa de video.\n"
    "frame_interpolation = 0\n"
    "; Filtro anisotropico: 0 (desligado), 2, 4, 8 ou 16. Deixa nitidas as texturas vistas de lado.\n"
    "anisotropy = 4\n"
    "\n"
    "[audio]\n"
    "; Volume de 0 a 100.\n"
    "volume = 100\n"
    "; 0 = sem som quando a janela do jogo nao esta em foco.\n"
    "background_audio = 1\n"
    "; Folga de audio em ms (10 a 180). Mais alto = menos falhas quando o FPS cai, com o som um pouco atrasado.\n"
    "buffer_ms = 60\n"
    "\n"
    "[keyboard]\n"
    "; Teclas: letras, numeros, Space, Enter, Tab, Shift, LShift, Ctrl, Alt, Up, Down,\n"
    "; Left, Right, F1-F12, Num0-Num9, Mouse1-Mouse3. Varias teclas com |, ex.: A = Space|J\n"
    "a = Space\n"
    "b = LShift\n"
    "x = E\n"
    "y = Q\n"
    "z = R\n"
    "l = F\n"
    "r = Tab\n"
    "start = Enter\n"
    "stick_up = W\n"
    "stick_down = S\n"
    "stick_left = A\n"
    "stick_right = D\n"
    "c_up = Up\n"
    "c_down = Down\n"
    "c_left = Left\n"
    "c_right = Right\n"
    "dpad_up = 1\n"
    "dpad_down = 2\n"
    "dpad_left = 3\n"
    "dpad_right = 4\n"
    "; Forca do analogico no teclado (0.1 a 1).\n"
    "stick_strength = 1\n"
    "\n"
    "[controller]\n"
    "; Botoes do controle (Xbox/XInput): A B X Y LB RB LT RT Back Start LS RS DUp DDown DLeft DRight.\n"
    "a = A\n"
    "b = B\n"
    "x = X\n"
    "y = Y\n"
    "z = RB\n"
    "l = LT\n"
    "r = RT\n"
    "start = Start\n"
    "dpad_up = DUp\n"
    "dpad_down = DDown\n"
    "dpad_left = DLeft\n"
    "dpad_right = DRight\n"
    "; Analogicos: LStick ou RStick.\n"
    "main_stick = LStick\n"
    "c_stick = RStick\n"
    "; Zona morta (0 a 0.9), sensibilidade (0.2 a 2; 1 = alcance de um controle de GameCube)\n"
    "; e curva (1 = linear; acima de 1 = mais precisao no comeco do curso).\n"
    "deadzone = 0.12\n"
    "sensitivity = 1\n"
    "curve = 1\n"
    "invert_x = 0\n"
    "invert_y = 0\n"
    "c_deadzone = 0.12\n"
    "c_sensitivity = 1\n"
    "c_curve = 1\n"
    "c_invert_x = 0\n"
    "c_invert_y = 0\n"
    "; Quanto o gatilho (LT/RT) precisa descer para valer como clique de L/R (0.05 a 1).\n"
    "trigger_threshold = 0.85\n"
    "rumble = 1\n"
    "rumble_strength = 0.7\n"
    "; Controle usado: auto (o primeiro conectado) ou 1 a 4.\n"
    "slot = auto\n";

static const uint32_t WINDOW_WIDTH  = 1280;
static const uint32_t WINDOW_HEIGHT = 720;

// =============================================================================
// DOL Information (extracted from GPWEAF main.dol)
//
// Game ID:        GPWEAF (NTSC-U, Atari)
// Entry point:    0x80003140
// Text sections:  2 (T0: 0x80003100  T1: 0x80005600)
// Data sections:  6 (D0..D5)
// BSS:            0x8016B380 (size 0xBAA44, 746.6 KB)
// Total DOL size: 1.42 MB (1,489,152 bytes)
//
// SDA bases (extracted from __init_registers @ 0x80003278):
//   r1  = 0x80235DC8  (initial stack)
//   r2  = 0x8022ADA0  (SDA2)
//   r13 = 0x80229D20  (SDA)
// =============================================================================

static const uint32_t DOL_ENTRY_POINT = 0x80003100;
static const uint32_t INITIAL_STACK   = 0x802E53C0;
static const uint32_t SDA_BASE        = 0x802DB140;  // r13
static const uint32_t SDA2_BASE       = 0x802EB140;  // r2

static uint32_t be32(const uint8_t* p) {
    return ((uint32_t)p[0] << 24) | ((uint32_t)p[1] << 16) | ((uint32_t)p[2] << 8) | p[3];
}

// Loads the DOL that starts at byte `base` of fp: main.dol itself (base 0)
// or the one inside the disc image (its offset is at 0x420 of the disc
// header).
static bool load_dol_into_memory(FILE* fp, long long base) {
    uint8_t h[0x100];
    if (_fseeki64(fp, base, SEEK_SET) != 0 || fread(h, 1, sizeof(h), fp) != sizeof(h)) return false;
    uint32_t bss_addr = be32(h + 0xD8), bss_size = be32(h + 0xDC);
    if (be32(h + 0xE0) != 0x80003100 || bss_size > 0x01800000) {
        fprintf(stderr, "[Init] the DOL entry point is 0x%08X, not this game's\n", be32(h + 0xE0));
        return false;
    }

    // The header's BSS range spans the small-data sections that sit between
    // .bss and .sbss, so it is cleared first and the sections go on top.
    printf("[Init] Clearing BSS: 0x%08X (%u bytes)\n", bss_addr, bss_size);
    for (uint32_t i = 0; i < bss_size; i++) g_mem.write8(bss_addr + i, 0);

    std::vector<uint8_t> data;
    for (int i = 0; i < 18; i++) {
        uint32_t off = be32(h + 4 * i), addr = be32(h + 0x48 + 4 * i), size = be32(h + 0x90 + 4 * i);
        if (!size) continue;
        data.resize(size);
        if (_fseeki64(fp, base + off, SEEK_SET) != 0 || fread(data.data(), 1, size, fp) != size) return false;
        printf("[Init] Loading %s%d -> 0x%08X (%u bytes)\n", i < 7 ? "text" : "data", i < 7 ? i : i - 7, addr,
               size);
        for (uint32_t j = 0; j < size; j++) g_mem.write8(addr + j, data[j]);
    }
    return true;
}

static bool load_dol_into_memory(const char* dol_path, const char* iso_path) {
    if (FILE* fp = fopen(dol_path, "rb")) {
        bool ok = load_dol_into_memory(fp, 0);
        fclose(fp);
        if (ok) return true;
    }
    FILE* fp = fopen(iso_path, "rb");
    if (!fp) return false;
    uint8_t h[0x440];
    bool ok = fread(h, 1, sizeof(h), fp) == sizeof(h);
    if (ok) {
        printf("[Init] main.dol from the disc image (offset 0x%08X)\n", be32(h + 0x420));
        ok = load_dol_into_memory(fp, be32(h + 0x420));
    }
    fclose(fp);
    return ok;
}

// The game this build was recompiled from, or the reason the file is not
// it: the first 6 bytes of a GameCube disc image are its ID.
static std::string check_disc(const char* iso_path) {
    FILE* fp = fopen(iso_path, "rb");
    if (!fp) return "the file could not be opened";
    char id[7] = {};
    uint8_t magic[4] = {};
    bool ok = fread(id, 1, 6, fp) == 6 && fseek(fp, 0x1C, SEEK_SET) == 0 && fread(magic, 1, 4, fp) == 4;
    fclose(fp);
    if (!ok) return "the file is too short";
    if (be32(magic) != 0xC2339F3D) {
        if (!memcmp(id, "RVZ", 3) || !memcmp(id, "WIA", 3))
            return "it is an RVZ/WIA file; convert it to ISO in Dolphin (right-click > Convert File)";
        return "it is not a GameCube disc image (ISO/GCM)";
    }
    if (strcmp(id, "GPWEAF") != 0) return std::string("it is another game (ID ") + id + ", this needs GPWEAF)";
    return {};
}

#ifdef _WIN32
// argv in the ANSI code page loses characters it has no room for; the
// short (8.3) name of the path has none of them.
static std::string ansi_path(const wchar_t* w) {
    std::wstring path = w;
    wchar_t shortp[MAX_PATH * 2];
    DWORD n = GetShortPathNameW(w, shortp, MAX_PATH * 2);
    if (n > 0 && n < MAX_PATH * 2) path = shortp;
    int len = WideCharToMultiByte(CP_ACP, 0, path.c_str(), -1, nullptr, 0, nullptr, nullptr);
    std::string out(len > 0 ? len - 1 : 0, '\0');
    if (len > 1) WideCharToMultiByte(CP_ACP, 0, path.c_str(), -1, out.data(), len, nullptr, nullptr);
    return out;
}

static std::string utf8_to_ansi_path(const std::string& s) {
    int len = MultiByteToWideChar(CP_UTF8, 0, s.c_str(), -1, nullptr, 0);
    if (len <= 0) return s;
    std::wstring w(len - 1, L'\0');
    MultiByteToWideChar(CP_UTF8, 0, s.c_str(), -1, w.data(), len);
    return ansi_path(w.c_str());
}
#endif

static void fatal_box(const std::string& text) {
    fprintf(stderr, "[FATAL] %s\n", text.c_str());
    MessageBoxA(nullptr, text.c_str(), "Spawn: Armageddon", MB_ICONERROR);
}

namespace gcrecomp { extern uint64_t g_fifo_bytes; uint32_t trace_last(int back); extern std::atomic<uint64_t> g_last_tick_us; }

#ifdef GC_PGO_GEN
// Instrumented build for profile-guided optimization: the game never exits
// on its own, so after GC_PGO_DUMP_SECS seconds the counters are written
// and the process ends.
extern "C" int __llvm_profile_write_file(void);
static void start_pgo_dump() {
    const char* s = getenv("GC_PGO_DUMP_SECS");
    if (!s) return;
    int secs = atoi(s);
    std::thread([secs] {
        std::this_thread::sleep_for(std::chrono::seconds(secs));
        int r = __llvm_profile_write_file();
        printf("[PGO] profile written (%d)\n", r);
        fflush(stdout);
        TerminateProcess(GetCurrentProcess(), 0);
    }).detach();
}
#endif

#ifdef _WIN32
// The session log goes through a pipe of our own, with a large buffer and a
// thread that passes it on. A printf then no longer waits for whoever reads
// the output (the launcher), which used to hold up the game, and its sound,
// for up to a few hundred ms.
static HANDLE g_log_pipe = nullptr;

static void start_log_relay() {
    // A copy of the real output: _dup2 below closes the original.
    HANDLE std_out = GetStdHandle(STD_OUTPUT_HANDLE), real = nullptr;
    if (!std_out || std_out == INVALID_HANDLE_VALUE ||
        !DuplicateHandle(GetCurrentProcess(), std_out, GetCurrentProcess(), &real, 0, FALSE, DUPLICATE_SAME_ACCESS))
        return;
    HANDLE rd = nullptr, wr = nullptr;
    if (!CreatePipe(&rd, &wr, nullptr, 1 << 20)) {
        CloseHandle(real);
        return;
    }
    int fd = _open_osfhandle((intptr_t)wr, _O_WRONLY | _O_TEXT);
    if (fd < 0 || _dup2(fd, 1) != 0) {
        CloseHandle(rd);
        CloseHandle(real);
        if (fd >= 0) _close(fd);
        else CloseHandle(wr);
        return;
    }
    _close(fd);
    SetStdHandle(STD_OUTPUT_HANDLE, (HANDLE)_get_osfhandle(1));
    g_log_pipe = rd;
    std::thread([rd, real] {
        static char buf[65536];
        DWORD n = 0;
        while (ReadFile(rd, buf, sizeof(buf), &n, nullptr) && n) {
            DWORD done = 0;
            WriteFile(real, buf, n, &done, nullptr);
        }
    }).detach();
}

// Lets the relay pass on what is still in the pipe (before a crash or exit).
static void drain_log() {
    if (!g_log_pipe) return;
    for (int i = 0; i < 50; ++i) {
        DWORD avail = 0;
        if (!PeekNamedPipe(g_log_pipe, nullptr, 0, nullptr, &avail, nullptr) || !avail) break;
        Sleep(10);
    }
}
#endif

int main(int argc, char* argv[]) {
#ifdef GC_PGO_GEN
    start_pgo_dump();
#endif
    // The launcher keeps the output as the session log; unbuffered, the
    // last lines before a crash are in it too.
    setvbuf(stdout, nullptr, _IONBF, 0);
#ifdef _WIN32
    start_log_relay();
    atexit(drain_log);
#endif
    printf("=============================================================\n");
    printf(" Spawn - Static Recompilation\n");
    printf(" Game ID: GPWEAF (NTSC-U)\n");
    printf(" Entry Point: 0x%08X\n", DOL_ENTRY_POINT);
    printf(" SDA base:  0x%08X   SDA2 base: 0x%08X\n", SDA_BASE, SDA2_BASE);
    printf("=============================================================\n\n");

    // ---- Initialize runtime ----
    if (!runtime_init()) {
        fprintf(stderr, "[FATAL] Runtime initialization failed!\n");
        return 1;
    }

    // ---- Set initial stack + SDA bases (Metrowerks __init_registers convention) ----
    g_ctx.r[1]  = INITIAL_STACK;
    g_ctx.r[2]  = SDA2_BASE;
    g_ctx.r[13] = SDA_BASE;
    printf("[Init] r1  (stack)  = 0x%08X\n", INITIAL_STACK);
    printf("[Init] r2  (SDA2)   = 0x%08X\n", SDA2_BASE);
    printf("[Init] r13 (SDA)    = 0x%08X\n", SDA_BASE);

    // main.dol, spawn.iso and shader_cache sit next to the exe or in the
    // folder above it (build-*/ik_launcher.exe), so the exe works from that
    // folder whatever the current directory was.
    // The game folder (spawn.ini, shader_cache, memory card) is the exe's
    // own, or the one above it when that is where main.dol or spawn.ini is
    // (the development layout, build-*/ik_launcher.exe).
    std::string iso_arg;
    {
        int wargc = 0;
        wchar_t** wargv = CommandLineToArgvW(GetCommandLineW(), &wargc);
        if (wargv && wargc > 1) {
            std::error_code ec;
            std::filesystem::path abs = std::filesystem::absolute(wargv[1], ec);
            iso_arg = ansi_path(ec ? wargv[1] : abs.c_str());
        }
        if (wargv) LocalFree(wargv);
        wchar_t exe[MAX_PATH];
        DWORD n = GetModuleFileNameW(nullptr, exe, MAX_PATH);
        if (n > 0 && n < MAX_PATH) {
            std::filesystem::path own = std::filesystem::path(exe).parent_path(), dir = own;
            std::error_code ec;
            for (int up = 0; up < 2 && !dir.empty(); up++, dir = dir.parent_path()) {
                if (std::filesystem::exists(dir / "main.dol", ec) || std::filesystem::exists(dir / "spawn.ini", ec)) {
                    own = dir;
                    break;
                }
            }
            std::filesystem::current_path(own, ec);
        }
    }

    gcrecomp::settings::load("spawn.ini", kDefaultSettings);
    gcrecomp::exi::set_memory_card_path("memcard_a.raw");

    // ---- Mount disc image ----
    // The command line wins, then [game] iso in spawn.ini (UTF-8), then
    // spawn.iso in the game folder.
    std::string iso = iso_arg;
    if (iso.empty()) {
        std::string from_ini = gcrecomp::settings::get("game.iso");
        if (!from_ini.empty()) iso = utf8_to_ansi_path(from_ini);
    }
    if (iso.empty()) iso = "spawn.iso";
    const char* iso_path = iso.c_str();
    {
        std::string why = check_disc(iso_path);
        if (!why.empty()) {
            fatal_box("The game disc could not be used (" + iso + "): " + why +
                      ".\n\nChoose your copy of Spawn: Armageddon (GameCube, USA) in the launcher.");
            return 1;
        }
    }

    printf("[Init] Mounting disc image: %s\n", iso_path);
    if (!gcrecomp::mount_disc_image(iso_path, &g_mem)) {
        fatal_box("The disc image could not be mounted: " + iso);
        return 1;
    }

    // ---- Load DOL sections into emulated memory ----
    if (!load_dol_into_memory("main.dol", iso_path)) {
        fatal_box("The game's code (main.dol) could not be read from the disc image.");
        return 1;
    }

#ifdef IK_HAS_RECOMPILED
    // ---- Register recompiled functions ----
    printf("[Init] Registering recompiled functions...\n");
    register_recompiled_functions(g_func_table);
    spawn_register_hooks();
    printf("[Init] %zu functions in table\n", g_func_table.table.size());
#else
    printf("[Init] No recompiled code linked yet — run gcrecomp_recompiler first.\n");
#endif

    // ---- Initialize graphics ----
    printf("[Init] Initializing GX graphics (D3D11)...\n");
    if (gcrecomp::fifo::init(WINDOW_WIDTH, WINDOW_HEIGHT)) {
        // The GX commands run on a thread of their own unless
        // GC_SINGLE_CORE is set (everything on the game's thread).
        // GC_AFFINITY=<game mask>:<gx mask> (hex) pins the two threads, so
        // that on a two-core CPU with hyper-threading they do not share a
        // core.
        // Without it, a CPU with 4 or more logical processors gets the game
        // on processor 0 and the GX thread on processor 2 (another core when
        // hyper-threading pairs 0-1 and 2-3); GC_AFFINITY=0 turns it off.
        uintptr_t game_mask = 0, gx_mask = 0;
        const char* a = getenv("GC_AFFINITY");
        SYSTEM_INFO si;
        GetSystemInfo(&si);
        if (!a && si.dwNumberOfProcessors >= 4 && !getenv("GC_SINGLE_CORE")) a = "1:4";
        if (a) {
            game_mask = (uintptr_t)strtoull(a, nullptr, 16);
            if (const char* c = strchr(a, ':')) gx_mask = (uintptr_t)strtoull(c + 1, nullptr, 16);
            if (game_mask) SetThreadAffinityMask(GetCurrentThread(), game_mask);
            printf("[Init] thread affinity: game %llx, GX %llx\n", (unsigned long long)game_mask,
                   (unsigned long long)gx_mask);
        }
        if (getenv("GC_SINGLE_CORE")) {
            gcrecomp::g_fifo_sink = gcrecomp::fifo::write_pipe;
        } else {
            gcrecomp::fifo::start_thread(gx_mask);
            gcrecomp::g_fifo_sink = gcrecomp::fifo::submit;
            gcrecomp::g_vblank_hook = gcrecomp::fifo::pump_messages;
        }
    }
    else
        fprintf(stderr, "[WARN] GX FIFO renderer failed to start; running headless\n");

    // ---- Initialize audio ----
    printf("[Init] Initializing audio (XAudio2)...\n");
    if (!audio::audio_init(32000, 2)) {
        fprintf(stderr, "[WARN] Audio initialization failed — running silent\n");
    }

    // ---- Initialize input ----
    printf("[Init] Initializing input...\n");
    input::input_init();

#ifdef IK_HAS_RECOMPILED
    // ---- Catch silent SEH crashes; dump the trace ring so we can see
    //      which recompiled function we were inside when it AV'd. ----
#ifdef _WIN32
    SetUnhandledExceptionFilter([](EXCEPTION_POINTERS* ep) -> LONG {
        auto* r = ep->ExceptionRecord;
        fprintf(stderr,
                "\n[CRASH] code=0x%08lX  at host RIP=0x%p  param0=0x%llX  param1=0x%llX\n",
                r->ExceptionCode, r->ExceptionAddress,
                (unsigned long long)(r->NumberParameters > 0 ? r->ExceptionInformation[0] : 0),
                (unsigned long long)(r->NumberParameters > 1 ? r->ExceptionInformation[1] : 0));
        fflush(stderr);
        gcrecomp::trace_dump_recent(40);
        drain_log();
        return EXCEPTION_CONTINUE_SEARCH;
    });
#endif

    // ---- Watchdog: every 3s, dump a histogram of the most-called
    //      recompiled functions in the last ~4k entries. This is how
    //      we identify the loop we're stuck in. ----
    std::atomic<bool> watchdog_stop{false};
    std::thread watchdog([&watchdog_stop]() {
        using namespace std::chrono;
        if (!getenv("GC_WATCHDOG")) return;
        auto last_pos = gcrecomp::g_trace_ring.pos.load();
        // GC_WATCHDOG=stall: quiet until the game stops sending graphics
        // for two ticks in a row, then a few full dumps.
        const bool stall_only = std::string(getenv("GC_WATCHDOG")) == "stall";
        uint64_t last_fifo = 0;
        int still = 0;
        while (!watchdog_stop.load()) {
            std::this_thread::sleep_for(seconds(3));
            if (watchdog_stop.load()) break;
            uint64_t fifo_now = gcrecomp::g_fifo_bytes;
            still = fifo_now == last_fifo ? still + 1 : 0;
            last_fifo = fifo_now;
            if (stall_only && (still < 2 || still > 4)) continue;
            auto pos = gcrecomp::g_trace_ring.pos.load();
            uint64_t delta = pos - last_pos;
            last_pos = pos;
            printf("\n[Watchdog] +%llu function entries since last tick (total %llu)\n",
                   (unsigned long long)delta, (unsigned long long)pos);
            if (pos > 0) {
                uint32_t last_func = gcrecomp::g_trace_ring.entries[(pos - 1) & (gcrecomp::TraceRing::SIZE - 1)];
                printf("[Watchdog] last function entered: func_%08X\n", last_func);
            }
            if (delta == 0) {
                gcrecomp::trace_dump_recent(8);
                // Live CPU state — note these reads race with the main thread,
                // but for diagnosing a stuck loop we just need an approximate
                // snapshot.
                auto& c = gcrecomp::g_ctx;
                printf("[Watchdog] cpu state (racy): r0=0x%08X r3=0x%08X r4=0x%08X "
                       "r5=0x%08X r6=0x%08X ctr=0x%08X lr=0x%08X\n",
                       c.r[0], c.r[3], c.r[4], c.r[5], c.r[6], c.ctr, c.lr);
            } else {
                gcrecomp::trace_dump_summary();
            }
            {
                auto& m = gcrecomp::g_mem;
                const uint32_t sda = 0x802DB140;
                printf("[OS] ctx=0x%08X thread=0x%08X default_ctx=0x%08X resched_off=%d runq=0x%08X\n",
                       m.read32(0x800000D4), m.read32(0x800000E4), m.read32(0x800000D8),
                       (int)m.read32(sda - 30992), m.read32(sda - 31000));
                uint32_t th = m.read32(0x800000E4);
                if (th >= 0x80000000 && th < 0x81800000)
                    printf("[OS] thread state=%u prio=%d srr0=0x%08X\n",
                           m.read16(th + 712), (int)m.read32(th + 720), m.read32(th + 0x198));
                gcrecomp::PPCContext* rc = gcrecomp::g_current_ctx;
                auto hw = [&](uint32_t a) {
                    const uint8_t* p = m.hw_regs + (a - gcrecomp::Memory::HW_REG_BASE);
                    return ((uint32_t)p[0] << 24) | ((uint32_t)p[1] << 16) | ((uint32_t)p[2] << 8) | p[3];
                };
                printf("[HW] DISR=0x%08X DICR=0x%08X PIcause=0x%08X PImask=0x%08X pending=0x%08X msr=0x%08X inside=%d\n",
                       hw(0xCC006000), hw(0xCC00601C), hw(0xCC003000), hw(0xCC003004),
                       gcrecomp::g_interrupts.pending.load(), rc->msr, (int)gcrecomp::g_interrupts.inside_handler);
                uint32_t sp = rc->r[1];
                printf("[GX] FIFO bytes so far: %llu\n", (unsigned long long)gcrecomp::g_fifo_bytes);
                static uint64_t last_ops = 0;
                uint64_t ops = m.fast_ops;
                printf("[CPU] %llu memory accesses since the last tick (0 = the CPU thread is blocked in host code)\n",
                       (unsigned long long)(ops - last_ops));
                last_ops = ops;
                // The game's buffered file reader: 240-byte slots from
                // 0x802C3610 (+4 file offset, +12 bytes left, +16 asked,
                // +20 flags, +32 buffered, DVDFileInfo at +48).
                for (int i = 0; i < 8; i++) {
                    uint32_t b = 0x802C3610 + i * 240;
                    uint32_t fl = m.read32(b + 20);
                    if (!fl && !m.read32(b + 12)) continue;
                    printf("[Reader] %d: off=%08X left=%08X asked=%08X flags=%08X +24=%08X +28=%08X buf=%08X "
                           "err=%08X file start=%08X len=%08X\n",
                           i, m.read32(b + 4), m.read32(b + 12), m.read32(b + 16), fl, m.read32(b + 24),
                           m.read32(b + 28), m.read32(b + 32), m.read32(b + 40), m.read32(b + 48 + 0x30),
                           m.read32(b + 48 + 0x34));
                }
                printf("[Stack] lr=0x%08X", rc->lr);
                for (int i = 0; i < 12 && sp >= 0x80000000 && sp < 0x81800000; i++) {
                    uint32_t back = m.read32(sp);
                    if (back <= sp || back >= 0x81800000) break;
                    printf(" 0x%08X", m.read32(back + 4));
                    sp = back;
                }
                printf("\n");
            }
        }
    });

    // Recording every function entry costs an atomic add per guest call, so
    // it is on only for debugging (GC_TRACE) or profiling (GC_PROFILE).
    // GC_PROFILE samples the last function entered every 0.5 ms and prints
    // the most frequent ones every 15 s.
    bool profile = getenv("GC_PROFILE") != nullptr;
    if (profile || getenv("GC_TRACE")) gcrecomp::trace_set_enabled(true);
    if (profile) {
        std::thread([] {
            std::unordered_map<uint32_t, uint32_t> hist;
            uint32_t total = 0;
            auto next = std::chrono::steady_clock::now() + std::chrono::seconds(15);
            for (;;) {
                std::this_thread::sleep_for(std::chrono::microseconds(500));
                hist[gcrecomp::trace_last(0)]++;
                total++;
                if (std::chrono::steady_clock::now() < next) continue;
                next += std::chrono::seconds(15);
                std::vector<std::pair<uint32_t, uint32_t>> top(hist.begin(), hist.end());
                std::sort(top.begin(), top.end(), [](auto& a, auto& b) { return a.second > b.second; });
                printf("[Profile] %u samples:", total);
                for (size_t i = 0; i < top.size() && i < 20; i++)
                    printf(" %08X=%.1f%%", top[i].first, 100.0 * top[i].second / total);
                printf("\n");
                fflush(stdout);
                hist.clear();
                total = 0;
            }
        }).detach();
    }

    // GC_HOST_PROFILE: samples where the game's thread really is (its
    // instruction pointer, every ~1 ms) and maps it to the recompiled
    // function whose host code holds it; time outside the game's code is
    // listed by module.
    // GC_HOST_PROFILE=gaps: only while the game has not polled interrupts
    // for 20 ms (what holds the sound back).
    if (getenv("GC_HOST_PROFILE")) {
        static const bool gaps = strcmp(getenv("GC_HOST_PROFILE"), "gaps") == 0;
        HANDLE self = nullptr;
        DuplicateHandle(GetCurrentProcess(), GetCurrentThread(), GetCurrentProcess(), &self, 0, FALSE,
                        DUPLICATE_SAME_ACCESS);
        std::thread([self] {
            timeBeginPeriod(1);
            std::vector<std::pair<uintptr_t, uint32_t>> funcs;
            for (auto& [guest, host] : g_func_table.table) funcs.emplace_back((uintptr_t)host, guest);
            std::sort(funcs.begin(), funcs.end());
            std::unordered_map<uint32_t, uint32_t> hist;
            std::unordered_map<std::string, uint32_t> mods;
            uint32_t total = 0;
            auto next = std::chrono::steady_clock::now() + std::chrono::seconds(15);
            HMODULE exe = GetModuleHandleW(nullptr);
            for (;;) {
                Sleep(1);
                if (gaps) {
                    uint64_t now = (uint64_t)std::chrono::duration_cast<std::chrono::microseconds>(
                        std::chrono::steady_clock::now().time_since_epoch()).count();
                    uint64_t last = gcrecomp::g_last_tick_us.load(std::memory_order_relaxed);
                    if (!last || now < last + 20000) continue;
                }
                if (SuspendThread(self) == (DWORD)-1) continue;
                CONTEXT c = {};
                c.ContextFlags = gaps ? CONTEXT_FULL : CONTEXT_CONTROL;
                BOOL ok = GetThreadContext(self, &c);
                // In gaps mode, walk out of system code to the first frame in
                // the exe: what called the wait.
                if (ok && gaps) {
                    for (int f = 0; f < 24; ++f) {
                        HMODULE m = nullptr;
                        GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                                           (LPCWSTR)c.Rip, &m);
                        if (m == exe) break;
                        DWORD64 img = 0;
                        PRUNTIME_FUNCTION fn = RtlLookupFunctionEntry(c.Rip, &img, nullptr);
                        if (!fn) {
                            c.Rip = *(DWORD64*)c.Rsp;
                            c.Rsp += 8;
                            continue;
                        }
                        PVOID hd = nullptr;
                        DWORD64 est = 0;
                        RtlVirtualUnwind(UNW_FLAG_NHANDLER, img, c.Rip, fn, &c, &hd, &est, nullptr);
                        if (!c.Rip) break;
                    }
                }
                ResumeThread(self);
                if (!ok) continue;
                total++;
                uintptr_t ip = (uintptr_t)c.Rip;
                HMODULE mod = nullptr;
                GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                                   (LPCWSTR)ip, &mod);
                if (mod == exe) {
                    // The function that holds ip, from the unwind table: a
                    // recompiled one is named by its guest address, any
                    // other by its offset in the exe (look it up in the map
                    // file).
                    DWORD64 image = 0;
                    PRUNTIME_FUNCTION rf = RtlLookupFunctionEntry(ip, &image, nullptr);
                    uintptr_t start = rf ? (uintptr_t)(image + rf->BeginAddress) : ip;
                    auto it = std::lower_bound(funcs.begin(), funcs.end(), std::make_pair(start, 0u));
                    if (it != funcs.end() && it->first == start) hist[it->second]++;
                    else mods["exe+" + std::to_string(start - (uintptr_t)exe)]++;
                } else {
                    char name[MAX_PATH] = "?";
                    if (mod) GetModuleFileNameA(mod, name, MAX_PATH);
                    const char* base = strrchr(name, '\\');
                    mods[base ? base + 1 : name]++;
                }
                if (std::chrono::steady_clock::now() < next) continue;
                next += std::chrono::seconds(15);
                std::vector<std::pair<uint32_t, uint32_t>> top(hist.begin(), hist.end());
                std::sort(top.begin(), top.end(), [](auto& a, auto& b) { return a.second > b.second; });
                printf("[HostProfile] %u samples:", total);
                for (size_t i = 0; i < top.size() && i < 25; i++)
                    printf(" %08X=%.1f%%", top[i].first, 100.0 * top[i].second / total);
                printf("\n[HostProfile] other modules:");
                for (auto& [m, n] : mods) printf(" %s=%.1f%%", m.c_str(), 100.0 * n / total);
                printf("\n");
                fflush(stdout);
                hist.clear();
                mods.clear();
                total = 0;
            }
        }).detach();
    }

    // ---- Jump into the recompiled DOL ----
    printf("\n[Game] Launching Spawn at 0x%08X...\n\n", DOL_ENTRY_POINT);
    fflush(stdout);

    auto entry = g_func_table.lookup(DOL_ENTRY_POINT);
    if (entry) {
        g_ctx.lr = 0;
        entry(&g_ctx, &g_mem);
        printf("\n[Game] Entry point returned.\n");
    } else {
        fprintf(stderr, "[FATAL] Entry point 0x%08X not in function table.\n",
                DOL_ENTRY_POINT);
    }

    watchdog_stop.store(true);
    watchdog.join();
#else
    printf("\n[Game] Build IK_HAS_RECOMPILED to launch the recompiled game.\n");
    printf("[Game] Scaffolding is alive; press any key to exit.\n");
    fflush(stdout);
    getchar();
#endif

    // ---- Cleanup ----
    input::input_shutdown();
    audio::audio_shutdown();
    gcrecomp::fifo::shutdown();
    runtime_shutdown();

    printf("\n[Done] Spawn shutdown complete.\n");
    return 0;
}
