#include "pico/stdlib.h"
#include "pico/rand.h"
#include "hardware/flash.h"
#include "hardware/sync.h"
#include "tusb.h"
#include "volume.h"
#include "batch.h"

static Batch batch;
static Volume *disk;
static uint8_t reply[FRAME];
static uint8_t stage[UNIT_BYTES];

static bool replace(unsigned at,const uint8_t *data,unsigned n) {
    if(!disk || !disk->snapshot || disk->writable || !batch.offline) return false;
    bool log=at==LOG_A || at==LOG_B;
    if(log ? n!=PLAN_SIZE : (n!=UNIT_BYTES || (at!=SCRATCH &&
       (batch.next>=TOTAL_UNITS || at!=UNIT_BASE+batch.next*UNIT_BYTES)))) return false;
    disk->ejected=true;
    gpio_put(25,true);
    uint32_t ints=save_and_disable_interrupts();
    flash_range_erase(at,log?LAYOUT_SECTOR:UNIT_BYTES);
    flash_range_program(at,data,n);
    restore_interrupts(ints);
    bool ok=!memcmp(batch.flash+at,data,n);
    gpio_put(25,!ok);
    return ok;
}

void batch_disconnect(void) {
    disk=NULL;
    batch.session=0;
    memset(reply,0,sizeof reply);
}

void batch_mount(Volume *v) {
    batch_disconnect();
    if(!v->snapshot || v->writable || v->ejected || batch.offline) return;
    disk=v;
    batch=(Batch){.flash=v->snapshot,.stage=stage,.replace=replace,
                  .selected=v->target,.session=get_rand_64()};
    memcpy(batch.board,v->image+8,8);
    memcpy(reply,"HID1",4);
    reply[4]=batch_pending(batch.flash);
    memcpy(reply+8,&batch.session,8);
    memcpy(reply+16,batch.board,8);
    memcpy(reply+24,v->image+40,4);
    uint32_t crc=batch_crc(reply,60);
    memcpy(reply+60,&crc,4);
}

uint16_t tud_hid_get_report_cb(uint8_t itf,uint8_t id,hid_report_type_t type,
                               uint8_t *out,uint16_t size) {
    if(!disk || itf || id || type!=HID_REPORT_TYPE_FEATURE || size<FRAME) return 0;
    memcpy(out,reply,FRAME);
    return FRAME;
}
void tud_hid_set_report_cb(uint8_t itf,uint8_t id,hid_report_type_t type,
                           uint8_t const *data,uint16_t size) {
    if(!disk || itf || id || type!=HID_REPORT_TYPE_FEATURE || size!=FRAME ||
       (disk->ejected && !batch.offline)) {
        batch_disconnect();
        return;
    }
    batch_frame(&batch,data,reply);
}

