#pragma once
#include <stdbool.h>
#include <stdint.h>

// CPAK2040 r1. GP26 is the candidate active-low select (contact 19).
#define PROBE_SELECT (1u << 26)
#define PROBE_OE     (1u << 27)
#define PROBE_WE     (1u << 28)
#define PROBE_ADDR   0x7fffu
#define PROBE_BUS    (0x7fffffu | PROBE_SELECT | PROBE_OE | PROBE_WE)

typedef struct {
    uint32_t previous, seen_high, seen_low;
    bool read, write;
} BusProbe;

static inline BusProbe probe_start(uint32_t pins) {
    return (BusProbe){.previous=pins, .seen_high=pins, .seen_low=~pins};
}

// Require a previously inactive strobe and two consecutive qualifying
// samples. A floating or permanently low input at reset is not a request.
static inline void probe_sample(BusProbe *p, uint32_t pins) {
    uint32_t either = p->previous | pins;
    p->seen_high |= pins;
    p->seen_low |= ~pins;
    if (!(either & PROBE_SELECT)) {
        // Same /WE priority as the upstream SRAM loop in 16c1cd8.
        if (!(either & PROBE_WE) && (p->seen_high & PROBE_WE))
            p->write = true;
        if (!(either & PROBE_OE) && (p->previous & pins & PROBE_WE) &&
            (p->seen_high & PROBE_OE))
            p->read = true;
    }
    p->previous = pins;
}

static inline unsigned probe_code(const BusProbe *p) {
    if (p->write) return p->read ? 5 : 4;
    if (p->read) return 3;
    return (p->seen_high & p->seen_low & PROBE_SELECT) ? 2 : 1;
}

enum { PROBE_FRAME_US=4000000, PROBE_SLOT_US=600000 };
typedef struct {
    uint32_t start;
    unsigned count, on_us;
} ProbeLed;

// Snapshot one report per frame so a new event cannot change a group
// halfway through. Frame zero is a single startup pulse.
static inline bool probe_light(ProbeLed *led, const BusProbe *p, uint32_t now) {
    uint32_t elapsed = now - led->start;
    if (elapsed >= PROBE_FRAME_US) {
        elapsed %= PROBE_FRAME_US;
        led->start = now - elapsed;
        led->count = probe_code(p);
        led->on_us = (p->seen_high & p->seen_low & PROBE_ADDR) ? 200000 : 400000;
    }
    return elapsed < led->count * PROBE_SLOT_US && elapsed % PROBE_SLOT_US < led->on_us;
}
