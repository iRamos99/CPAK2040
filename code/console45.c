#include "console45.h"

static bool blank(const uint8_t *p,unsigned size) {
    while(size--) if(*p++!=0xff) return false;
    return true;
}

bool console_clean(const uint8_t *flash) {
    return blank(flash+SAVE_META,SAVE_END-SAVE_META);
}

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
