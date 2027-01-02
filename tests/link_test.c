#include "link_test.h"
#include <assert.h>
#include <stdio.h>

static bool simulated(uint32_t missing,uint32_t swap1,uint32_t swap2) {
    Link peer={0};
    uint32_t t=UINT32_MAX-9000;
    unsigned count=0;
    for(uint32_t mask=REQUESTS;mask;mask&=mask-1) {
        uint32_t bit=first_pin(mask);
        uint32_t low=bit==swap1?swap2:bit==swap2?swap1:bit;
        if(bit==missing) low=0;
        if(link_step(&peer,t,low) || link_step(&peer,t+5999,low)) return false;
        if(!link_step(&peer,t+6000,0) || missing==ACK || swap1==ACK || swap2==ACK) return false;
        assert(link_step(&peer,t+8500,ACK));
        assert(!link_step(&peer,t+11000,ACK));
        assert(!link_step(&peer,t+11100,0));
        count++;
        t+=14000;
    }
    return count==25 && !peer.pending;
}

int main(void) {
    assert(simulated(0,0,0));
    for(uint32_t m=PROBE_BUS;m;m&=m-1) {
        uint32_t bit=first_pin(m);
        assert(!simulated(bit,0,0));
        for(uint32_t n=m&(m-1);n;n&=n-1)
            assert(!simulated(0,bit,first_pin(n)));
    }
    Link s={0};
    assert(!link_step(&s,1,5) && !link_step(&s,6001,0));
    assert(!link_step(&s,10000,1) && !link_step(&s,10001,0));
    assert(!link_step(&s,20000,1) && !link_step(&s,31000,0));
    assert(!link_step(&s,40000,1) && link_step(&s,46000,0));
    assert(!link_step(&s,51000,ACK) && !link_step(&s,110000,4));
    assert(!link_step(&s,116000,0));
    puts("PASS link sequence, 26 opens, pair swaps, ambiguous inputs, timeout and wrap");
}
