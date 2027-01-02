#include "trace_store.h"
#include "bus_probe.h"
#include <string.h>

static uint32_t crc(const void *ptr, unsigned size) {
    const uint8_t *p=ptr;
    uint32_t c=UINT32_MAX;
    while(size--) {
        c ^= *p++;
        for(unsigned i=0;i<8;i++) c=(c>>1)^((c&1)?0xedb88320u:0);
    }
    return ~c;
}

static bool blank(const uint8_t *p, unsigned n) {
    while(n--) if(*p++!=255) return false;
    return true;
}

bool trace_empty(const uint8_t *flash) {
    return blank(flash+TRACE_BASE,2*TRACE_BYTES) && blank(flash+TRACE_META,4096);
}

// Suppress unused inputs, then reject captures with no evidence of a bus
// transaction. A completed window can also contain the other strobe.
bool trace_prepare(Trace *t) {
    bool active=false;
    for(unsigned w=0;w<2;w++) if(!t->header.status[w]) {
        uint32_t *s=t->samples[w], changed=0;
        for(unsigned i=0;i<TRACE_WORDS;i++) {
            s[i]&=PROBE_BUS;
            changed|=s[0]^s[i];
        }
        if((changed & PROBE_ADDR) && (changed & (PROBE_OE|PROBE_WE))) active=true;
    }
    return active;
}

bool trace_range(uint32_t offset, unsigned n) {
    return (offset==TRACE_BASE && n==2*TRACE_BYTES) ||
           (offset==TRACE_META && n==TRACE_PAGE);
}

static bool header_ok(const TraceHeader *h, const uint8_t id[8]) {
    bool timing=((!memcmp(h->magic,"CPAKTR01",8) || !memcmp(h->magic,"CPAKTR02",8)) && h->cycles==2) ||
                (!memcmp(h->magic,"CPAKTR03",8) && h->cycles==TRACE_BANK_CYCLES);
    return timing && !memcmp(h->board,id,8) && h->hz==250000000 && h->words==TRACE_WORDS &&
        !(h->status[0]&~15u) && !(h->status[1]&~15u) &&
        (!h->status[0] || !h->status[1]) &&
        h->checksum==crc(h,TRACE_PAGE-4);
}

bool trace_save(const uint8_t *flash, Trace *t, const uint8_t id[8], TraceProgram program) {
    TraceHeader *h=&t->header;
    if(!trace_empty(flash)) return false;
#ifdef CPAK_PROMPT
    memcpy(h->magic,"CPAKTR02",8);
#elif defined(CPAK_BANK_TRACE)
    memcpy(h->magic,"CPAKTR03",8);
#else
    memcpy(h->magic,"CPAKTR01",8);
#endif
    memcpy(h->board,id,8);
    h->hz=250000000;
    h->cycles=
#ifdef CPAK_BANK_TRACE
        TRACE_BANK_CYCLES;
#else
        2;
#endif
    h->words=TRACE_WORDS;
    memset(h->reserved,0,sizeof h->reserved);
    for(unsigned i=0;i<2;i++) {
        if(h->status[i]) memset(t->samples[i],0,TRACE_BYTES);
        h->crc[i]=crc(t->samples[i],TRACE_BYTES);
    }
    h->checksum=crc(h,TRACE_PAGE-4);
    if(!header_ok(h,id)) return false;
    // Program erased pages once. No erase path. Commit only after comparison.
    return program(TRACE_BASE,(const uint8_t *)t->samples,sizeof t->samples) &&
        !memcmp(flash+TRACE_BASE,t->samples,sizeof t->samples) &&
        program(TRACE_META,(const uint8_t *)h,sizeof *h) &&
        !memcmp(flash+TRACE_META,h,sizeof *h);
}

bool trace_load(const uint8_t *flash, Trace *t, const uint8_t id[8]) {
    memcpy(&t->header,flash+TRACE_META,TRACE_PAGE);
    if(!header_ok(&t->header,id)) return false;
    memcpy(t->samples,flash+TRACE_BASE,sizeof t->samples);
    for(unsigned i=0;i<2;i++)
        if(crc(t->samples[i],TRACE_BYTES)!=t->header.crc[i]) return false;
    return true;
}
