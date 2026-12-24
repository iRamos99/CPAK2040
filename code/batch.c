#include "batch.h"
#include <string.h>

uint32_t batch_crc(const uint8_t *p,unsigned n) {
    uint32_t r=UINT32_MAX;
    while(n--) {
        r^=*p++;
        for(int k=0;k<8;k++) r=(r>>1)^((r&1)?0xedb88320u:0);
    }
    return ~r;
}
static uint32_t word(const uint8_t *p) {
    uint32_t v;
    memcpy(&v,p,4);
    return v;
}
static bool erased(const uint8_t *p,unsigned n) {
    while(n--) if(*p++!=255) return false;
    return true;
}
bool batch_pending(const uint8_t *flash) {
    return !erased(flash+LOG_A,2*LAYOUT_SECTOR);
}
static bool valid(const uint8_t *p) {
    return !memcmp(p,"CPB1",4) && word(p+252)==batch_crc(p,252);
}
static bool target(const Batch *b,unsigned i) {
    return b->plan[28+i/8] & (1u<<(i%8));
}
static bool matches(const Batch *b,unsigned i,const uint8_t *data) {
    return word(b->plan+36+i*4)==batch_crc(data,UNIT_BYTES);
}
static void advance(Batch *b) {
    while(b->next<TOTAL_UNITS && (!target(b,b->next) ||
          matches(b,b->next,b->flash+UNIT_BASE+b->next*UNIT_BYTES))) b->next++;
}
static bool arm(Batch *b,const uint8_t *p) {
    if(b->used!=PLAN_SIZE || !valid(b->plan) || memcmp(b->board,b->plan+4,8) ||
       b->plan[34]!=b->selected || b->plan[35]!=1 || (b->plan[33]&224) ||
       word(p)!=batch_crc(b->flash,LAYOUT_FLASH_BYTES)) return false;
    bool resume=false;
    for(unsigned at=LOG_A;at<=LOG_B;at+=LAYOUT_SECTOR) {
        if(valid(b->flash+at)) {
            if(memcmp(b->plan,b->flash+at,PLAN_SIZE)) return false;
            resume=true;
        }
    }
    if(!resume && batch_pending(b->flash)) return false;
    unsigned count=0;
    for(unsigned i=0;i<TOTAL_UNITS;i++) {
        bool same=matches(b,i,b->flash+UNIT_BASE+i*UNIT_BYTES);
        if(target(b,i)) {
            if(same && !resume) return false;
            count++;
        } else if(!same) return false;
    }
    if(!count) return false;
    b->offline=true;
    // Both manifests must be durable before touching a pack.
    for(unsigned at=LOG_A;at<=LOG_B;at+=LAYOUT_SECTOR)
        if(memcmp(b->flash+at,b->plan,PLAN_SIZE) &&
           !b->replace(at,b->plan,PLAN_SIZE)) return false;
    b->used=0;
    b->armed=true;
    advance(b);
    return true;
}
static bool command(Batch *b,const uint8_t *f) {
    unsigned op=f[0],i=f[1],n=f[2];
    const uint8_t *p=f+16;
    if(!b->session || n>44 || f[3] || word(f+4)!=b->sequence ||
       memcmp(f+8,&b->session,8) || word(f+60)!=batch_crc(f,60)) return false;
    if(!b->armed) {
        if(i) return false;
        if(op==1 && n && n<=PLAN_SIZE-b->used) {
            memcpy(b->plan+b->used,p,n);
            b->used+=n;
            return true;
        }
        return op==2 && n==4 && arm(b,p);
    }
    if(op==5 && !n && !i && b->next==TOTAL_UNITS) {
        for(unsigned j=0;j<TOTAL_UNITS;j++)
            if(!matches(b,j,b->flash+UNIT_BASE+j*UNIT_BYTES)) return false;
        memset(b->stage,255,PLAN_SIZE);
        return b->replace(LOG_A,b->stage,PLAN_SIZE) && b->replace(LOG_B,b->stage,PLAN_SIZE)
            && !batch_pending(b->flash);
    }
    if(i!=b->next || i>=TOTAL_UNITS) return false;
    if(op==3 && n && n<=UNIT_BYTES-b->used) {
        memcpy(b->stage+b->used,p,n);
        b->used+=n;
        return true;
    }
    if(op!=4 || n || b->used!=UNIT_BYTES || !matches(b,i,b->stage)) return false;
    unsigned at=UNIT_BASE+i*UNIT_BYTES;
    if(!b->replace(SCRATCH,b->stage,UNIT_BYTES) ||
       memcmp(b->flash+SCRATCH,b->stage,UNIT_BYTES) ||
       !b->replace(at,b->stage,UNIT_BYTES) ||
       memcmp(b->flash+at,b->stage,UNIT_BYTES)) return false;
    b->used=0;
    advance(b);
    return true;
}
bool batch_frame(Batch *b,const uint8_t *in,uint8_t *out) {
    bool ok=command(b,in);
    memset(out,0,FRAME);
    out[0]=ok?in[0]:255;
    out[1]=b->next;
    memcpy(out+4,&b->sequence,4);
    memcpy(out+8,&b->session,8);
    uint32_t crc=batch_crc(out,60);
    memcpy(out+60,&crc,4);
    b->sequence++;
    if(!ok || in[0]==5) b->session=0;
    return ok;
}

