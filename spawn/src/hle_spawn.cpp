// Native replacements for Spawn: Armageddon (GPWEAF) SDK functions.
// Addresses were found by matching the Dolphin SDK code layout, since the
// game ships without a symbol map.

#include "gcrecomp/runtime.h"
#include "gcrecomp/interrupts.h"
#include "gcrecomp/dsp_ax.h"
#include <cstdlib>
#include <cstring>
#include <string>
#include <cstdio>
#include <unordered_map>
#include <windows.h>

using namespace gcrecomp;

namespace {

constexpr uint32_t kDSPAddTask = 0x80144B60;
constexpr uint32_t kOSSetInterruptHandler = 0x8012FBDC;
constexpr uint32_t kPlayMovie = 0x8000AF24;
constexpr uint32_t kOSDispatchInterrupt = 0x80130068;
constexpr uint32_t kOSPanic = 0x8012F564;

constexpr int16_t kHandlerTableSda = -31072;
constexpr int kInterruptPiVi = 24;

constexpr uint32_t kDSPInsertTask = 0x80145438;
constexpr uint32_t kTaskState = 0x00;
constexpr uint32_t kTaskFlags = 0x08;
constexpr uint32_t kTaskInitCallback = 0x28;
constexpr uint32_t kTaskDoneCallback = 0x30;
constexpr uint32_t kTaskStateRun = 1;
constexpr uint32_t kTaskFlagAttached = 1;

// DSPAddTask(DSPTaskInfo* task): the game's own __DSP_insert_task keeps the
// task list (the DSP interrupt handler needs it later), then, with no DSP
// ROM to boot the microcode, the task is started right away: state RUN and
// its init callback, which is what the handler does on the DSP's first mail.
// From then on the AX microcode is emulated (gcrecomp/dsp_ax.h).
void hle_dsp_add_task(PPCContext* ctx, Memory* mem) {
    uint32_t task = ctx->r[3];
    uint32_t init_cb = mem->read32(task + kTaskInitCallback);
    printf("[HLE] DSPAddTask(0x%08X) init_cb=0x%08X\n", task, init_cb);
    // A task added while AX runs is the memory card unlock (CARD ucode). Like
    // Dolphin's CARD ucode HLE it only has to say it is done: the card
    // accepts any unlock answer. Its init callback mails the DSP (AX ignores
    // those mails) and the done callback goes on with the mount later, as
    // the DSP interrupt would.
    if (dsp::ax_active()) {
        uint32_t done_cb = mem->read32(task + kTaskDoneCallback);
        if (init_cb) {
            uint32_t lr = ctx->lr;
            ctx->r[3] = task;
            g_func_table.call(init_cb, ctx, mem);
            ctx->lr = lr;
        }
        if (done_cb) g_interrupts.defer_call(done_cb, task);
        ctx->r[3] = task;
        return;
    }
    uint32_t saved_lr = ctx->lr;
    ctx->r[3] = task;
    g_func_table.call(kDSPInsertTask, ctx, mem);
    ctx->lr = saved_lr;
    mem->write32(task + kTaskState, kTaskStateRun);
    mem->write32(task + kTaskFlags, kTaskFlagAttached);
    if (!getenv("GC_NO_AX")) dsp::ax_start(mem);
    if (init_cb) {
        uint32_t lr = ctx->lr;
        ctx->r[3] = task;
        g_func_table.call(init_cb, ctx, mem);
        ctx->lr = lr;
    }
    ctx->r[3] = task;
}

// __OSSetInterruptHandler(id, handler): same table write as the game's
// version. Once the VI handler is in, vblank interrupts can start.
void hle_os_set_interrupt_handler(PPCContext* ctx, Memory* mem) {
    int id = (int16_t)ctx->r[3];
    uint32_t handler = ctx->r[4];
    uint32_t table = mem->read32(ctx->r[13] + kHandlerTableSda);
    uint32_t slot = table + (uint32_t)id * 4;
    uint32_t old = mem->read32(slot);
    mem->write32(slot, handler);
    g_interrupts.set_handler(id, handler);
    if (id == kInterruptPiVi && handler && !g_interrupts.enabled.load()) {
        g_interrupts.set_external_dispatcher(kOSDispatchInterrupt);
        g_interrupts.enable();
        printf("[HLE] VI handler 0x%08X: vblank interrupts on\n", handler);
    }
    ctx->r[3] = old;
}

// Guest threads on host fibers. The game's own scheduler (SelectThread)
// keeps deciding who runs; only the two primitives that move the CPU from
// one thread to another are replaced. OSSaveContext tells us which guest
// context belongs to the running fiber, and OSLoadContext switches to the
// fiber that owns the target context, creating it on a thread's first run.
// The GameCube has one core, so only one fiber runs at a time, as on the
// console.
constexpr uint32_t kOSSaveContext = 0x8012EF30;
constexpr uint32_t kOSLoadContext = 0x8012EFB0;

constexpr uint32_t kCtxGpr = 0x000;
constexpr uint32_t kCtxCr = 0x080;
constexpr uint32_t kCtxLr = 0x084;
constexpr uint32_t kCtxCtr = 0x088;
constexpr uint32_t kCtxXer = 0x08C;
constexpr uint32_t kCtxFpr = 0x090;
constexpr uint32_t kCtxSrr0 = 0x198;
constexpr uint32_t kCtxSrr1 = 0x19C;
constexpr uint32_t kCtxGqr = 0x1A4;
constexpr uint32_t kCtxPs1 = 0x1C8;

struct GuestFiber {
    void* fiber = nullptr;
    uint32_t context = 0;
    PPCContext* ctx = nullptr;
};

std::unordered_map<uint32_t, GuestFiber*> g_fibers;
GuestFiber* g_running = nullptr;

// srr0 and r1 of each context as its fiber last left them. OSCreateThread
// writes both when it sets a context up again (the THP reader reuses one
// static thread for every movie); the old fiber, suspended in the middle of
// the previous run, must not be resumed for the new thread.
struct ContextMark {
    uint32_t srr0, r1;
};
std::unordered_map<uint32_t, ContextMark> g_marks;

void mark_context(Memory* mem, uint32_t at) {
    g_marks[at] = {mem->read32(at + kCtxSrr0), mem->read32(at + kCtxGpr + 4)};
}

bool context_recreated(Memory* mem, uint32_t at) {
    auto it = g_marks.find(at);
    if (it == g_marks.end()) return false;
    return it->second.srr0 != mem->read32(at + kCtxSrr0) || it->second.r1 != mem->read32(at + kCtxGpr + 4);
}

GuestFiber* running_fiber(PPCContext* ctx) {
    if (!g_running) {
        g_running = new GuestFiber();
        g_running->fiber = ConvertThreadToFiber(nullptr);
        g_running->ctx = ctx;
    }
    return g_running;
}

void load_guest_context(PPCContext* c, Memory* mem, uint32_t at) {
    for (int i = 0; i < 32; i++) c->r[i] = mem->read32(at + kCtxGpr + i * 4);
    c->cr = mem->read32(at + kCtxCr);
    c->lr = mem->read32(at + kCtxLr);
    c->ctr = mem->read32(at + kCtxCtr);
    c->xer = mem->read32(at + kCtxXer);
    for (int i = 0; i < 32; i++) {
        c->f[i] = mem->readf64(at + kCtxFpr + i * 8);
        c->ps[i][0] = (float)c->f[i];
        c->ps[i][1] = (float)mem->readf64(at + kCtxPs1 + i * 8);
    }
    for (int i = 1; i < 8; i++) c->gqr[i] = mem->read32(at + kCtxGqr + i * 4);
    c->msr = mem->read32(at + kCtxSrr1);
}

void CALLBACK fiber_main(void* param) {
    auto* self = static_cast<GuestFiber*>(param);
    PPCContext* c = self->ctx;
    uint32_t entry = g_mem.read32(self->context + kCtxSrr0);
    uint32_t exit_to = c->lr;
    printf("[Thread] context 0x%08X starts at 0x%08X\n", self->context, entry);
    g_func_table.call(entry, c, &g_mem);
    // Returning from the thread function goes to the lr OSCreateThread set
    // up, normally OSExitThread, which never comes back.
    if (exit_to) g_func_table.call(exit_to, c, &g_mem);
    printf("[Thread] context 0x%08X ran off its end\n", self->context);
    for (;;) Sleep(1000);
}

// A fiber can own more than one context: the OS idle loop runs on the stack
// of the thread that went to sleep, under the idle context, so both point at
// the same fiber.
void bind_context(GuestFiber* f, uint32_t at) {
    f->context = at;
    g_fibers[at] = f;
    mark_context(&g_mem, at);
}

// The exception vector saves the interrupted thread into the current
// context; hand that one to the dispatcher so the OS still knows which
// thread was running when the handler returns.
uint32_t interrupted_context(PPCContext* ctx, Memory* mem) {
    uint32_t at = mem->read32(0x800000D4);
    if (at < 0x80000000 || at >= 0x81800000) return g_interrupts.context_scratch;
    bind_context(running_fiber(ctx), at);
    return at;
}

void hle_os_save_context(PPCContext* ctx, Memory* mem) {
    GuestFiber* me = running_fiber(ctx);
    uint32_t at = ctx->r[3];
    bind_context(me, at);
    mem->write32(at + kCtxGpr + 4, ctx->r[1]);
    mem->write32(at + kCtxGpr + 8, ctx->r[2]);
    mem->write32(at + kCtxLr, ctx->lr);
    mem->write32(at + kCtxSrr0, ctx->lr);
    mark_context(mem, at);
    ctx->r[3] = 0;
}

void hle_os_load_context(PPCContext* ctx, Memory* mem) {
    uint32_t at = ctx->r[3];
    if (at == g_interrupts.context_scratch) return;
    GuestFiber* me = running_fiber(ctx);

    GuestFiber* next;
    auto it = g_fibers.find(at);
    if (it != g_fibers.end() && context_recreated(mem, at)) {
        printf("[Thread] context 0x%08X set up again (starts at 0x%08X): new fiber\n", at, mem->read32(at + kCtxSrr0));
        if (it->second->context == at) it->second->context = 0;
        g_fibers.erase(it);
        it = g_fibers.end();
    }
    if (it != g_fibers.end()) {
        next = it->second;
        if (next == me) return;
    } else {
        printf("[Thread] load 0x%08X (new) from lr=0x%08X in_handler=%d: srr0=0x%08X srr1=0x%08X r1=0x%08X lr=0x%08X state=0x%04X cur_thread=0x%08X\n",
               at, ctx->lr, (int)g_interrupts.inside_handler, mem->read32(at + kCtxSrr0),
               mem->read32(at + kCtxSrr1), mem->read32(at + kCtxGpr + 4), mem->read32(at + kCtxLr),
               mem->read16(at + 0x1A2), mem->read32(0x800000E4));
        next = new GuestFiber();
        next->context = at;
        next->ctx = new PPCContext();
        load_guest_context(next->ctx, mem, at);
        next->fiber = CreateFiberEx(256 * 1024, 16 * 1024 * 1024, 0, fiber_main, next);
        g_fibers[at] = next;
        mark_context(mem, at);
    }

    bool in_handler = g_interrupts.inside_handler;
    g_interrupts.inside_handler = false;
    g_running = next;
    g_current_ctx = next->ctx;
    SwitchToFiber(next->fiber);
    g_running = me;
    g_current_ctx = me->ctx;
    g_interrupts.inside_handler = in_handler;
}

// The THP movies (logo, Dolby, intro) pace themselves on the audio DMA,
// which the AX emulation drives. GC_SKIP_MOVIES (or GC_NO_AX, without which
// the player would wait forever for its audio buffers) skips them: the
// game's play-movie function (name without ".thp" in r3) returns 0 without
// starting anything, as it does for an empty name.
void hle_play_movie(PPCContext* ctx, Memory* mem) {
    std::string name;
    for (uint32_t a = ctx->r[3]; a && name.size() < 64; a++) {
        char c = (char)mem->read8(a);
        if (!c) break;
        name += c;
    }
    printf("[HLE] movie %s skipped\n", name.c_str());
    ctx->r[3] = 0;
}

std::string guest_string(Memory* mem, uint32_t at, size_t max = 256) {
    std::string s;
    if (at < 0x80000000 || at >= 0x81800000) return s;
    for (; s.size() < max; at++) {
        char c = (char)mem->read8(at);
        if (!c) break;
        s += c;
    }
    return s;
}

// OSPanic(file, line, format, ...): the console prints the message and
// halts. Here it goes to the log with the guest call stack, then the
// thread stops the same way (the rest of the game freezes with it).
void hle_os_panic(PPCContext* ctx, Memory* mem) {
    std::string file = guest_string(mem, ctx->r[3]);
    std::string fmt = guest_string(mem, ctx->r[5]);
    std::string msg;
    int arg = 6;
    for (size_t i = 0; i < fmt.size(); i++) {
        if (fmt[i] != '%' || i + 1 >= fmt.size()) {
            msg += fmt[i];
            continue;
        }
        size_t j = i + 1;
        while (j < fmt.size() && strchr("0123456789.-+ #lh", fmt[j])) j++;
        if (j >= fmt.size()) break;
        char conv = fmt[j];
        uint32_t v = arg <= 10 ? ctx->r[arg] : 0;
        char buf[64];
        switch (conv) {
        case '%': msg += '%'; i = j; continue;
        case 's': msg += guest_string(mem, v); break;
        case 'd': case 'i': snprintf(buf, sizeof(buf), "%d", (int32_t)v); msg += buf; break;
        case 'u': snprintf(buf, sizeof(buf), "%u", v); msg += buf; break;
        case 'c': msg += (char)v; break;
        default: snprintf(buf, sizeof(buf), "0x%08X", v); msg += buf; break;
        }
        arg++;
        i = j;
    }
    printf("[OSPanic] %s:%u: %s\n[OSPanic] lr=0x%08X stack:", file.c_str(), ctx->r[4], msg.c_str(), ctx->lr);
    uint32_t sp = ctx->r[1];
    for (int i = 0; i < 16 && sp >= 0x80000000 && sp < 0x81800000; i++) {
        uint32_t back = mem->read32(sp);
        if (back <= sp || back >= 0x81800000) break;
        printf(" %08X", mem->read32(back + 4));
        sp = back;
    }
    printf("\n");
    fflush(stdout);
    for (;;) Sleep(1000);
}

}

void spawn_register_hooks() {
    register_hook(kDSPAddTask, hle_dsp_add_task);
    register_hook(kOSSetInterruptHandler, hle_os_set_interrupt_handler);
    register_hook(kOSSaveContext, hle_os_save_context);
    register_hook(kOSLoadContext, hle_os_load_context);
    register_hook(kOSPanic, hle_os_panic);
    if (getenv("GC_SKIP_MOVIES") || getenv("GC_NO_AX")) register_hook(kPlayMovie, hle_play_movie);
    g_interrupts.interrupted_context = interrupted_context;
}
