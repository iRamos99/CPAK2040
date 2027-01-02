#include "pico/stdlib.h"
#include "pico/rand.h"
#include "hardware/flash.h"
#include "hardware/sync.h"
#include "tusb.h"
#include "volume.h"
#include "batch.h"

#ifdef CPAK_UNIFIED
extern uint32_t millis_now(void);
static bool finishing;
static uint32_t finish_time;
bool batch_return_due(uint32_t now) {
    return finishing && !msc_read_active() && now-finish_time>=1000;
}
#endif
static Batch batch;
static Volume *disk;
static uint8_t reply[FRAME];
#ifdef CPAK_CONSOLE_LAYOUT
#include "console_memory.h"
#define batch_stage (console_memory.usb.stage)
#else
static uint8_t stage[UNIT_BYTES];
#define batch_stage stage
#endif

static bool replace(unsigned at,const uint8_t *data,unsigned n) {
    if(!disk || !disk->snapshot || disk->writable || !batch.offline) return false;
    bool log=at==LOG_A || at==LOG_B;
#ifdef CPAK_USB_LAYOUT
    bool metadata=at==LAYOUT_BASE || at==LAYOUT_BASE+LAYOUT_SECTOR || at==SELECTION_BASE;
    if(metadata && (!batch.armed || batch.next!=TOTAL_UNITS || memcmp(batch.plan,"CPB2",4))) return false;
    log|=metadata;
    if(!gpio_get(PICO_VBUS_PIN)) return false;
#endif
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
    batch=(Batch){.flash=v->snapshot,.stage=batch_stage,.replace=replace,
                  .selected=v->target,.session=get_rand_64()};
#ifdef CPAK_UNIFIED
    if(!batch.session) { batch_disconnect(); return; }
    memcpy(v->image+48,&batch.session,8);
    uint32_t report_crc=batch_crc(v->image,60);
    memcpy(v->image+60,&report_crc,4);
#endif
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
#ifdef CPAK_UNIFIED
    // Let Windows receive the final status before dropping the pull-up.
    if(reply[0]==5 && !finishing) {
        finishing=true;
        finish_time=millis_now();
    }
#endif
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
#ifdef CPAK_UNIFIED
    if(finishing || (data[0]==2 && msc_read_active())) {
        batch_disconnect();
        return;
    }
#endif
    batch_frame(&batch,data,reply);
}

