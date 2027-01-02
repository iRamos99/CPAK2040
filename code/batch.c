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
#ifdef CPAK_USB_LAYOUT
    return (!memcmp(p,"CPB1",4) || !memcmp(p,"CPB2",4)) && word(p+252)==batch_crc(p,252);
#else
    return !memcmp(p,"CPB1",4) && word(p+252)==batch_crc(p,252);
#endif
}
#ifdef CPAK_USB_LAYOUT
static bool layout_batch(const uint8_t *p) { return !memcmp(p,"CPB2",4); }

static bool plan_layout(const uint8_t *p,bool next,Configuration *c,unsigned *selected) {
    *c=(Configuration){.generation=word(p+(next?216:220)),.layout.max_span=USB_MAX_SPAN};
    memcpy(c->layout.starts,p+(next?224:229),LAYOUT_FOLDERS);
    *selected=p[next?234:34];
    PackSpan pack;
    return c->generation && layout_selection(&c->layout,*selected,&pack);
}

static bool current_layout(const uint8_t *flash,Configuration *c,unsigned *selected) {
    const uint8_t *stored=flash+LAYOUT_BASE;
    *c=(Configuration){.generation=word(stored+4),.layout.max_span=USB_MAX_SPAN};
    memcpy(c->layout.starts,stored+8,LAYOUT_FOLDERS);
    if(!c->generation || !layout_valid(&c->layout)) return false;
    uint8_t page[CONFIG_PAGE];
    config_encode_page(page,c,TOTAL_UNITS);
    if(memcmp(page,stored,sizeof page) || memcmp(page,stored+LAYOUT_SECTOR,sizeof page)) return false;
    stored=flash+SELECTION_BASE;
    *selected=0;
    PackSpan pack;
    if(layout_selection(&c->layout,stored[13],&pack)) {
        config_encode_page(page,c,pack.first);
        if(!memcmp(page,stored,sizeof page)) *selected=pack.first;
    }
    return true;
}

bool batch_layout_state(const uint8_t *flash,Configuration *config,unsigned *selected) {
    for(unsigned at=LOG_A;at<=LOG_B;at+=LAYOUT_SECTOR) {
        const uint8_t *page=flash+at;
        if(layout_batch(page) && valid(page)) return plan_layout(page,false,config,selected);
    }
    return current_layout(flash,config,selected);
}

static bool layout_approved(Batch *b,bool resume) {
    Configuration before,after;
    unsigned old,selected;
    if(!plan_layout(b->plan,false,&before,&old) || !plan_layout(b->plan,true,&after,&selected)) return false;
    bool changing=memcmp(before.layout.starts,after.layout.starts,LAYOUT_FOLDERS)!=0;
    PackSpan owner;
    if((changing && before.generation==UINT32_MAX) || after.generation!=before.generation+changing ||
       !layout_owner(&after.layout,old,&owner) || selected!=owner.first) return false;
    if(resume) return true;
    Configuration actual;
    return current_layout(b->flash,&actual,&selected) && old==selected &&
           actual.generation==before.generation && !memcmp(actual.layout.starts,before.layout.starts,LAYOUT_FOLDERS);
}

static bool publish_layout(Batch *b) {
    if(word(b->plan+216)==word(b->plan+220)) return true;
    Configuration c;
    unsigned selected;
    if(!plan_layout(b->plan,true,&c,&selected)) return false;
    const unsigned offsets[]={LAYOUT_BASE,LAYOUT_BASE+LAYOUT_SECTOR,SELECTION_BASE};
    for(unsigned i=0;i<3;i++) {
        unsigned at=offsets[i];
        config_encode_page(b->stage,&c,i==2?selected:TOTAL_UNITS);
        if(memcmp(b->flash+at,b->stage,CONFIG_PAGE) &&
           (!b->replace(at,b->stage,CONFIG_PAGE) || memcmp(b->flash+at,b->stage,CONFIG_PAGE))) return false;
    }
    return true;
}
#endif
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
#ifdef CPAK_USB_LAYOUT
    bool layout=layout_batch(b->plan);
    if(layout) {
        if(!layout_approved(b,resume)) return false;
    } else {
        Configuration current;
        unsigned selected;
        if(!current_layout(b->flash,&current,&selected) || current.generation!=1 ||
           !erased(current.layout.starts,LAYOUT_FOLDERS)) return false;
    }
#endif
    unsigned count=0;
    for(unsigned i=0;i<TOTAL_UNITS;i++) {
        bool same=matches(b,i,b->flash+UNIT_BASE+i*UNIT_BYTES);
        if(target(b,i)) {
            if(same && !resume) return false;
            count++;
        } else if(!same) return false;
    }
    if(!count
#ifdef CPAK_USB_LAYOUT
       && !(layout && word(b->plan+216)!=word(b->plan+220))
#endif
       ) return false;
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
#ifdef CPAK_USB_LAYOUT
        if(layout_batch(b->plan) && !publish_layout(b)) return false;
#endif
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

