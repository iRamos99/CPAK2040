#include "navigation.h"
#include "volume.h"
#include "tusb.h"
#include <assert.h>
#include <stdio.h>

static Volume v;
static uint8_t flash[FLASH_BYTES];
Volume *usb_volume(void) { return &v; }
uint32_t millis_now(void) { return 0; }
const uint8_t *flash_at(uint32_t offset) { (void)offset; assert(false); return NULL; }
void tud_msc_set_sense(uint8_t lun,uint8_t key,uint8_t asc,uint8_t q) {
    assert(!lun && key==SCSI_SENSE_DATA_PROTECT && asc==0x27 && !q);
}
bool tud_msc_is_writable_cb(uint8_t);
int32_t tud_msc_write10_cb(uint8_t,uint32_t,uint32_t,uint8_t *,uint32_t);
int32_t tud_msc_read10_cb(uint8_t,uint32_t,uint32_t,uint8_t *,uint32_t);
void tud_msc_read10_complete_cb(uint8_t);

static Action gesture(unsigned n,unsigned duration) {
    Button b={0};
    uint32_t t=UINT32_MAX-100;
    for(unsigned i=0;i<n;i++) {
        assert(!sample_configurable(&b,true,t));
        assert(!sample_configurable(&b,false,t+4));
        assert(!sample_configurable(&b,true,t+7));
        t+=7;
        assert(!sample_configurable(&b,true,t+25));
        assert(!sample_configurable(&b,false,t+duration));
        assert(!sample_configurable(&b,false,t+duration+25));
        t+=duration+90;
    }
    assert(!sample_configurable(&b,false,t+284));
    return sample_configurable(&b,false,t+285);
}

int main(void) {
    Button mixed={0};
    for(unsigned t=0;t<=2700;t++) {
        bool raw=t<80 || (t>=160 && t<2210);
        assert(sample_configurable(&mixed,raw,t)==NONE);
    }
    assert(gesture(1,349)==NEXT && gesture(2,70)==FORWARD && gesture(3,70)==BACK);
    assert(gesture(4,70)==COMPAT && !gesture(5,70));
    assert(!gesture(1,350) && !gesture(1,1999) && !gesture(2,2000));
    assert(gesture(1,2000)==MAINTENANCE && gesture(1,9000)==MAINTENANCE);
    Navigation nav={.status=MIRRORED,.button={.down=true,.pressed=100}};
    assert(!nav_request(&nav,RESTORE) && !nav_request(&nav,BACKUP));
    assert(!nav_light(&nav,2099) && nav_light(&nav,2100) && !nav_light(&nav,2220));
    nav.dirty=true;
    assert(nav_light(&nav,2220));

    uint8_t id[8]={1,2,3,4,5,6,7,8},buf[512];
    for(unsigned i=0;i<FLASH_BYTES;i++) flash[i]=(uint8_t)(i%251+i/32768*7);
    assert(!mount_volume(&v,true,0));
    assert(!mount_maintenance(&v,45,id,flash));
    assert(mount_maintenance(&v,44,id,flash));
    assert(capacity(&v)==6990 && !tud_msc_is_writable_cb(0));
    assert(!disk_read(&v,6989,511,buf,2) && !disk_read(&v,0,512,buf,1));
    assert(!disk_read(&v,0,0,buf,UINT32_MAX) && !disk_read(&v,UINT32_MAX,0,buf,1));
    assert(disk_read(&v,2889,511,buf,2) && buf[0]==flash[FLASH_BYTES-1] && buf[1]=='C');
    assert(disk_read(&v,2893,511,buf,2) && !buf[0] && buf[1]==flash[0]);
    FILE *f=fopen(".build/unified.img","wb");
    assert(f);
    for(unsigned i=0;i<6990;i++) {
        assert(tud_msc_read10_cb(0,i,0,buf,512)==512 && msc_read_active());
        tud_msc_read10_complete_cb(0);
        assert(!msc_read_active() && tud_msc_write10_cb(0,i,0,buf,512)==-1);
        assert(fwrite(buf,1,512,f)==512);
    }
    assert(!fclose(f) && !v.committed && !v.covered);
    v.ejected=true;
    assert(!disk_read(&v,0,0,buf,1));
    puts("PASS unified gestures, 6990 sectors, write rejection, eject and bounds");
}
