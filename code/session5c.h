// Phase 5C.3 only. The two slots never refer to the 45 production units.
#pragma once
#include "sram_bench.h"

enum { TEST_BASE=0x40000, META_BYTES=4096, SLOT_BYTES=META_BYTES+RAM_BYTES,
       TEST_END=TEST_BASE+2*SLOT_BYTES, QUIET_US=5000000 };
_Static_assert(TEST_END==0x52000 && SLOT_BYTES%4096==0,"test reservation");

typedef struct {
    uint32_t sequence;
    uint8_t bytes[RAM_BYTES];
} LivePak;

// Single writer, aligned sequence. Bracket the byte store so the reader
// rejects any overlapping copy. Atomic byte access also avoids a C data race.
static inline void live_write(LivePak *p,unsigned addr,uint8_t value) {
    uint32_t n=__atomic_load_n(&p->sequence,__ATOMIC_RELAXED);
    __atomic_store_n(&p->sequence,n+1,__ATOMIC_RELAXED);
    __atomic_thread_fence(__ATOMIC_RELEASE);
    __atomic_store_n(&p->bytes[addr],value,__ATOMIC_RELAXED);
    __atomic_store_n(&p->sequence,n+2,__ATOMIC_RELEASE);
}

static inline uint32_t published(const LivePak *p) {
    return __atomic_load_n(&p->sequence,__ATOMIC_ACQUIRE);
}

typedef struct {
    uint32_t saved, seen, since;
} SaveClock;

static inline bool snapshot_due(SaveClock *c,uint32_t seq,uint32_t now) {
    if(seq!=c->seen) {
        c->seen=seq;
        c->since=now;
    }
    return seq!=c->saved && !(seq&1) && now-c->since>=QUIET_US;
}

static inline bool freeze(const LivePak *p,uint32_t expected,uint8_t *copy) {
    if((expected&1) || published(p)!=expected) return false;
    for(unsigned i=0;i<RAM_BYTES;i++) {
        copy[i]=__atomic_load_n(&p->bytes[i],__ATOMIC_RELAXED);
#ifdef TEST_SNAPSHOT_HOOK
        TEST_SNAPSHOT_HOOK(i);
#endif
    }
    __atomic_thread_fence(__ATOMIC_ACQUIRE);
    return published(p)==expected;
}

typedef struct {
    uint32_t magic,version,slot,generation,crc,header_crc;
    uint8_t padding[232];
} TestHeader;
_Static_assert(sizeof(TestHeader)==256,"one RP2040 page");

static inline uint32_t test_crc(const uint8_t *p,unsigned len) {
    uint32_t c=UINT32_MAX;
    while(len--) {
        c^=*p++;
        for(unsigned i=0;i<8;i++) c=(c>>1)^((c&1)?0xedb88320u:0);
    }
    return ~c;
}

static inline bool erased(const uint8_t *p,unsigned n) {
    while(n--) if(*p++!=255) return false;
    return true;
}

static inline TestHeader make_header(unsigned slot,uint32_t gen,const uint8_t *bytes) {
    TestHeader h={0x33435043,1,slot,gen,test_crc(bytes,RAM_BYTES),0,{0}};
    h.header_crc=test_crc((const uint8_t *)&h,20);
    return h;
}

// 0 = erased, -1 = unknown or damaged. Never reclaim a foreign slot.
static inline int inspect_slot(const uint8_t *base,unsigned slot,uint32_t *gen) {
    if(slot>1) return -1;
    const uint8_t *p=base+slot*SLOT_BYTES;
    if(erased(p,SLOT_BYTES)) return 0;
    TestHeader stored;
    memcpy(&stored,p,sizeof stored);
    TestHeader expected=make_header(slot,stored.generation,p+META_BYTES);
    if(!stored.generation || ((stored.generation-1)&1)!=slot ||
       memcmp(&stored,&expected,sizeof stored) ||
       !erased(p+sizeof stored,META_BYTES-sizeof stored)) return -1;
    *gen=stored.generation;
    return 1;
}

static inline bool scan_slots(const uint8_t *base,uint32_t *generation) {
    uint32_t a=0,b=0;
    if(inspect_slot(base,0,&a)<0 || inspect_slot(base,1,&b)<0) return false;
    if(a && b && (a>b?a-b:b-a)!=1) return false;
    *generation=a>b?a:b;
    return true;
}

// The backend takes only a slot index. Revalidate ownership before erase.
typedef bool (*StoreSlot)(unsigned,const TestHeader *,const uint8_t *);
static inline bool persist(const uint8_t *base,uint32_t *generation,
                           const uint8_t *copy,StoreSlot store) {
    uint32_t actual;
    if(!scan_slots(base,&actual) || actual!=*generation || actual==UINT32_MAX) return false;
    unsigned slot=actual&1;
    if(actual && !memcmp(base+(slot^1)*SLOT_BYTES+META_BYTES,copy,RAM_BYTES)) return true;
    TestHeader h=make_header(slot,actual+1,copy);
    if(!store(slot,&h,copy) || !scan_slots(base,&actual) ||
       actual!=h.generation || memcmp(base+slot*SLOT_BYTES+META_BYTES,copy,RAM_BYTES))
        return false;
    *generation=actual;
    return true;
}
