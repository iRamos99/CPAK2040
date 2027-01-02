#include "fixture_bank.h"
#include "live45.h"
#include <assert.h>
#include <stdio.h>

static uint8_t flash[LAYOUT_FLASH_BYTES], baseline[LAYOUT_FLASH_BYTES];
static uint8_t desired[CONSOLE_MAX_SPAN*UNIT_BYTES], loaded[sizeof desired];
static LivePak a,b;
static unsigned writes, cut, span;
static uint32_t selected_offset;

static const uint8_t *read_page(uint32_t at) { return flash+at; }
static bool metadata(uint32_t at,const uint8_t *page) {
    assert(at>=LAYOUT_BASE && at<UNIT_BASE && !(at%LAYOUT_SECTOR));
    memset(flash+at,255,LAYOUT_SECTOR);
    memcpy(flash+at,page,CONFIG_PAGE);
    return true;
}

static bool replace(uint32_t at,const uint8_t *data,unsigned size) {
    bool staged=false;
    for(unsigned i=0;i<span;i++)
        if(at==console_journal_offset(i)) staged=true;
    bool target=at>=selected_offset && at-selected_offset<span*UNIT_BYTES && !(at%UNIT_BYTES);
    assert(at==SAVE_META ? size==(data?CONFIG_PAGE:LAYOUT_SECTOR) : size==UNIT_BYTES && (staged || (target && data)));
    ++writes;
    if(target || !data) memset(flash+at,255,!data && writes==cut?CONFIG_PAGE/2:size);
    if(writes==cut) {
        if(data) memcpy(flash+at,data,size/2);
        return false;
    }
    if(data) memcpy(flash+at,data,size);
    return true;
}

static const ConfigIO io={read_page,metadata};
static Console45 open_on_reboot(void) {
    return (Console45){.flash=flash,.config=io,.replace=replace};
}

static void safety(void) {
    assert(!memcmp(flash+UNIT_BASE,baseline+UNIT_BASE,selected_offset-UNIT_BASE));
    unsigned end=selected_offset+span*UNIT_BYTES;
    assert(!memcmp(flash+end,baseline+end,LAYOUT_FLASH_BYTES-end));
    assert(!memcmp(flash+LAYOUT_BASE,baseline+LAYOUT_BASE,UNIT_BASE-LAYOUT_BASE));
    assert(!memcmp(flash+0x1e000,baseline+0x1e000,0x40000-0x1e000));
}

static void check_cuts(void) {
    for(unsigned after=1;after<=11;after++) {
        memcpy(flash,baseline,sizeof flash);
        Console45 c=open_on_reboot();
        assert(console_open(&c,loaded) && c.span==3 && c.bank==2 && c.offset==selected_offset);
        assert(!memcmp(loaded,baseline+selected_offset,sizeof loaded));
        writes=0;
        cut=after;
        assert(!console_save(&c,desired));
        safety();
        cut=0;
        Console45 restarted=open_on_reboot();
        if(after<=4) {
            assert(!console_open(&restarted,loaded));
            assert(!memcmp(flash+selected_offset,baseline+selected_offset,sizeof desired));
        } else if(after==11) {
            assert(!console_open(&restarted,loaded));
            assert(!memcmp(flash+selected_offset,desired,sizeof desired));
        } else {
            assert(console_open(&restarted,loaded) && !memcmp(loaded,desired,sizeof loaded));
            assert(console_clean(flash));
        }
        safety();
    }
}

static bool select_bank(unsigned value,unsigned width,unsigned *bank) {
    FixtureBankCommand request={0};
    for(unsigned i=0;i<FIXTURE_BANK_BYTES;i++)
        if(fixture_bank_byte_limit(&request,i,value,100+33*i,width,bank)) return i==31;
    return false;
}

int main(void) {
    memset(flash,255,sizeof flash);
    Configuration cfg={.layout={{0x25,255,255,255,255},3},.generation=4};
    assert(config_provision(io,&cfg) && selection_save(io,&cfg,2));
    span=3;
    selected_offset=UNIT_BASE+2*UNIT_BYTES;
    for(unsigned i=0;i<TOTAL_UNITS;i++) memset(flash+UNIT_BASE+i*UNIT_BYTES,10+i,UNIT_BYTES);
    memset(flash+0x1e000,0xaa,0x22000); // Retained 64 KiB diagnostic data.
    for(unsigned i=0;i<span;i++) memset(desired+i*UNIT_BYTES,0xa0+i,UNIT_BYTES);
    memcpy(baseline,flash,sizeof flash);
    check_cuts();

    memcpy(flash,baseline,sizeof flash);
    Console45 c=open_on_reboot();
    Live45 s;
    LivePak *owner=&a;
    assert(console_open(&c,a.bytes) && console_save(&c,desired) && console_open(&c,a.bytes));
    assert(live_start(&s,&c,&a,&b,0));
    unsigned bank=99;
    assert(!select_bank(2,2,&bank) && bank==99);
    assert(!select_bank(0xfe,3,&bank) && bank==99);
    assert(select_bank(2,3,&bank) && bank==2);
    live_write(owner,bank*UNIT_BYTES+UNIT_BYTES-1,63);
    assert(live_poll(&s,false,10,10000) && live_led(&s,10));
    live_request(&s,COMPAT);
    assert(live_poll(&s,false,5010,5010000) && handoff_state(&s.handoff)==HANDOFF_IDLE);
    assert(flash[selected_offset+3*UNIT_BYTES-1]==63 && console_clean(flash));
    assert(live_poll(&s,false,5011,5011000) && handoff_state(&s.handoff)==OFFER);
    unsigned idle=0;
    for(unsigned i=1;i<IDLE_SAMPLES;i++) bus_step(&s.handoff,&owner,0,&idle);
    assert(owner==&a);
    bus_step(&s.handoff,&owner,0,&idle);
    assert(owner==&b && owner->span==1);
    assert(!select_bank(1,owner->span,&bank));
    assert(live_poll(&s,false,5012,5012000) && c.bank==8 && c.span==1);
    assert(live_poll(&s,false,7012,7012000));
    span=1;
    selected_offset=UNIT_BASE+8*UNIT_BYTES;
    live_write(owner,0,99);
    assert(live_poll(&s,false,7013,7013000));
    assert(live_poll(&s,false,12013,12013000));
    assert(console_clean(flash) && flash[selected_offset]==99 && flash[selected_offset+UNIT_BYTES]==19);
    puts("PASS three-bank selection, interrupted saves, reboot recovery, 96 KiB pending saves and P09 handoff");
}
