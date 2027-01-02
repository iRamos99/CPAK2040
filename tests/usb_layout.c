#include "batch.h"
#include "navigation.h"
#include "volume.h"
#include <assert.h>
#include <stdio.h>

static uint8_t flash[LAYOUT_FLASH_BYTES], original[LAYOUT_FLASH_BYTES], stage[UNIT_BYTES];
static uint8_t frames[7][FRAME], reply[FRAME];
static Volume volume;
static unsigned fail_at;
static const uint8_t id[]={'L','A','Y','T','E','S','T','1'};

static bool replace(unsigned at,const uint8_t *data,unsigned size) {
    assert(at>=SCRATCH && at<=sizeof flash-size && !(at%LAYOUT_SECTOR));
    assert(size==CONFIG_PAGE || size==UNIT_BYTES);
    memset(flash+at,255,size==CONFIG_PAGE?LAYOUT_SECTOR:size);
    if(at==fail_at) {
        memcpy(flash+at,data,16);
        return false;
    }
    memcpy(flash+at,data,size);
    return true;
}

static const uint8_t *read_page(uint32_t at) { return flash+at; }
static bool select_page(uint32_t at,const uint8_t *page) {
    assert(at==SELECTION_BASE);
    return replace(at,page,CONFIG_PAGE);
}
const uint8_t *flash_at(uint32_t at) { return flash+at; }
bool store_bank(unsigned bank,const uint8_t *data) { (void)bank; (void)data; return false; }

static void seal(uint8_t *frame,unsigned offset,uint32_t value) {
    memcpy(frame+offset,&value,sizeof value);
    uint32_t crc=batch_crc(frame,60);
    memcpy(frame+60,&crc,sizeof crc);
}

static Batch arm(unsigned selected) {
    Batch b={.flash=flash,.stage=stage,.replace=replace,.session=1,.selected=selected};
    memcpy(b.board,id,sizeof id);
    seal(frames[6],16,batch_crc(flash,sizeof flash));
    for(unsigned i=0;i<7;i++) assert(batch_frame(&b,frames[i],reply));
    return b;
}

static const uint8_t *entry(const char *name) {
    const uint8_t *root=volume.header+ROOT_LBA*BLOCK;
    for(unsigned i=1;i<ROOT_BLOCKS*DIR_PER_BLOCK;i++) {
        if(!root[i*32]) return NULL;
        if(!memcmp(root+i*32,name,11)) return root+i*32;
    }
    return NULL;
}

static unsigned word(const uint8_t *p) { return p[0]+256u*p[1]; }

static void view(const char *name,unsigned unit,unsigned span) {
    const uint8_t *p=entry(name);
    unsigned first=2+unit*CHAIN;
    assert(p && word(p+26)==first && (word(p+28)+65536u*word(p+30))==span*UNIT_BYTES);
    unsigned cluster=first;
    for(unsigned i=0;i<span*CHAIN;i++) {
        unsigned lba=volume.data+(cluster-2)*SPC;
        uint8_t bytes[BLOCK*SPC];
        assert(disk_read(&volume,lba,0,bytes,sizeof bytes));
        assert(!memcmp(bytes,flash+UNIT_BASE+unit*UNIT_BYTES+i*sizeof bytes,sizeof bytes));
        unsigned pair=word(volume.header+BLOCK+cluster*3/2);
        cluster=(cluster&1)?pair>>4:pair&4095;
        assert(cluster==(i==span*CHAIN-1?4095:first+i+1));
    }
}

int main(void) {
    FILE *file=fopen(".build/batch-layout.frames","rb");
    assert(file && fread(original,1,sizeof original,file)==sizeof original && fread(frames,FRAME,7,file)==7);
    long payload_position=ftell(file);
    for(unsigned point=0;point<3;point++) {
        memcpy(flash,original,sizeof flash);
        Configuration config;
        unsigned selected;
        assert(batch_layout_state(flash,&config,&selected) && config.generation==1 && selected==2);
        Batch b=arm(selected);
        assert(b.armed && batch_pending(flash));
        assert(mount_maintenance(&volume,selected,id,flash) && !entry("F01P01  MPK"));
        assert(entry("FLASH   BIN"));
        assert(fseek(file,payload_position,SEEK_SET)==0);
        uint8_t packet[FRAME];
        for(;;) {
            assert(fread(packet,1,FRAME,file)==FRAME);
            if(packet[0]==5) break;
            assert(batch_frame(&b,packet,reply));
        }
        assert(b.next==TOTAL_UNITS);
        fail_at=LAYOUT_BASE+point*LAYOUT_SECTOR;
        assert(!batch_frame(&b,packet,reply) && batch_pending(flash));
        assert(batch_layout_state(flash,&config,&selected) && config.generation==1 && selected==2);
        assert(mount_maintenance(&volume,selected,id,flash) && !entry("F01P01  MPK"));
        fail_at=0;
        b=arm(selected);
        assert(b.next==TOTAL_UNITS);
        seal(packet,4,b.sequence);
        assert(batch_frame(&b,packet,reply) && !batch_pending(flash));
        assert(batch_layout_state(flash,&config,&selected) && config.generation==2 && selected==0);
        assert(mount_maintenance(&volume,selected,id,flash));
        view("F01P01  MPK",0,3);
        view("F02P01  MPK",9,2);
        view("F01P09  MPK",8,1);
        assert(!entry("F01P08  MPK") && !entry("F02P08  MPK"));
        uint8_t bytes[UNIT_BYTES];
        for(unsigned i=0;i<TOTAL_UNITS;i++) {
            assert(fread(bytes,1,sizeof bytes,file)==sizeof bytes);
            assert(!memcmp(flash+UNIT_BASE+i*UNIT_BYTES,bytes,sizeof bytes));
        }
        assert(fgetc(file)==EOF && !memcmp(flash,original,SCRATCH));
        Navigation nav;
        NavigationIO io={.config={read_page,select_page}};
        assert(nav_start(&nav,io,USB_MAX_SPAN,NULL,NULL,0,0));
        assert(!nav_write(&nav,0,0,1,0));
        assert(nav_request(&nav,NEXT) && nav_poll(&nav,false,1)==NEXT && nav.choice.bank==3);
        assert(nav_request(&nav,FORWARD) && nav_poll(&nav,false,2)==FORWARD && nav.choice.bank==9);
        assert(nav_request(&nav,COMPAT) && nav_poll(&nav,false,3)==COMPAT && nav.choice.bank==17);
        assert(nav_poll(&nav,false,3000)==NONE && selection_verified(io.config,&nav.config,&selected) && selected==17);
    }
    fclose(file);
    puts("PASS Pack Manager layout frames, three torn metadata writes, recovery, 64/96 KiB FAT views and persisted USB navigation");
}
