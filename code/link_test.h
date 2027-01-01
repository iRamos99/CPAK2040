#pragma once
#include "bus_probe.h"

// One low at a time. A returned pulse on GP1 confirms that the remote
// end saw exactly the expected pin and then saw the bus released.
enum { ACK=2u, REQUESTS=PROBE_BUS & ~ACK };
typedef struct {
    uint32_t pending, start, low;
    enum { IDLE, LOW, REPLY } phase;
} Link;

static inline uint32_t first_pin(uint32_t mask) { return mask & (0u-mask); }

static inline bool link_step(Link *s,uint32_t now,uint32_t low) {
    uint32_t age=now-s->start;
    if(s->phase==REPLY) {
        if(age<5000 && !(low&~ACK)) return true;
        if(low&~ACK) s->pending=0;
        s->phase=IDLE;
        s->start=now;
        return false;
    }
    if(s->phase==LOW) {
        if(low==s->low && age<10000) return false;
        if(!low && age>=4000 && age<10000) {
            s->pending &= ~s->low;
            s->phase=REPLY;
            s->start=now;
            return true;
        }
        *s=(Link){0};
        return false;
    }
    if(age>=50000) s->pending=0;
    if(low==1) s->pending=REQUESTS;
    if(low && low==first_pin(s->pending)) {
        s->phase=LOW;
        s->start=now;
        s->low=low;
    } else if(low) s->pending=0;
    return false;
}
