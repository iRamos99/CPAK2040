#pragma once
#include "bus_probe.h"
#include "trace_store.h"
#include <string.h>

enum { RING_WORDS=4096, POST=3072 };
_Static_assert(2*RING_WORDS<=TRACE_WORDS && RING_WORDS*4==(1<<14),"DMA geometry");

static inline bool triggered(uint32_t previous,uint32_t pins,bool selected) {
    return selected ? (previous&PROBE_WE) && !(pins&(PROBE_WE|PROBE_SELECT))
                    : (previous & ~pins & (PROBE_WE|PROBE_OE))!=0;
}

// Require the edge in the actual PIO stream near the polling observation.
// Reject a glitch that did not last two ticks.
static inline bool unpack_ring(uint32_t *dest,const uint32_t *ring,unsigned next,bool selected) {
    if(next>=RING_WORDS) return false;
    bool valid=false;
    for(unsigned i=0;i<RING_WORDS;i++) {
        dest[i]=ring[(next+i)%RING_WORDS]&PROBE_BUS;
        if(i>=896 && i<=1152 && triggered(dest[i-2],dest[i-1],selected)
            && triggered(dest[i-2],dest[i-1]|dest[i],selected)) valid=true;
    }
    return valid;
}

static inline bool archive_matches(const uint8_t *base,Trace *t,const uint8_t *id,
                                   const uint8_t expected[TRACE_PAGE]) {
    if(!trace_load(base,t,id) || memcmp(&t->header,expected,TRACE_PAGE)) return false;
    for(unsigned i=TRACE_PAGE;i<4096;i++) if(base[TRACE_META+i]!=255) return false;
    return true;
}
