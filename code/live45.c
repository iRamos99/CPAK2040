#include "live45.h"

static bool metadata_ok(const Live45 *s) {
    Console45 *c=s->store;
    Configuration cfg;
    unsigned saved;
    return !batch_pending(c->flash) && console_clean(c->flash) &&
        config_load(c->config,1,&cfg)==MIRRORED &&
        cfg.generation==STANDARD_GENERATION && config_current(c->config,&s->config) &&
        selection_verified(c->config,&cfg,&saved) && saved==s->choice.saved;
}

bool live_start(Live45 *s,Console45 *c,LivePak *active,LivePak *spare,uint32_t ms) {
    *s=(Live45){.store=c,.active=active,.spare=spare,.choice={c->bank,c->bank,ms}};
    PackSpan pack;
    if(active==spare || config_load(c->config,1,&s->config)!=MIRRORED ||
       !metadata_ok(s) || !layout_selection(&s->config.layout,c->bank,&pack)) return false;
    active->sequence=0;
    indicate_logical(&s->led,pack.folder,pack.pack,NONE,ms);
    return true;
}

void live_request(Live45 *s,Action a) {
    if((a!=NEXT && a!=FORWARD && a!=BACK && a!=COMPAT) || s->overflow) return;
    if(s->count==sizeof s->queue/sizeof *s->queue) {
        // Preserve an in-flight command. Cancel all other queued commands
        // and latch the indication until reset. Saves must still drain.
        s->count=handoff_state(&s->handoff)!=HANDOFF_IDLE;
        s->overflow=true;
        return;
    }
    s->queue[s->count++]=a;
}

static void confirm(Live45 *s,uint32_t now) {
    indicate_logical(&s->led,s->target.folder,s->target.pack,s->queue[0],now);
    --s->count;
    memmove(s->queue,s->queue+1,s->count*sizeof *s->queue);
}

bool live_poll(Live45 *s,bool down,uint32_t ms,uint32_t us) {
    Console45 *c=s->store;
    live_request(s,sample_configurable(&s->button,down,ms));
    uint32_t state=handoff_state(&s->handoff);
    if(state==OFFER) return true;
    if(state==ACCEPT) {
        LivePak *previous=s->active;
        s->active=s->spare;
        s->spare=previous;
        // A new write may already have happened. Never mark it saved.
        s->clock=(SaveClock){0};
        c->bank=s->choice.bank=s->target.first;
        c->offset=s->offset;
        s->choice.changed=ms;
        confirm(s,ms);
    }
    if(state==RETRY && s->overflow) s->count=0;
    if(state!=HANDOFF_IDLE) publish_state(&s->handoff,HANDOFF_IDLE);
    if(ms-s->led.start>=(2*SLOW*LAYOUT_FOLDERS+SLOW+2*FAST*FOLDER_UNITS))
        s->led=(Led){0};

    uint32_t seq=published(s->active);
    bool ready=snapshot_due(&s->clock,seq,us);
    bool dirty=seq!=s->clock.saved;
    bool released=!down && !s->button.down && !s->button.count;

    // Flash selection must match the new owner before publishing a save
    // journal. Defer intermediate selections while draining clean gestures.
    if(released && (dirty || !s->count) && due(&s->choice,ms)) {
        if(!metadata_ok(s) || !selection_save(c->config,&s->config,c->bank)) return false;
        s->choice.saved=c->bank;
        return metadata_ok(s);
    }
    if(dirty) {
        if(ready && released && s->choice.saved==c->bank &&
           freeze(s->active,seq,s->spare->bytes)) {
            if(!console_save(c,s->spare->bytes)) return false;
            s->clock.saved=seq;
        }
        return true;
    }
    if(!s->count || s->overflow) return true;
    if(!nav_target(&s->config.layout,c->bank,s->queue[0],&s->target)) return false;
    if(s->target.first==c->bank) {
        confirm(s,ms);
        return true;
    }
    if(!released) return true;
    if(!metadata_ok(s) || !layout_range(&s->config.layout,s->target.first,0,
                                       UNIT_BYTES,&s->offset)) return false;
    memcpy(s->spare->bytes,c->flash+s->offset,UNIT_BYTES);
    if(memcmp(s->spare->bytes,c->flash+s->offset,UNIT_BYTES)) return false;
    s->spare->sequence=0;
    s->handoff.next=s->spare;
    s->handoff.expected=seq;
#ifdef CPAK_WATCH45
    __atomic_store_n(&s->handoff.high_water,0,__ATOMIC_RELAXED);
#endif
    publish_state(&s->handoff,OFFER);
    return true;
}

bool live_led(const Live45 *s,uint32_t ms) {
    if(published(s->active)!=s->clock.saved) return true;
    if(s->overflow) return (ms/125)&1;
    return light(&s->led,false,ms);
}
