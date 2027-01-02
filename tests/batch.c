#include "batch.h"
#include <assert.h>
#include <stdio.h>
#include <string.h>

static uint8_t flash[LAYOUT_FLASH_BYTES],stage[UNIT_BYTES],reply[64];
static bool interrupt;
static unsigned writes;
static bool replace(unsigned at,const uint8_t *bytes,unsigned n) {
    assert((n==256 && (at==LOG_A || at==LOG_B)) ||
        (n==UNIT_BYTES && (at==SCRATCH || (at>=UNIT_BASE && at<=sizeof flash-n && !(at%UNIT_BYTES)))));
    memset(flash+at,255,n==256?4096:n);
    if(at>=UNIT_BASE && interrupt) {
        memcpy(flash+at,bytes,128);
        return false;
    }
    memcpy(flash+at,bytes,n);
    writes++;
    return true;
}
static Batch start(void) {
    Batch b={.flash=flash,.stage=stage,.replace=replace,.session=1};
    memcpy(b.board,"ABCDEFGH",8);
    return b;
}
static void put(uint8_t *p,uint32_t x) { memcpy(p,&x,4); }
static void seal(uint8_t *p) { put(p+60,batch_crc(p,60)); }
static uint8_t frames[7][64];
static bool prelude(Batch *b) {
    for(unsigned i=0;i<7;i++)
        if(!batch_frame(b,frames[i],reply)) return false;
    return true;
}
int main(void) {
    FILE *file=fopen(".build/batch.frames","rb");
    assert(file && fread(flash,1,sizeof flash,file)==sizeof flash);
    assert(fread(frames,64,7,file)==7);
    Batch b=start();
    assert(batch_frame(&b,frames[0],reply));
    assert(!batch_frame(&b,frames[0],reply));
    b=start();
    b.session++;
    assert(!batch_frame(&b,frames[0],reply));
    b=start();
    b.board[1]++;
    assert(!prelude(&b));
    b=start();
    flash[LOG_A]=0;
    put(frames[6]+16,batch_crc(flash,sizeof flash));
    seal(frames[6]);
    assert(!prelude(&b) && writes==0);
    flash[LOG_A]=255;
    assert(!batch_pending(flash));
    b=start();
    assert(!prelude(&b) && writes==0);
    put(frames[6]+16,batch_crc(flash,sizeof flash));
    seal(frames[6]);
    b=start();
    assert(prelude(&b) && batch_pending(flash));
    uint8_t packet[64];
    long pos=ftell(file);
    assert(fread(packet,1,64,file)==64);
    Batch test=b;
    packet[1]=44;
    seal(packet);
    assert(!batch_frame(&test,packet,reply));
    packet[0]=4;
    packet[1]=packet[2]=0;
    seal(packet);
    test=b;
    assert(!batch_frame(&test,packet,reply));
    assert(writes==2);
    fseek(file,pos,SEEK_SET);
    interrupt=true;
    do {
        assert(fread(packet,1,64,file)==64);
        if(packet[0]==4) break;
        assert(batch_frame(&b,packet,reply));
    } while(true);
    assert(!batch_frame(&b,packet,reply) && batch_pending(flash));
    interrupt=false;
    // Power cycle, one lost journal replica and a fresh capture.
    memset(flash+LOG_A,255,LAYOUT_SECTOR);
    put(frames[6]+16,batch_crc(flash,sizeof flash));
    seal(frames[6]);
    b=start();
    assert(prelude(&b) && b.next==0);
    fseek(file,pos,SEEK_SET);
    do {
        assert(fread(packet,1,64,file)==64);
        assert(batch_frame(&b,packet,reply));
        assert(reply[0]==packet[0] && !memcmp(reply+4,packet+4,12));
    } while(packet[0]!=5);
    assert(!batch_pending(flash) && b.next==45 && !batch_frame(&b,packet,reply));
    for(unsigned i=0;i<TOTAL_UNITS;i++) {
        assert(fread(stage,1,sizeof stage,file)==sizeof stage);
        assert(!memcmp(flash+UNIT_BASE+i*UNIT_BYTES,stage,sizeof stage));
    }
    assert(fgetc(file)==EOF);
    fclose(file);
    puts("PASS Windows frames through firmware parser, interrupted program, mirror recovery and 45 exact images");
}

