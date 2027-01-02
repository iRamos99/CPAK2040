#pragma once
#include "console45.h"
#include "navigation.h"
#include "session5c.h"

// Core 0 owns the spare until it publishes OFFER. Only core 1 can swap.
// Consecutive idle samples exclude the ~31.5 us inter-byte gaps in 5A.
// At 250 MHz even one cycle per sample would require over 131 us.
enum { HANDOFF_IDLE, OFFER, ACCEPT, RETRY, IDLE_SAMPLES=32768 };
typedef struct {
    uint32_t state,expected;
    LivePak *next;
#ifdef CPAK_IDLE45
    uint32_t idle_key; // core 1 only
#endif
#ifdef CPAK_WATCH45
    uint32_t reads,high_water;
#endif
} Handoff;

static inline uint32_t handoff_state(const Handoff *h) {
    return __atomic_load_n(&h->state,__ATOMIC_ACQUIRE);
}

static inline void publish_state(Handoff *h,uint32_t state) {
    __atomic_store_n(&h->state,state,__ATOMIC_RELEASE);
}

// Core 1 only, after completing any write for this sample. Caller resets
// idle on every read. Never wait for another core or copy bytes here.
static inline void bus_step(Handoff *h,LivePak **active,uint32_t pins,unsigned *idle) {
    if(__atomic_load_n(&h->state,__ATOMIC_RELAXED)!=OFFER) {
        *idle=0;
        return;
    }
    __atomic_thread_fence(__ATOMIC_ACQUIRE);
#ifdef CPAK_WATCH45
    // One-based peak distinguishes receipt with zero idle samples from
    // never reaching this branch. No timers or waits in bus service.
    if(*idle>=__atomic_load_n(&h->high_water,__ATOMIC_RELAXED))
        __atomic_store_n(&h->high_water,*idle+1,__ATOMIC_RELAXED);
#endif
    if(__atomic_load_n(&(*active)->sequence,__ATOMIC_RELAXED)!=h->expected) {
        *idle=0;
        publish_state(h,RETRY);
        return;
    }
#ifdef CPAK_IDLE45
    // Never combine high and low runs. All-low requires the entire
    // sampled bus to stay unchanged. Ignore LED and other unrelated GPIOs.
    uint32_t key=CONTROL;
    if(!(pins&CONTROL)) key=pins&PROBE_BUS;
    else if((pins&(PROBE_OE|PROBE_WE))!=(PROBE_OE|PROBE_WE)) {
        *idle=0;
        return;
    }
    if(!*idle || h->idle_key!=key) {
        h->idle_key=key;
        *idle=0;
    }
#else
    if((pins&(PROBE_OE|PROBE_WE))!=(PROBE_OE|PROBE_WE)) {
        *idle=0;
        return;
    }
#endif
    if(++*idle==IDLE_SAMPLES) {
        *idle=0;
        *active=h->next;
        publish_state(h,ACCEPT);
    }
}

typedef struct {
    Console45 *store;
    LivePak *active,*spare;
    Handoff handoff;
    Configuration config;
    Selection choice;
    SaveClock clock;
    Button button;
    Led led;
    Action queue[8];
    unsigned count;
    PackSpan target;
    uint32_t offset;
    bool overflow;
} Live45;

bool live_start(Live45 *s,Console45 *store,LivePak *active,LivePak *spare,uint32_t ms);
void live_request(Live45 *s,Action action);
bool live_poll(Live45 *s,bool down,uint32_t ms,uint32_t us);
bool live_led(const Live45 *s,uint32_t ms);
