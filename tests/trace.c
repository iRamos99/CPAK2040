#include <assert.h>
#include <stdio.h>
#include <string.h>
#include "trace_store.h"
#include "prompt_logic.h"
#include "volume.h"
#include "tusb.h"

static uint8_t flash[2097152], image[2054*512];
static Trace trace, loaded;
static unsigned fail, calls;
static const uint8_t id[8]={1,2,3,4,5,6,7,8};
extern Volume *usb_volume(void);
bool tud_msc_is_writable_cb(uint8_t lun);
int32_t tud_msc_write10_cb(uint8_t,uint32_t,uint32_t,uint8_t*,uint32_t);
uint32_t millis_now(void) {return 0;}
void tud_msc_set_sense(uint8_t lun,uint8_t key,uint8_t asc,uint8_t ascq) {
    assert(!lun && key==SCSI_SENSE_DATA_PROTECT && asc==0x27 && !ascq);
}
static bool program(uint32_t addr,const uint8_t *src,unsigned n) {
    assert(trace_range(addr,n));
    calls++;
    memcpy(flash+addr,src,calls==fail?n/2:n);
    return true; // Simulate a silent short program.
}
static void reset(void) {
    memset(flash,0x55,sizeof flash);
    memset(flash+TRACE_BASE,255,2*TRACE_BYTES);
    memset(flash+TRACE_META,255,4096);
    calls=0;
}
static void dump(const char *name) {
    Volume *v=usb_volume();
    assert(!tud_msc_is_writable_cb(0) && !v->writable);
    assert(tud_msc_write10_cb(0,0,0,image,512)==-1);
    assert(capacity(v)*512==sizeof image);
    for(unsigned i=0;i<capacity(v);i++)
        assert(disk_read(v,i,0,image+i*512,512));
    assert(!disk_read(v,0,512,image,1) && !disk_read(v,UINT32_MAX,0,image,1));
    assert(!disk_read(v,capacity(v)-1,511,image,2));
    uint8_t test[701];
    assert(disk_read(v,9,500,test,sizeof test) && !memcmp(test,image+9*512+500,sizeof test));
    FILE *out=fopen(name,"wb");
    assert(out && fwrite(image,1,sizeof image,out)==sizeof image);
    fclose(out);
}
int main(void) {
    assert(!trace_range(0x7f000,256) && !trace_range(0x8b000,256) &&
           !trace_range(TRACE_BASE+256,2*TRACE_BYTES) && !trace_range(TRACE_META,4096));
    trace_mount(NULL,true);
    dump(".build/trace-empty.img");
    assert(!trace_prepare(&trace));
    trace.samples[0][1]=0x02000001;
    assert(!trace_prepare(&trace) && trace.samples[0][1]==1);
    for(unsigned i=0;i<TRACE_WORDS;i++) {
        trace.samples[0][i]=0x1c000000u | (i&32767);
        trace.samples[1][i]=0x1c000000u | (i&32767);
    }
    for(unsigned i=5;i<15;i++) trace.samples[0][i]=0x10000003;
    for(unsigned i=8;i<13;i++) trace.samples[1][i]=0x08000000 | (0x5au<<15);
    assert(trace_prepare(&trace));
    for(fail=1;fail<=2;fail++) {
        reset();
        assert(!trace_save(flash,&trace,id,program) && calls==fail);
        assert(!trace_load(flash,&loaded,id));
        assert(!trace_save(flash,&trace,id,program) && calls==fail);
    }
    fail=0;
    reset();
    flash[TRACE_META+4095]=0;
    assert(!trace_save(flash,&trace,id,program) && !calls);
    reset();
    assert(trace_save(flash,&trace,id,program) && calls==2);
    uint8_t expected[TRACE_PAGE];
    memcpy(expected,flash+TRACE_META,TRACE_PAGE);
    assert(archive_matches(flash,&loaded,id,expected));
    assert(!archive_matches(flash,&loaded,(const uint8_t *)"OTHER_ID",expected));
    expected[44]^=1;
    assert(!archive_matches(flash,&loaded,id,expected));
    expected[44]^=1;
    flash[TRACE_META+300]=0;
    assert(!archive_matches(flash,&loaded,id,expected));
    flash[TRACE_META+300]=255;
    static uint32_t ring[RING_WORDS],dest[RING_WORDS];
    for(unsigned i=0;i<RING_WORDS;i++) ring[i]=PROBE_WE|PROBE_OE;
    ring[4095]=PROBE_OE|PROBE_SELECT;
    assert(!unpack_ring(dest,ring,3071,false));
    ring[0]=ring[4095];
    assert(unpack_ring(dest,ring,3071,false) && dest[1024]==ring[4095]);
    assert(!unpack_ring(dest,ring,3071,true));
    ring[0]=ring[4095]=PROBE_OE;
    assert(unpack_ring(dest,ring,3071,true));
    assert(!unpack_ring(dest,ring,RING_WORDS,true));
    for(unsigned i=0;i<sizeof flash;i++)
        if(i<TRACE_BASE || (i>=TRACE_BASE+2*TRACE_BYTES && i<TRACE_META) || i>=TRACE_META+4096)
            assert(flash[i]==0x55);
    assert(!trace_save(flash,&trace,id,program) && calls==2);
    assert(!trace_load(flash,&loaded,(const uint8_t *)"BADBOARD"));
    assert(trace_load(flash,&loaded,id) && !memcmp(&loaded,&trace,sizeof trace));
    trace_mount(&loaded,false);
    dump(".build/trace.img");
    flash[TRACE_BASE+17]^=1;
    assert(!trace_load(flash,&loaded,id));
    trace_mount(NULL,false);
    dump(".build/trace-invalid.img");
    reset();
    trace.header.status[1]=TRACE_TIMEOUT|TRACE_SHORT;
    assert(trace_save(flash,&trace,id,program) && trace_load(flash,&loaded,id));
    trace_mount(&loaded,false);
    dump(".build/trace-partial.img");
    reset();
    trace.header.status[0]=TRACE_STALL;
    assert(!trace_save(flash,&trace,id,program) && !calls);
    puts("PASS trace protection, interruption, readback, board ID, CRC, partial capture and MSC");
}
