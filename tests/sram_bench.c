#include "sram_bench.h"
#include <assert.h>
#include <stdio.h>

// Optional replay of a verified 5A.3 archive at different polling phases.
static void replay(const char *path) {
    FILE *f=fopen(path,"rb");
    static uint32_t pins[4096];
    char magic[8];
    assert(f && fread(magic,1,8,f)==8 && !memcmp(magic,"CPAKTR02",8));
    for(unsigned w=0;w<4;w++) {
        assert(!fseek(f,256+4*((w/2)*15360+(w%2)*4096),SEEK_SET));
        assert(fread(pins,4,4096,f)==4096);
        if(w==1) continue; // Retry secondary timed out
        for(unsigned step=1;step<=32;step++) for(unsigned phase=0;phase<step;phase++) {
            uint32_t older=0,last=0;
            unsigned writes=0;
            for(unsigned i=phase;i<4096;i+=step) {
                if(bench_write(older,last,pins[i])) {
                    assert(!(last&PROBE_ADDR) && (uint8_t)(last>>15)==128);
                    writes++;
                }
                older=last;
                last=pins[i];
            }
            assert(writes==(w==3));
        }
    }
    fclose(f);
    puts("PASS Quake II prompt replay across 528 polling schedules per valid window");
}

int main(int argc,char **argv) {
    assert(!activity_sample(0,PROBE_WE,0));
    assert(activity_sample(DATA_BITS,PROBE_WE,DATA_BITS)==ACT_READ);
    assert(activity_sample(0,PROBE_OE,0)==ACT_WRITE);
    assert(!activity_sample(0,PROBE_OE|PROBE_SELECT,0));
    assert(!activity_sample(0,0,0));
    assert(activity_sample(DATA_BITS,0,DATA_BITS)==ACT_ALERT);
    assert(activity_sample(DATA_BITS,PROBE_OE,0)==ACT_WRITE);
    assert(activity_lit(ACT_READ,79999) && !activity_lit(ACT_READ,80000));
    assert(!activity_lit(ACT_READ,160000));
    assert(!activity_lit(ACT_WRITE,159999) && activity_lit(ACT_WRITE|ACT_READ,160000));
    assert(!activity_lit(ACT_WRITE,240000) && activity_lit(ACT_ALERT,UINT32_MAX));
    if(argc==2) replay(argv[1]);
    static uint8_t ram[RAM_BYTES];
    bench_init(ram);
    for(unsigned i=0;i<8;i++) assert(bench_read(i<<26)==(i==4));
    assert(!same_read(PROBE_WE,PROBE_WE|1));
    assert(!same_read(PROBE_WE,PROBE_WE|PROBE_SELECT));
    assert(!same_read(PROBE_WE,0));
    assert(!bench_write(4095,4095,4095|CONTROL));
    uint32_t repair=PROBE_OE|(128u<<15);
    assert(bench_write(repair,repair,repair|PROBE_WE));
    assert(!bench_write(repair^1,repair,repair|PROBE_WE));
    assert(!bench_write(repair,repair,repair|PROBE_WE|1));
    assert(!bench_write(repair,repair,repair));
    assert(!bench_write(repair,repair^DATA_BITS,repair|PROBE_WE));
    for(unsigned a=0;a<RAM_BYTES;a++) {
        uint32_t w=a|PROBE_OE|((a&255)<<15);
        assert(!bench_write(w|PROBE_SELECT,w|PROBE_SELECT,w|CONTROL));
        assert(bench_write(w,w,w|PROBE_WE));
        ram[w&PROBE_ADDR]=(uint8_t)(w>>15);
        assert(same_read(a|PROBE_WE,a|PROBE_WE|DATA_BITS));
    }
    for(unsigned i=0;i<RAM_BYTES;i++) assert(ram[i]==(uint8_t)i);
    bench_init(ram);
    for(unsigned i=768;i<RAM_BYTES;i++) assert(!ram[i]);
    assert(!memcmp(ram+256,ram+512,256));
    assert(!memcmp(ram+32,ram+96,32) && !memcmp(ram+32,ram+128,32) &&
           !memcmp(ram+32,ram+192,32));
    unsigned sum=0,inv=0;
    for(unsigned i=32;i<60;i+=2) {
        unsigned word=256u*ram[i]+ram[i+1];
        sum+=word; inv+=65535-word;
    }
    assert((sum&65535)==256u*ram[60]+ram[61] && (inv&65535)==256u*ram[62]+ram[63]);
    assert(ram[257]==113 && ram[57]==1 && ram[58]==1);
    puts("PASS volatile SRAM control states, prompt cases, address range and reset");
}
