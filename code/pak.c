#include "pak.h"

unsigned destination(unsigned bank, Action a) {
    if (bank >= BANKS) return BANKS;
    unsigned f = bank / PACKS_PER_FOLDER, p = bank % PACKS_PER_FOLDER;
    if (a == NEXT) return f * PACKS_PER_FOLDER + (p + 1) % PACKS_PER_FOLDER;
    if (a == FORWARD || a == BACK)
        return ((f + (a == FORWARD ? 1 : FOLDERS - 1)) % FOLDERS) * PACKS_PER_FOLDER;
    return bank;
}

static Action decode_gesture(Button *b, bool raw, uint32_t now, bool configurable) {
    unsigned short_limit = configurable ? 4u : 3u;
    // A raw press already underway at expiry reserves the sequence until
    // debounced or rejected. At the exact deadline a new sequence starts.
    Action result = NONE;
    // A subsequent edge can bounce across the deadline. In the configurable
    // decoder, require stable up time before treating that press as noise.
    unsigned gap=b->held_long ? LONG_GAP : SHORT_GAP;
#ifdef CPAK_UNIFIED
    if(configurable) gap=SHORT_GAP;
#endif
    bool settled = !configurable || now - b->edge >= DEBOUNCE_MS;
    if (settled && !b->down && !b->raw && b->count &&
        now - b->released >= gap) {
        if (!b->invalid) {
#ifdef CPAK_UNIFIED
            if(configurable && b->held_long) result=MAINTENANCE;
            else
#endif
            if (b->held_long) result = b->count == 1 ? BACKUP : b->count == 2 ? RESTORE : MAINTENANCE;
            else if (b->count == 1) result = NEXT;
            else if (b->count == 2) result = FORWARD;
            else if (b->count == 3) result = BACK;
            else result = COMPAT;
        }
        b->count = 0;
        b->invalid = false;
    }
    if (raw != b->raw) {
        b->raw = raw;
        b->edge = now;
    }
    if (raw == b->down || now - b->edge < DEBOUNCE_MS) return result;
    b->down = raw;
    if (raw) {
        b->pressed = now;
#ifdef CPAK_UNIFIED
        if(configurable) b->pressed=b->edge+DEBOUNCE_MS;
#endif
    } else {
        bool long_press = now - b->pressed >= HOLD_MS;
#ifdef CPAK_UNIFIED
        if(configurable) {
            // raw release edge and debounced press use matching debounce offsets
            uint32_t duration=b->edge+DEBOUNCE_MS-b->pressed;
            long_press=duration>=USB_HOLD_MS;
            if((!long_press && duration>=TAP_LIMIT_MS) || (long_press && b->count)) b->invalid=true;
        }
#endif
        if (b->count && b->held_long != long_press) b->invalid = true;
        b->held_long = long_press;
        if (b->count <= short_limit) ++b->count;
        if (b->count > (long_press ? (configurable ? 3u : 2u) : short_limit)) b->invalid = true;
        b->released = now;
    }
    return result;
}

Action sample(Button *b, bool raw, uint32_t now) {
    return decode_gesture(b, raw, now, false);
}

Action sample_configurable(Button *b, bool raw, uint32_t now) {
    return decode_gesture(b, raw, now, true);
}

void indicate_logical(Led *l, unsigned folder, unsigned pack, Action a, uint32_t now) {
    bool fast = a == NEXT || a == COMPAT;
    *l = (Led){now, fast ? pack + 1 : folder + 1,
               fast ? FAST : SLOW, a == NONE ? pack + 1 : 0};
}

void indicate(Led *l, unsigned bank, Action a, uint32_t now) {
    indicate_logical(l, bank / PACKS_PER_FOLDER, bank % PACKS_PER_FOLDER, a, now);
}

bool light(const Led *l, bool busy, uint32_t now) {
    if (busy) return true;
    uint32_t t = now - l->start;
    unsigned span = 2 * l->half * l->pulses;
    if (t < span) return t / l->half % 2 == 0;
    // Last slow off interval plus another 300 ms makes 600 ms dark.
    if (!l->tail || t < span + SLOW) return false;
    t -= span + SLOW;
    return t < 2 * FAST * l->tail && t / FAST % 2 == 0;
}

Selection decode(const uint8_t *p) {
    unsigned n = !memcmp(p, "CPK\1", 4) && p[4] < BANKS && p[4] + p[5] == 255
               ? p[4] : 0;
    return (Selection){n, n, 0};
}

void encode(uint8_t *p, unsigned bank) {
    memset(p, 0xff, PAGE_BYTES);
    if (bank >= BANKS) return;
    memcpy(p, "CPK\1", 4);
    p[4] = bank;
    p[5] = (uint8_t)~bank;
}

bool due(const Selection *s, uint32_t now) {
    return s->bank != s->saved && now - s->changed >= SETTLE_MS;
}
