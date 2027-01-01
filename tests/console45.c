#include "console45.h"
#include "live45.h"
#include <assert.h>
#include <stdio.h>
#ifdef CPAK_WATCH45
#include "watch45.h"
static void watch_test(void) {
    static LivePak first,second;
    LivePak *owner=&first;
    Handoff h={.state=OFFER,.next=&second,.reads=UINT32_MAX-10};
    Watch45 w={0};
    unsigned idle=0;
    uint32_t start=UINT32_MAX-500;
    watch_poll(&w,&h,CONTROL,0,start);
    assert(!w.ready);
    for(unsigned i=0;i<128;i++) bus_step(&h,&owner,CONTROL,&idle);
    bus_step(&h,&owner,0,&idle);
    h.reads+=32;
    watch_poll(&w,&h,0,3,start+1999);
    assert(!w.ready);
    watch_poll(&w,&h,0,3,start+2000);
    assert(w.ready && w.peak==128 && w.read_count==32 && w.write_count==3);
    unsigned expected[]={4,1,2,3,2};
    for(unsigned t=0;t<REPORT_MS*2;t++) {
        unsigned phase=t%REPORT_MS;
        bool on=phase<800;
        for(unsigned g=0;g<5;g++)
            for(unsigned j=0;j<expected[g];j++)
                on|=phase-(1600+g*2400+j*200)<100;
        assert(watch_led(&w,start+2000+t)==on);
    }
    for(unsigned i=0;i<IDLE_SAMPLES;i++) bus_step(&h,&owner,CONTROL,&idle);
    watch_poll(&w,&h,CONTROL,3,4000);
    assert(!w.running && owner==&second && h.state==ACCEPT);
    h=(Handoff){.state=OFFER};
    watch_poll(&w,&h,0,0,5000);
    watch_poll(&w,&h,0,0,7000);
    assert(w.pulses[0]==1);
    w=(Watch45){0};
    bus_step(&h,&owner,0,&idle);
    watch_poll(&w,&h,0,0,8000);
    watch_poll(&w,&h,0,0,10000);
    assert(w.pulses[0]==2 && w.pulses[1]==1 && w.pulses[2]==1);
    puts("PASS handoff receipt, idle peak, control levels, traffic, wrap, LED frames and exit");
}
#endif
static LivePak *inject;
#ifdef CPAK_IDLE45
static void idle_test(const char *trace) {
    static LivePak a,b;
    LivePak *owner=&a;
    Handoff h={.state=OFFER,.next=&b};
    unsigned idle=0;
    for(unsigned i=1;i<IDLE_SAMPLES;i++) bus_step(&h,&owner,CONTROL,&idle);
    for(unsigned i=1;i<IDLE_SAMPLES;i++) bus_step(&h,&owner,0xfff,&idle);
    assert(owner==&a && idle==IDLE_SAMPLES-1);
    bus_step(&h,&owner,0xffe,&idle);
    assert(idle==1);
    bus_step(&h,&owner,0xffe|DATA_BITS,&idle);
    assert(idle==1);
    for(unsigned k=1;k<=5;k++) {
        bus_step(&h,&owner,k<<26,&idle);
        assert(!idle);
    }
    for(unsigned i=1;i<IDLE_SAMPLES;i++) bus_step(&h,&owner,0,&idle);
    live_write(owner,0,1);
    bus_step(&h,&owner,0,&idle);
    assert(owner==&a && h.state==RETRY && !idle);
    h.expected=published(owner);
    publish_state(&h,OFFER);
    for(unsigned i=0;i<IDLE_SAMPLES;i++) bus_step(&h,&owner,0xfff|((i&1)<<25),&idle);
    assert(owner==&b && h.state==ACCEPT);
    puts("PASS independent idle runs, address/data reset, late write and LED exclusion");
    if(!trace) return;
    FILE *f=fopen(trace,"rb");
    char magic[8];
    static uint32_t pins[4096];
    assert(f && fread(magic,1,8,f)==8 && !memcmp(magic,"CPAKTR02",8));
    for(unsigned w=0;w<4;w++) {
        if(w==1) continue; // Retry secondary timed out
        assert(!fseek(f,256+4*((w/2)*15360+(w%2)*4096),SEEK_SET));
        assert(fread(pins,4,4096,f)==4096);
        for(unsigned step=1;step<=32;step++) for(unsigned phase=0;phase<step;phase++) {
            owner=&a;
            idle=0;
            h=(Handoff){.state=OFFER,.next=&b,.expected=published(owner)};
            uint32_t older=0,last=0;
            for(unsigned i=phase;i<4096;i+=step) {
                if(bench_read(pins[i])) { idle=older=last=0; continue; }
                if(bench_write(older,last,pins[i])) live_write(owner,last&PROBE_ADDR,last>>15);
                bus_step(&h,&owner,pins[i],&idle);
                older=last;
                last=pins[i];
            }
            assert(owner==&a && h.state==(w==3?RETRY:OFFER));
            assert(idle<4096/step);
        }
    }
    fclose(f);
    puts("PASS 5A.3 captured strobes reset idle and selected writes reject offers");
}
#endif

static uint8_t flash[LAYOUT_FLASH_BYTES],before[LAYOUT_FLASH_BYTES];
static uint8_t active[UNIT_BYTES],copy[UNIT_BYTES];
static unsigned calls,cut,corrupt;
static const uint8_t *read_page(uint32_t at) {
    assert(at>=LAYOUT_BASE && at<UNIT_BASE);
    return flash+at;
}
static bool metadata(uint32_t at,const uint8_t *p) {
    memcpy(flash+at,p,CONFIG_PAGE);
    return true;
}
static bool write_at(uint32_t at,const uint8_t *p,unsigned size) {
    assert((at==SAVE_META && size==(p?CONFIG_PAGE:LAYOUT_SECTOR)) ||
           (size==UNIT_BYTES && (at==SAVE_DATA ||
           (p && at>=UNIT_BASE && at<=LAYOUT_FLASH_BYTES-UNIT_BYTES && at%UNIT_BYTES==0))));
    calls++;
    if(inject) {
        live_write(inject,2,98);
        inject=NULL;
    }
    if(at>=UNIT_BASE) {
        assert(!memcmp(flash+SAVE_DATA,p,size));
        memset(flash+at,255,size);
    }
    if(calls==cut) return false;
    if(p) memcpy(flash+at,p,size);
    else memset(flash+at,255,size);
    if(calls==corrupt) flash[at+size-1]^=1;
    return true;
}
static bool usb_load(uint32_t at,uint8_t *dst,uint32_t size) {
    assert(at>=UNIT_BASE && at<=sizeof flash-UNIT_BYTES && size==UNIT_BYTES);
    memcpy(dst,flash+at,size);
    return true;
}
static bool no_store(uint32_t at,const uint8_t *src,uint32_t size) {
    (void)at; (void)src; (void)size;
    assert(false);
    return false;
}
static Console45 boot(void) {
    return (Console45){.flash=flash,.config={read_page,NULL},.replace=write_at};
}
static void switching(ConfigIO io,Configuration *cfg) {
    static LivePak a,b;
    LivePak *owner=&a;
    Live45 s;
    Console45 c=boot();
    c.config=io;
    assert(selection_save(io,cfg,0) && console_open(&c,a.bytes));
    assert(live_start(&s,&c,&a,&b,0));
    live_request(&s,BACKUP);
    live_request(&s,RESTORE);
    live_request(&s,MAINTENANCE);
    assert(!s.count);
    live_request(&s,NEXT);
    assert(live_poll(&s,false,1,1) && s.handoff.state==OFFER);
    unsigned idle=0;
    live_write(owner,1,97);
    bus_step(&s.handoff,&owner,CONTROL,&idle);
    assert(s.handoff.state==RETRY && live_poll(&s,false,2,2));
    assert(live_led(&s,2) && c.bank==0 && s.count==1);
    inject=owner;
    assert(live_poll(&s,false,5002,5000002) && live_led(&s,5002));
    assert(flash[UNIT_BASE+1]==97 && flash[UNIT_BASE+2]==0);
    assert(live_poll(&s,false,5003,5000003));
    assert(live_poll(&s,false,10003,10000003) && flash[UNIT_BASE+2]==98);
    assert(live_poll(&s,false,10004,10000004));
    for(unsigned i=1;i<IDLE_SAMPLES;i++) bus_step(&s.handoff,&owner,CONTROL,&idle);
    bus_step(&s.handoff,&owner,PROBE_WE,&idle);
    assert(!idle && owner==&a);
    for(unsigned i=0;i<IDLE_SAMPLES;i++) bus_step(&s.handoff,&owner,CONTROL,&idle);
    assert(owner==&b && owner->bytes[1]==1);
    live_write(owner,1,99);
    assert(live_poll(&s,false,10005,10005000) && c.bank==1 && live_led(&s,10005));
    assert(live_poll(&s,false,12005,12005000) && s.choice.saved==1);
    assert(live_poll(&s,false,15005,15005000));
    assert(console_open(&c,active) && c.bank==1 && active[1]==99 && flash[UNIT_BASE+1]==97);
    for(unsigned i=0;i<9;i++) live_request(&s,NEXT);
    assert(s.overflow && !s.count);
    live_write(owner,1,100);
    assert(live_poll(&s,false,16000,16000000) && live_poll(&s,false,21000,21000000));
    assert(flash[UNIT_BASE+UNIT_BYTES+1]==100);
    // Re-selecting P09 confirms button decoding without any bus samples.
    assert(selection_save(io,cfg,COMPAT_PACK) && console_open(&c,a.bytes));
    assert(live_start(&s,&c,&a,&b,0));
    calls=0;
    for(unsigned ms=6000;ms<=7075;ms++)
        assert(live_poll(&s,ms<6800 && ms%200<100,ms,ms*1000));
    assert(!s.count && !calls && s.handoff.state==HANDOFF_IDLE);
    for(unsigned i=0;i<10;i++)
        assert(live_led(&s,7075+i*2*FAST)==(i<9));
    // Model the reported reverse order with both strobes held low.
    assert(live_start(&s,&c,&a,&b,0));
    owner=&a;
    idle=0;
    for(unsigned ms=6000;ms<=10000;ms++) {
        bool tap=ms<6100 || (ms>=8000 && ms<8800 && ms%200<100);
        assert(live_poll(&s,tap,ms,ms*1000));
        bus_step(&s.handoff,&owner,0,&idle);
        assert(!live_led(&s,ms));
    }
    assert(s.count==2 && s.queue[0]==NEXT && s.queue[1]==COMPAT);
    assert(s.handoff.state==OFFER && owner==&a && c.bank==COMPAT_PACK && !calls);
    puts("PASS reproduced silent NEXT then COMPAT under simulated low strobes");
    assert(selection_save(io,cfg,0));
    puts("PASS late write retry, idle gating, save races, reboot and queue overflow");
}
int main(int argc,char **argv) {
#ifdef CPAK_IDLE45
    idle_test(argc==3?argv[2]:NULL);
#endif
#ifdef CPAK_WATCH45
    watch_test();
#endif
    ConfigIO io={read_page,metadata};
    Configuration cfg;
    memset(flash,255,sizeof flash);
    assert(provision_standard(io));
    assert(config_load(io,1,&cfg)==MIRRORED);
    for(unsigned i=0;i<TOTAL_UNITS;i++) memset(flash+UNIT_BASE+i*UNIT_BYTES,i,UNIT_BYTES);
    Console45 c=boot();
    assert(!console_open(&c,active)); // erased selection cannot authorize a write
    switching(io,&cfg);
    for(unsigned i=0;i<TOTAL_UNITS;i++) {
        assert(selection_save(io,&cfg,i));
        memcpy(before,flash,sizeof flash);
        calls=0;
        assert(console_open(&c,active) && c.bank==i && active[0]==i);
        assert(console_save(&c,active) && !calls);
        memset(copy,100+i,sizeof copy);
        assert(console_save(&c,copy) && calls==5);
        memcpy(before+UNIT_BASE+i*UNIT_BYTES,copy,sizeof copy);
        assert(!memcmp(before,flash,sizeof flash));
        c=boot();
        assert(console_open(&c,active) && !memcmp(active,copy,sizeof copy));
    }
    assert(selection_save(io,&cfg,8));
    assert(console_open(&c,active));
    calls=0;
    assert(selection_save(io,&cfg,9));
    assert(!console_save(&c,copy) && !calls);
    assert(selection_save(io,&cfg,8));
    memcpy(before,flash,sizeof flash);
    unsigned bad[]={SELECTION_BASE,LAYOUT_BASE,LOG_A,LOG_B,SAVE_META,SAVE_DATA};
    for(unsigned i=0;i<sizeof bad/sizeof bad[0];i++) {
        flash[bad[i]]^=1;
        assert(!console_save(&c,copy) && !console_open(&c,active) && !calls);
        flash[bad[i]]^=1;
    }
    for(unsigned i=1;i<=5;i++) {
        memcpy(flash,before,sizeof flash);
        calls=0;
        corrupt=i;
        assert(!console_save(&c,copy));
        assert(calls==i);
        if(i<3) assert(!memcmp(before+UNIT_BASE,flash+UNIT_BASE,sizeof flash-UNIT_BASE));
    }
    corrupt=0;
    for(unsigned i=1;i<=5;i++) {
        memcpy(flash,before,sizeof flash);
        cut=i;
        calls=0;
        assert(!console_save(&c,copy));
        cut=0;
        Console45 next=boot();
        if(i==3) { // valid pending record and erased destination
            assert(selection_save(io,&cfg,7));
            assert(!console_open(&next,active));
            assert(selection_save(io,&cfg,8));
            flash[SAVE_DATA]^=1;
            assert(!console_open(&next,active));
            flash[SAVE_DATA]^=1;
        }
        if(i==2 || i==5) {
            assert(!console_open(&next,active) && !console_clean(flash));
        } else {
            assert(console_open(&next,active) && console_clean(flash));
            assert(!memcmp(active,i==1?before+c.offset:copy,UNIT_BYTES));
        }
    }
    if(argc>=2) {
        FILE *f=fopen(argv[1],"rb");
        assert(f && fread(flash,1,sizeof flash,f)==sizeof flash);
        fclose(f);
        if(erased(flash+SELECTION_BASE,LAYOUT_SECTOR)) {
            assert(!console_open(&c,active));
            memcpy(before,flash,sizeof flash);
            Navigation nav;
            assert(nav_start(&nav,(NavigationIO){io,usb_load,no_store},1,
                             active,copy,UNIT_BYTES,0));
            for(unsigned ms=0;ms<=3000;ms++)
                assert(nav_poll(&nav,ms>=100 && ms<200,ms)==
                       (ms==200+DEBOUNCE_MS+SHORT_GAP?NEXT:NONE));
            assert(nav.choice.saved==1 && !nav.fault && console_open(&c,active) && c.bank==1);
            assert(!memcmp(before,flash,SELECTION_BASE));
            assert(!memcmp(before+UNIT_BASE,flash+UNIT_BASE,sizeof flash-UNIT_BASE));
            puts("PASS erased selection blocked, simulated USB tap persisted F01P02 only");
        }
        memcpy(before,flash,sizeof flash);
        assert(console_open(&c,active));
        unsigned original=c.bank;
        active[123]^=1;
        assert(console_save(&c,active));
        before[c.offset+123]^=1;
        assert(!memcmp(before,flash,sizeof flash));
        printf("PASS archived unit %u simulated update, all other bytes unchanged\n",original);
        static LivePak first,second;
        LivePak *owner=&first;
        Live45 s;
        c.config=io;
        assert(console_open(&c,first.bytes) && live_start(&s,&c,&first,&second,0));
        for(unsigned ms=0;ms<=500;ms++)
            assert(live_poll(&s,ms>=20 && ms<120,ms,ms*1000));
        assert(s.handoff.state==OFFER);
        unsigned idle=0;
        for(unsigned i=0;i<IDLE_SAMPLES;i++) {
#ifdef CPAK_IDLE45
            bus_step(&s.handoff,&owner,0xfff,&idle);
#else
            bus_step(&s.handoff,&owner,CONTROL,&idle);
#endif
        }
        assert(live_poll(&s,false,501,501000) && live_poll(&s,false,2501,2501000));
        assert(console_open(&c,active) && c.bank==original/FOLDER_UNITS*FOLDER_UNITS+
               (original+1)%FOLDER_UNITS && !memcmp(active,owner->bytes,UNIT_BYTES));
        assert(!memcmp(before+UNIT_BASE,flash+UNIT_BASE,sizeof flash-UNIT_BASE));
        printf("PASS simulated 100 ms tap followed by continuous idle, reboot unit %u\n",c.bank);
    }
    puts("PASS 45 isolated console destinations, invalid metadata, pending batch, write faults and recovery");
}
