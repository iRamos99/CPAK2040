#include "volume.h"
#include "batch.h"
#include "tusb.h"
#include <stdio.h>
#include <assert.h>

static Volume disk;
static uint8_t flash[FLASH_BYTES],reply[FRAME],packet[FRAME];
static unsigned programs;
static bool locked,led;
static uint32_t tick=UINT32_MAX-200;
void batch_mount(Volume *v);
void tud_msc_read10_complete_cb(uint8_t lun);
int32_t tud_msc_read10_cb(uint8_t,uint32_t,uint32_t,uint8_t *,uint32_t);
Volume *usb_volume(void) { return &disk; }
uint32_t millis_now(void) { return tick; }
uint64_t get_rand_64(void) { return 1; } // matches synthetic Windows session
void gpio_put(unsigned pin,bool level) { assert(pin==25); led=level; }
uint32_t save_and_disable_interrupts(void) { assert(!locked && led); locked=true; return 1; }
void restore_interrupts(uint32_t flags) { assert(locked && flags==1); locked=false; }
void flash_range_erase(unsigned at,unsigned n) {
    assert(locked && disk.ejected && at>=SCRATCH && !(at%4096) && !(n%4096) && at<=sizeof flash-n);
    assert(at>=UNIT_BASE || at+n<=LAYOUT_BASE);
    memset(flash+at,255,n);
}
void flash_range_program(unsigned at,const uint8_t *bytes,unsigned n) {
    assert(locked && disk.ejected && !(at%256) && !(n%256) && at<=sizeof flash-n);
    memcpy(flash+at,bytes,n);
    ++programs;
}
const uint8_t *flash_at(uint32_t pos) { (void)pos; assert(0); return NULL; }
void tud_msc_set_sense(uint8_t l,uint8_t k,uint8_t a,uint8_t q) {
    (void)l; (void)k; (void)a; (void)q; assert(0);
}
static unsigned read_reply(void) {
    return tud_hid_get_report_cb(0,0,HID_REPORT_TYPE_FEATURE,reply,sizeof reply);
}
static void send(FILE *stream) {
    assert(fread(packet,1,64,stream)==64);
    tud_hid_set_report_cb(0,0,HID_REPORT_TYPE_FEATURE,packet,64);
}
int main(void) {
    FILE *stream=fopen(".build/batch.frames","rb");
    assert(stream && fread(flash,1,sizeof flash,stream)==sizeof flash);
    assert(mount_maintenance(&disk,0,(const uint8_t *)"ABCDEFGH",flash));
    batch_mount(&disk);
    assert(read_reply()==64 && !memcmp(reply,"HID1",4) && !memcmp(reply+8,disk.image+48,8));
    assert(tud_msc_read10_cb(0,0,0,reply,64)==64);
    for(unsigned i=0;i<7;i++) send(stream);
    assert(!read_reply() && !programs && !disk.ejected);
    tud_msc_read10_complete_cb(0);
    batch_mount(&disk);
    fseek(stream,sizeof flash,SEEK_SET);
    do {
        send(stream);
        assert(!batch_return_due(tick));
        assert(read_reply()==64 && reply[0]==packet[0] && !led && !locked);
    } while(packet[0]!=5);
    assert(disk.ejected && !batch_pending(flash) && programs==94);
    assert(!batch_return_due(tick+999) && batch_return_due(tick+1000));
    assert(!disk_read(&disk,0,0,reply,64));
    for(unsigned i=0;i<45;i++) {
        assert(fread(disk.image,1,UNIT_BYTES,stream)==UNIT_BYTES);
        assert(!memcmp(disk.image,flash+UNIT_BASE+i*UNIT_BYTES,UNIT_BYTES));
    }
    fclose(stream);
    puts("PASS actual HID callbacks with simulated flash, active read exclusion, final reply and reconnect timer across wrap");
}
