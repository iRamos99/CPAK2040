#pragma once
#include "live45.h"

// Core 0 samples control levels independently. Sparse samples describe
// occupancy only. The actual consecutive idle count comes from core 1.
enum { WATCH_MS=2000, GROUP_MS=2400, REPORT_MS=15000 };
typedef struct {
    uint32_t start,reads,levels[8],peak,read_count,write_count;
    unsigned pulses[5];
    bool running,ready;
} Watch45;

static inline unsigned traffic(uint32_t n) {
    return 1+(n>0)+(n>=32)+(n>=256)+(n>=4096);
}

static inline void watch_poll(Watch45 *w,const Handoff *h,uint32_t pins,
                              uint32_t writes,uint32_t ms) {
    if(handoff_state(h)!=OFFER) {
        w->running=false;
        return;
    }
    if(w->ready && w->running) return;
    uint32_t reads=__atomic_load_n(&h->reads,__ATOMIC_RELAXED);
    if(!w->running) *w=(Watch45){.running=true,.start=ms,.reads=reads};
    unsigned level=(pins>>26)&7;
    ++w->levels[level];
    if(ms-w->start<WATCH_MS) return;
    unsigned mode=0,kinds=0;
    for(unsigned i=0;i<8;i++) {
        if(w->levels[i]>w->levels[mode]) mode=i;
        kinds+=w->levels[i]!=0;
    }
    uint32_t mark=__atomic_load_n(&h->high_water,__ATOMIC_RELAXED);
    w->peak=mark?mark-1:0;
    w->read_count=reads-w->reads;
    w->write_count=writes;
    w->pulses[0]=!mark?1:2+(w->peak>0)+(w->peak>=128)+(w->peak>=1024)+(w->peak>=8192);
    w->pulses[1]=mode+1;
    w->pulses[2]=kinds;
    w->pulses[3]=traffic(w->read_count);
    w->pulses[4]=traffic(w->write_count);
    w->ready=true;
}

// Distinct long frame marker, then five groups of 100 ms pulses.
static inline bool watch_led(const Watch45 *w,uint32_t ms) {
    uint32_t t=(ms-w->start-WATCH_MS)%REPORT_MS;
    if(t<1600) return t<800;
    t-=1600;
    unsigned group=t/GROUP_MS;
    return group<5 && t%GROUP_MS<200*w->pulses[group] && t%200<100;
}
