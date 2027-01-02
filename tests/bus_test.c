#include "bus_test.h"
#include <assert.h>
#include <stdio.h>
int main(void) {
    assert(gate_ns(8)==2008 && write_gap_ns(1)==528);
    for(unsigned pass=0;pass<32;pass++) {
        bool used[RAM_BYTES]={0};
        for(unsigned i=0;i<RAM_BYTES;i++) {
            unsigned a=shuffle_addr(i,pass);
            assert(a<RAM_BYTES && !used[a] && stress_byte(a,pass)<256);
            used[a]=true;
        }
    }
    static bool seen[65536];
    for(unsigned i=0;i<RAM_BYTES;i++) {
        unsigned pair=pattern(4,i)+256*pattern(5,i);
        assert(pair<65536 && !seen[pair]);
        seen[pair]=true;
    }
    uint32_t s[SAMPLES]={0};
    Timing t;
    assert(!measure(s,255,&t));
    for(unsigned i=0;i<SAMPLES;i++)
        s[i]=(i>=61?PROBE_OE:0)|(i>=10 && i<105?DATA_BITS:0);
    assert(measure(s,255,&t) && t.valid==10 && t.rise==61 && t.release==44);
    assert(!measure(s,0,&t));
    unsigned ns[8];
    for(unsigned i=0;i<SAMPLES;i++) s[i]|=PROBE_SELECT|PROBE_WE;
    s[107]|=1u<<22;
    assert(delays(s,255,true,ns) && ns[0]==704 && ns[7]==752);
    assert(!delays(s,255,false,ns));
    for(unsigned i=0;i<SAMPLES;i++) s[i]^=DATA_BITS|PROBE_SELECT;
    assert(delays(s,0,false,ns) && ns[0]==704 && ns[7]==752);
    s[170]^=PROBE_OE;
    assert(!delays(s,0,false,ns));
    for(unsigned i=0;i<SAMPLES;i++) s[i]^=DATA_BITS;
    s[SAMPLES-1]|=DATA_BITS;
    assert(!measure(s,255,&t));
    puts("PASS distinct SRAM signatures and timing window checks");
}
