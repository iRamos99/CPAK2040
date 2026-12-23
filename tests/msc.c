#include <assert.h>
#include <stdio.h>
#include "volume.h"
#include "tusb.h"

static Volume v;
static unsigned stores, errors;
static uint32_t now;
static uint8_t image[PAK_SIZE];

Volume *usb_volume(void) { return &v; }
uint32_t millis_now(void) { return now; }
const uint8_t *flash_at(uint32_t offset) { (void)offset; return image; }
bool store_bank(unsigned bank, const uint8_t *data) {
    assert(bank == 44 && !memcmp(data,image,PAK_SIZE));
    ++stores;
    return true;
}
void tud_msc_set_sense(uint8_t lun, uint8_t key, uint8_t asc, uint8_t ascq) {
    assert(!lun && key == SCSI_SENSE_DATA_PROTECT && asc == 0x27 && !ascq);
    ++errors;
}

bool tud_msc_is_writable_cb(uint8_t lun);
int32_t tud_msc_write10_cb(uint8_t, uint32_t, uint32_t, uint8_t *, uint32_t);
void tud_msc_write10_complete_cb(uint8_t);
int32_t tud_msc_read10_cb(uint8_t, uint32_t, uint32_t, void *, uint32_t);
void tud_msc_read10_complete_cb(uint8_t);

int main(void) {
    uint8_t dir[ROOT_BLOCKS * BLOCK], buf[BLOCK];
    assert(mount_volume(&v,false,44) && !tud_msc_is_writable_cb(0));
    assert(mount_volume(&v,true,44) && !tud_msc_is_writable_cb(1));
    assert(disk_read(&v,ROOT_LBA,0,dir,sizeof dir));
    memset(image,0x52,sizeof image);
    for (unsigned i=0;i<BLOCKS;i++)
        assert(tud_msc_write10_cb(0,HEADER+i,0,image+i*BLOCK,BLOCK)==BLOCK);
    tud_msc_write10_complete_cb(0);
    assert(!stores && !restore_reset_due(1000));
    now = UINT32_MAX-600;
    for (unsigned pass=0;pass<3;pass++) {
        if (pass!=1) dir[54]++;
        for (unsigned i=0;i<ROOT_BLOCKS;i++) {
            assert(tud_msc_is_writable_cb(0));
            assert(tud_msc_write10_cb(0,ROOT_LBA+i,0,dir+i*BLOCK,BLOCK)==BLOCK);
            assert(stores==1 && !restore_reset_due(now+1000));
        }
        tud_msc_write10_complete_cb(0);
        assert(!restore_reset_due(now+499) && restore_reset_due(now+500));
        now+=250;
    }
    assert(tud_msc_read10_cb(0,ROOT_LBA,0,buf,BLOCK)==BLOCK);
    assert(!memcmp(dir,buf,BLOCK) && !restore_reset_due(now+500));
    tud_msc_read10_complete_cb(0);
    assert(restore_reset_due(now+500));
    assert(tud_msc_write10_cb(0,HEADER,0,image,BLOCK)<0);
    tud_msc_write10_complete_cb(0);
    assert(errors==1 && stores==1);
    v.ejected=true;
    assert(!tud_msc_is_writable_cb(0));
    puts("PASS MSC root replay, delayed status, reset wrap, read guard and single commit");
}
