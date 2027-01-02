// CPAK2040 r1 pins from zwenergy CPAK2040 16c1cd8 (GPLv3).
#pragma once
#include "bus_probe.h"
#include <string.h>

#define DATA_BITS (255u << 15)
#define CONTROL (PROBE_WE | PROBE_OE | PROBE_SELECT)
enum { RAM_BYTES=32768 };
_Static_assert(PROBE_ADDR+1==RAM_BYTES && (CONTROL|DATA_BITS|PROBE_ADDR)==PROBE_BUS,
               "r1 bus");

// The experimental console image uses one directory for both banks.
static inline void bench_init_image(uint8_t *ram, unsigned banks) {
    // Fixed synthetic ID, four big-endian copies. No physical pack reads.
    uint8_t id[32]="CPAK2040 SRAM BENCH";
    id[25]=1;
    id[26]=banks;
    unsigned sum=0;
    for(unsigned i=0;i<28;i+=2) sum+=256u*id[i]+id[i+1];
    unsigned inv=14u*65535u-sum;
    id[28]=sum>>8; id[29]=sum; id[30]=inv>>8; id[31]=inv;
    memset(ram,0,banks*RAM_BYTES);
    memcpy(ram+32,id,32); memcpy(ram+96,id,32);
    memcpy(ram+128,id,32); memcpy(ram+192,id,32);
    for(unsigned bank=0;bank<banks;bank++) {
        unsigned first=bank?1:3+2*banks;
        uint8_t *table=ram+256*(1+bank);
        for(unsigned i=first;i<128;i++) table[1+2*i]=3;
        table[1]=(128-first)*3;
        memcpy(table+256*banks,table,256);
    }
}

static inline void bench_init(uint8_t *ram) {
    bench_init_image(ram,1);
}

static inline bool bench_read(uint32_t pins) {
    return (pins & CONTROL)==PROBE_WE;
}

// Core 0 observes the shared SIO enables around a single input sample.
// A suspected overlap is diagnostic only. Short events can escape sampling.
enum { ACT_READ=1, ACT_WRITE=2, ACT_ALERT=4 };
static inline unsigned activity_sample(uint32_t before,uint32_t pins,uint32_t after) {
    bool driving=(before & after & DATA_BITS)!=0;
    if(driving && !(pins & PROBE_WE)) return ACT_ALERT;
    if(driving && bench_read(pins)) return ACT_READ;
    return (pins & CONTROL)==PROBE_OE ? ACT_WRITE : 0;
}

static inline bool activity_lit(unsigned event,uint32_t elapsed_us) {
    if(event & ACT_ALERT) return true;
    if(event & ACT_WRITE) return elapsed_us<80000 || (elapsed_us>=160000 && elapsed_us<240000);
    return (event & ACT_READ) && elapsed_us<80000;
}

static inline bool same_read(uint32_t first,uint32_t now) {
    return bench_read(first) && !((first^now)&(CONTROL|PROBE_ADDR));
}

// Only accept a sampled /WE rise after two matching selected write samples.
// Reject ambiguous all-low intervals observed before both prompt actions.
static inline bool bench_write(uint32_t older,uint32_t last,uint32_t now) {
    return (now&PROBE_WE) && (last&CONTROL)==PROBE_OE &&
           !((older^last)&PROBE_BUS) && !((now^last)&PROBE_ADDR);
}
