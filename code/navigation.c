#include "navigation.h"

static void show(Navigation *n, const PackSpan *pack, Action action, uint32_t now) {
    indicate_logical(&n->led, pack->folder, pack->pack, action, now);
}

static bool load_pack(Navigation *n, const PackSpan *pack, uint8_t *dst) {
    uint32_t offset, size = pack->span * UNIT_BYTES;
    return layout_range(&n->config.layout, pack->first, 0, size, &offset) &&
           n->io.load(offset, dst, size);
}

bool nav_start(Navigation *n, NavigationIO io, unsigned max_span,
               uint8_t *active, uint8_t *spare, size_t capacity, uint32_t now) {
    *n = (Navigation){.io = io, .active = active, .spare = spare};
    unsigned first;
    PackSpan pack;
    ConfigStatus status = config_load(io.config, max_span, &n->config);
#ifdef CPAK_USB_LAYOUT
    const bool metadata_only = !active && !spare && !capacity && !io.load && !io.store_verified;
#else
    const bool metadata_only = false;
#endif
    if (status == RECOVERY || (!metadata_only && (!active || !spare || !io.load ||
        !io.store_verified || capacity < max_span * UNIT_BYTES)) ||
        !selection_load(io.config, &n->config, &first) ||
        !layout_selection(&n->config.layout, first, &pack)) return false;
    uintptr_t a = (uintptr_t)active, b = (uintptr_t)spare;
    if (!metadata_only && ((a > b ? a-b : b-a) < max_span * UNIT_BYTES || !load_pack(n, &pack, active)))
        return false;
    n->choice = (Selection){first, first, now};
    n->status = status;
    show(n, &pack, NONE, now);
    return true;
}

bool nav_write(Navigation *n, unsigned bank, uint32_t offset, uint8_t value, uint32_t now) {
    uint32_t addr;
#ifdef CPAK_USB_LAYOUT
    if (!n->active) return false;
#endif
    if (n->status == RECOVERY || n->usb ||
        !layout_window(&n->config.layout, n->choice.bank, bank, offset, 1, &addr))
        return false;
    n->active[bank * UNIT_BYTES + offset] = value;
    n->dirty = true;
    n->last_write = now;
    return true;
}

static bool usb_action(Action a) {
    return a == BACKUP || a == RESTORE || a == MAINTENANCE;
}

bool nav_request(Navigation *n, Action a) {
    if (n->status == RECOVERY || n->fault || n->overflow || n->usb ||
        a < NEXT || a > MAINTENANCE) return false;
#ifdef CPAK_UNIFIED
    if(a==BACKUP || a==RESTORE) return false;
#endif
    // USB is terminal. Never enqueue another command behind it.
    if (n->pending && usb_action(n->queue[n->pending-1]))
        return false;
    if (n->pending == sizeof n->queue / sizeof n->queue[0]) {
        n->pending = 0;
        n->overflow = true;
        return false;
    }
    n->queue[n->pending++] = a;
    return true;
}

bool nav_target(const Layout *layout,unsigned first,Action a,PackSpan *pack) {
    PackSpan current;
    if (!layout_selection(layout, first, &current)) return false;
    unsigned folder = current.folder, next = 0;
    switch (a) {
    case NEXT:
        if (current.pack != COMPAT_PACK) {
            if (layout_pack(layout, folder, current.pack + 1, pack)) return true;
            next = COMPAT_PACK;
        }
        break;
    case COMPAT: next = COMPAT_PACK; break;
    case FORWARD: folder = (folder + 1) % LAYOUT_FOLDERS; break;
    case BACK: folder = (folder + LAYOUT_FOLDERS - 1) % LAYOUT_FOLDERS; break;
    default: return false;
    }
    return layout_pack(layout, folder, next, pack);
}

static bool current(Navigation *n) {
    if (config_current(n->io.config, &n->config)) return true;
    n->status = RECOVERY;
    return false;
}

static void flush(Navigation *n, uint32_t now) {
    unsigned first = n->choice.bank;
    PackSpan pack;
    uint32_t address;
    if (!current(n) || !layout_selection(&n->config.layout, first, &pack)) return;
    uint32_t size = pack.span * UNIT_BYTES;
    if (!layout_range(&n->config.layout, first, 0, size, &address)) return;
    n->busy = true;
    memcpy(n->spare, n->active, size);
    n->dirty = false;
    // A simulated console write during store sets dirty again.
    if (!n->io.store_verified(address, n->spare, size)) {
        n->dirty = true;
        n->last_write = now;
    }
    n->busy = false;
}

Action nav_poll(Navigation *n, bool raw, uint32_t now) {
    if (n->status == RECOVERY || n->busy || n->usb) return NONE;
    if (now - n->led.start >= 2 * SLOW * LAYOUT_FOLDERS + SLOW + 2 * FAST * FOLDER_UNITS)
        n->led = (Led){0};
    Action input = sample_configurable(&n->button, raw, now);
    if (input) nav_request(n, input);
    if (n->dirty) {
        if (now - n->last_write >= QUIET_MS) flush(n, now);
        return NONE;
    }
    if (n->overflow || n->fault) return NONE;
    Action a = n->pending ? n->queue[0] : NONE;
    bool usb = usb_action(a);
    if ((!a || usb) && !raw && !n->button.down && !n->button.count && due(&n->choice, now)) {
        if (!current(n)) return NONE;
        n->busy = true;
        if (selection_save(n->io.config, &n->config, n->choice.bank))
            n->choice.saved = n->choice.bank;
        else n->fault = true;
        n->busy = false;
        return NONE;
    }
    if (!a || !current(n)) return NONE;
    if (usb) {
        if (n->choice.saved != n->choice.bank) return NONE;
        n->usb = a;
    } else {
        PackSpan pack;
        if (!nav_target(&n->config.layout,n->choice.bank,a,&pack)) return NONE;
        if (pack.first != n->choice.bank) {
            n->busy = true;
#ifdef CPAK_USB_LAYOUT
            bool loaded = !n->spare || load_pack(n, &pack, n->spare);
#else
            bool loaded = load_pack(n, &pack, n->spare);
#endif
            n->busy = false;
            if (!loaded) n->fault = true;
            if (n->fault || n->dirty || n->overflow || !current(n)) return NONE;
            uint8_t *previous = n->active;
            n->active = n->spare;
            n->spare = previous;
            n->choice.bank = pack.first;
            n->choice.changed = now;
        }
        show(n, &pack, a, now);
    }
    --n->pending;
    memmove(n->queue, n->queue + 1, n->pending * sizeof *n->queue);
    return a;
}

bool nav_light(const Navigation *n, uint32_t now) {
    if (n->status == RECOVERY || n->fault || n->overflow || n->dirty || n->busy) return true;
#ifdef CPAK_UNIFIED
    if(n->button.down && !n->button.count && !n->button.invalid) {
        uint32_t held=now-n->button.pressed;
        if(held>=TAP_LIMIT_MS) return held>=USB_HOLD_MS && held<USB_HOLD_MS+FAST;
    }
#endif
    return !n->usb && light(&n->led, false, now);
}
