#pragma once
#include "sram_bench.h"

static inline unsigned shuffle_addr(unsigned i,unsigned pass) {
    return (i*7919u+pass*2531u)&PROBE_ADDR;
}
static inline unsigned stress_byte(unsigned addr,unsigned pass) {
    uint32_t x=addr+pass*RAM_BYTES+1;
    x=(x^(x>>11))*2654435761u;
    return (x^(x>>16))&255;
}
static inline unsigned gate_ns(unsigned d) { return (3+31*d)*8; }
static inline unsigned write_gap_ns(unsigned d) { return (35+31*d)*8; }

enum { READ_CYCLE, WRITE_CYCLE, DESELECTED_WRITE, PATTERNS=6, SAMPLES=512 };
static inline unsigned pattern(unsigned pass,unsigned addr) {
    switch(pass) {
        case 0:return 0;
        case 1:return 255;
        case 2:return 0x55;
        case 3:return 0xaa;
        case 4:return addr&255;
        default:return (addr>>8)^0xa5;
    }
}
typedef struct { unsigned rise,valid,release; } Timing;
static inline bool measure(const uint32_t *s,unsigned expected,Timing *t) {
    unsigned i=0;
    while(i<SAMPLES && !(s[i]&PROBE_OE)) i++;
    if(!i || i>=SAMPLES) return false;
    t->rise=i;
    while(i && ((s[i-1]&DATA_BITS)>>15)==expected) i--;
    if(i==t->rise) return false;
    t->valid=i;
    i=SAMPLES;
    while(i>t->rise && (s[i-1]&PROBE_OE) &&
          ((s[i-1]&DATA_BITS)>>15)==(expected^255u)) i--;
    if(i==SAMPLES) return false;
    t->release=i-t->rise;
    return true;
}

// Each delay ends at the first sample of the final uninterrupted run
// at the opposite bias. Reject incomplete captures and extra strobes.
static inline bool delays(const uint32_t *s,unsigned v,bool local,unsigned *ns) {
    Timing t;
    if(!measure(s,v,&t) || t.rise<59 || t.rise>63 ||
       t.valid+8>t.rise || t.rise+t.release>SAMPLES-16) return false;
    for(unsigned i=0;i<SAMPLES;i++) {
        if(!(s[i]&PROBE_WE) || (local && !(s[i]&PROBE_SELECT)) ||
           (!local && i<t.rise && (s[i]&PROBE_SELECT)) ||
           (i>=t.rise && !(s[i]&PROBE_OE))) return false;
    }
    for(unsigned bit=0;bit<8;bit++) {
        unsigned i=SAMPLES;
        while(i>t.rise && (((s[i-1]>>15)^v)&(1u<<bit))) i--;
        ns[bit]=(i-t.rise)*16;
    }
    return true;
}
