#include <assert.h>
#include <stdio.h>
static void inject(unsigned i);
#define TEST_SNAPSHOT_HOOK(i) inject(i)
#include "session5c.h"

static LivePak live;
static uint8_t image[2*SLOT_BYTES],copy[TEST_BYTES];
static unsigned calls,mode;
static bool interrupt_copy;

static void inject(unsigned i) {
    if(interrupt_copy && i==TEST_BYTES/2) live_write(&live,0,42);
}

static bool store(unsigned slot,const TestHeader *h,const uint8_t *src) {
    assert(slot<2 && h->slot==slot);
    calls++;
    uint8_t *p=image+slot*SLOT_BYTES;
    memset(p,255,SLOT_BYTES);
    if(mode==1) return false;
    memcpy(p+META_BYTES,src,TEST_BYTES);
    if(mode==2) return false;
    if(mode==3) live_write(&live,0,77);
    memcpy(p,h,sizeof *h);
    if(mode==4) p[META_BYTES+3]^=1;
    if(mode==5) p[20]^=1;
    return true;
}

int main(void) {
    memset(image,255,sizeof image);
    bench_init_image(live.bytes,TEST_BANKS);
    if(TEST_BANKS==2) {
        assert(live.bytes[32+26]==2 && live.bytes[257]==107 && live.bytes[513]==125);
        assert(!memcmp(live.bytes+256,live.bytes+768,512));
    }
    uint32_t gen=99;
    assert(scan_slots(image,&gen) && gen==0);
    SaveClock clock={0};
    uint32_t start=UINT32_MAX-17;
    assert(!snapshot_due(&clock,0,start));
    live_write(&live,TEST_BYTES-1,99);
    assert(!snapshot_due(&clock,2,start));
    assert(!snapshot_due(&clock,2,start+QUIET_US-1));
    assert(snapshot_due(&clock,2,start+QUIET_US));
    assert(!freeze(&live,1,copy));
    interrupt_copy=true;
    assert(!freeze(&live,2,copy));
    interrupt_copy=false;
    assert(!freeze(&live,2,copy));
    assert(!snapshot_due(&clock,4,0) && snapshot_due(&clock,4,QUIET_US));
    assert(freeze(&live,4,copy) && copy[0]==42 && copy[TEST_BYTES-1]==99);
    mode=3;
    assert(persist(image,&gen,copy,store) && gen==1 && calls==1);
    clock.saved=4;
    assert(published(&live)==6 && copy[0]==42 && image[META_BYTES]==42);
    assert(!snapshot_due(&clock,6,0) && snapshot_due(&clock,6,QUIET_US));
    assert(persist(image,&gen,copy,store) && calls==1);
    mode=0;
    assert(freeze(&live,6,copy) && persist(image,&gen,copy,store) && gen==2);
    assert(image[SLOT_BYTES+META_BYTES]==77);
    assert(image[SLOT_BYTES+META_BYTES+TEST_BYTES-1]==99);
    assert(image[META_BYTES]==42);
    uint32_t boot;
    assert(scan_slots(image,&boot) && boot==2);
    static uint8_t previous[sizeof image];
    memcpy(previous,image,sizeof image);
    copy[0]=111;
    for(mode=1;mode<=5;mode++) {
        if(mode==3) continue;
        memcpy(image,previous,sizeof image);
        assert(!persist(image,&gen,copy,store) && gen==2);
        assert(!memcmp(image+SLOT_BYTES,previous+SLOT_BYTES,SLOT_BYTES));
        if(mode==1) assert(scan_slots(image,&boot) && boot==2);
        else assert(!scan_slots(image,&boot));
    }
    memcpy(image,previous,sizeof image);
    mode=0;
    assert(persist(image,&gen,copy,store) && gen==3);
    assert(scan_slots(image,&boot) && boot==3 && image[META_BYTES]==111);
    unsigned before=calls;
    gen=2;
    assert(!persist(image,&gen,copy,store));
    image[512]=0;
    assert(!scan_slots(image,&boot));
    assert(inspect_slot(image,2,&boot)<0);
    memset(image,255,sizeof image);
    image[sizeof image-1]=0;
    gen=0;
    assert(!persist(image,&gen,copy,store) && calls==before);
    live.sequence=UINT32_MAX-1;
    live_write(&live,1,9);
    assert(published(&live)==0 && freeze(&live,0,copy) && copy[1]==9);
    printf("PASS %u-bank isolation, quiet interval, snapshot races, interrupted and corrupt saves, reboot selection\n",TEST_BANKS);
}
