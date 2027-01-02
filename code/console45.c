#include "console45.h"

static bool blank(const uint8_t *p,unsigned size) {
    while(size--) if(*p++!=0xff) return false;
    return true;
}

bool console_clean(const uint8_t *flash) {
#ifdef CPAK_CONSOLE_LAYOUT
    if(!blank(flash+SAVE_EXTRA_1,UNIT_BYTES) || !blank(flash+SAVE_EXTRA_2,UNIT_BYTES)) return false;
#endif
    return blank(flash+SAVE_META,SAVE_END-SAVE_META);
}

#ifdef CPAK_CONSOLE_LAYOUT
#include <stddef.h>

static bool console_destination(Console45 *c) {
    Configuration cfg;
    PackSpan pack;
    if(batch_pending(c->flash) || config_load(c->config,CONSOLE_MAX_SPAN,&cfg)!=MIRRORED ||
       !selection_verified(c->config,&cfg,&c->bank) || !layout_selection(&cfg.layout,c->bank,&pack) ||
       !layout_range(&cfg.layout,c->bank,0,pack.span*UNIT_BYTES,&c->offset)) return false;
    c->span=pack.span;
    c->generation=cfg.generation;
    return true;
}

static bool current(const Console45 *c) {
    Console45 actual=*c;
    return console_destination(&actual) && actual.bank==c->bank && actual.span==c->span &&
           actual.offset==c->offset && actual.generation==c->generation;
}

typedef struct {
    uint32_t magic,generation,bank,offset,span,crc[CONSOLE_MAX_SPAN],check;
    uint8_t zero[CONFIG_PAGE-9*sizeof(uint32_t)];
} Record96;
enum { RECORD96_MAGIC=0x364b5043 };
_Static_assert(sizeof(Record96)==CONFIG_PAGE,"single page commit");

static bool record_valid(const Console45 *c,const Record96 *r) {
    return r->magic==RECORD96_MAGIC && r->generation==c->generation && r->bank==c->bank &&
           r->offset==c->offset && r->span==c->span &&
           r->check==batch_crc((const uint8_t *)r,offsetof(Record96,check)) &&
           !memcmp(r->zero,(const uint8_t[sizeof r->zero]){0},sizeof r->zero) &&
           blank(c->flash+SAVE_META+CONFIG_PAGE,LAYOUT_SECTOR-CONFIG_PAGE);
}

static bool clear_journal(Console45 *c) {
    for(unsigned bank=0;bank<c->span;bank++) {
        unsigned at=console_journal_offset(bank);
        if(!blank(c->flash+at,UNIT_BYTES) &&
           (!c->replace(at,NULL,UNIT_BYTES) || !blank(c->flash+at,UNIT_BYTES))) return false;
    }
    return c->replace(SAVE_META,NULL,LAYOUT_SECTOR) && console_clean(c->flash);
}

static bool finish(Console45 *c,const Record96 *r,const uint8_t *snapshot) {
    if(!current(c) || !record_valid(c,r)) return false;
    // Check every staged bank before overwriting a destination. Once all
    // targets match the committed CRCs, the journal can resume cleanup.
    for(unsigned bank=c->span;bank<CONSOLE_MAX_SPAN;bank++)
        if(!blank(c->flash+console_journal_offset(bank),UNIT_BYTES)) return false;
    bool needs_write[CONSOLE_MAX_SPAN];
    for(unsigned bank=0;bank<c->span;bank++) {
        unsigned at=c->offset+bank*UNIT_BYTES;
        const uint8_t *data=snapshot+bank*UNIT_BYTES;
        const uint8_t *staged=c->flash+console_journal_offset(bank);
        if(batch_crc(data,UNIT_BYTES)==r->crc[bank] && !memcmp(data,staged,UNIT_BYTES)) {
            needs_write[bank]=memcmp(c->flash+at,data,UNIT_BYTES)!=0;
        } else {
            // Cleanup already erased this staged bank. The published
            // record still identifies the complete expected destination.
            if(batch_crc(c->flash+at,UNIT_BYTES)!=r->crc[bank]) return false;
            needs_write[bank]=false;
        }
    }
    for(unsigned bank=0;bank<c->span;bank++) {
        if(!needs_write[bank]) continue;
        unsigned at=c->offset+bank*UNIT_BYTES;
        const uint8_t *data=snapshot+bank*UNIT_BYTES;
        if(!c->replace(at,data,UNIT_BYTES) || memcmp(c->flash+at,data,UNIT_BYTES)) return false;
    }
    return clear_journal(c);
}

bool console_open(Console45 *c,uint8_t *image) {
    if(!console_destination(c)) return false;
    if(!console_clean(c->flash)) {
        Record96 r;
        memcpy(&r,c->flash+SAVE_META,sizeof r);
        if(!record_valid(c,&r)) return false;
        for(unsigned bank=0;bank<c->span;bank++)
            memcpy(image+bank*UNIT_BYTES,c->flash+console_journal_offset(bank),UNIT_BYTES);
        if(!finish(c,&r,image)) return false;
    }
    memcpy(image,c->flash+c->offset,c->span*UNIT_BYTES);
    return true;
}

bool console_save(Console45 *c,const uint8_t *snapshot) {
    if(!current(c) || !console_clean(c->flash)) return false;
    if(!memcmp(c->flash+c->offset,snapshot,c->span*UNIT_BYTES)) return true;
    Record96 r={.magic=RECORD96_MAGIC,.generation=c->generation,.bank=c->bank,.offset=c->offset,.span=c->span};
    for(unsigned bank=0;bank<c->span;bank++) {
        const uint8_t *data=snapshot+bank*UNIT_BYTES;
        unsigned at=console_journal_offset(bank);
        r.crc[bank]=batch_crc(data,UNIT_BYTES);
        if(!c->replace(at,data,UNIT_BYTES) || memcmp(c->flash+at,data,UNIT_BYTES)) return false;
    }
    r.check=batch_crc((const uint8_t *)&r,offsetof(Record96,check));
    return c->replace(SAVE_META,(const uint8_t *)&r,sizeof r) &&
           !memcmp(c->flash+SAVE_META,&r,sizeof r) && finish(c,&r,snapshot);
}
#else
static bool console_destination(const Console45 *c,unsigned *bank,uint32_t *offset) {
    Configuration cfg;
    return !batch_pending(c->flash) &&
        config_load(c->config,1,&cfg)==MIRRORED &&
        cfg.generation==STANDARD_GENERATION &&
        selection_verified(c->config,&cfg,bank) &&
        layout_range(&cfg.layout,*bank,0,UNIT_BYTES,offset) &&
        *offset>=UNIT_BASE && *offset<=LAYOUT_FLASH_BYTES-UNIT_BYTES &&
        !(*offset%UNIT_BYTES);
}

static bool current(const Console45 *c) {
    unsigned bank;
    uint32_t offset;
    return console_destination(c,&bank,&offset) && bank==c->bank && offset==c->offset;
}

typedef struct {
    uint32_t magic,bank,offset,crc,check;
    uint8_t padding[CONFIG_PAGE-20];
} Record;
_Static_assert(sizeof(Record)==CONFIG_PAGE,"single page commit");

static Record record(const Console45 *c,const uint8_t *image) {
    Record r={0x344b5043,c->bank,c->offset,batch_crc(image,UNIT_BYTES),0,{0}};
    r.check=batch_crc((const uint8_t *)&r,16);
    return r;
}

// Validate the complete record before touching the selected Pak. Replaying
// the same snapshot after a reset is harmless if the target already matches.
static bool finish(Console45 *c,const uint8_t *image) {
    const uint8_t *f=c->flash;
    Record expected=record(c,image);
    if(!current(c) || memcmp(f+SAVE_META,&expected,sizeof expected) ||
       !blank(f+SAVE_META+CONFIG_PAGE,LAYOUT_SECTOR-CONFIG_PAGE) ||
       memcmp(f+SAVE_DATA,image,UNIT_BYTES)) return false;
    if(memcmp(f+c->offset,image,UNIT_BYTES) &&
       (!c->replace(c->offset,image,UNIT_BYTES) ||
        memcmp(f+c->offset,image,UNIT_BYTES))) return false;
    // Invalidate first. Unknown fragments after interrupted cleanup block
    // further operations rather than guessing which data is authoritative.
    return c->replace(SAVE_META,NULL,LAYOUT_SECTOR) &&
           blank(f+SAVE_META,LAYOUT_SECTOR) &&
           c->replace(SAVE_DATA,NULL,UNIT_BYTES) && console_clean(f);
}

bool console_open(Console45 *c,uint8_t *image) {
    if(!console_destination(c,&c->bank,&c->offset)) return false;
    if(!console_clean(c->flash)) {
        memcpy(image,c->flash+SAVE_DATA,UNIT_BYTES);
        if(!finish(c,image)) return false;
    }
    memcpy(image,c->flash+c->offset,UNIT_BYTES);
    return true;
}

bool console_save(Console45 *c,const uint8_t *snapshot) {
    if(!current(c) || !console_clean(c->flash)) return false;
    if(!memcmp(c->flash+c->offset,snapshot,UNIT_BYTES)) return true;
    Record r=record(c,snapshot);
    return c->replace(SAVE_DATA,snapshot,UNIT_BYTES) &&
           !memcmp(c->flash+SAVE_DATA,snapshot,UNIT_BYTES) &&
           c->replace(SAVE_META,(const uint8_t *)&r,sizeof r) &&
           finish(c,snapshot);
}
#endif
