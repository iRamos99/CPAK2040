// Dedicated fixture only. SIO address/data, PIO strobes and passive sampling.
#include "pico/stdlib.h"
#include "pico/unique_id.h"
#include "pico/bootrom.h"
#include "hardware/clocks.h"
#include "hardware/pio.h"
#include "hardware/dma.h"
#include "bus_test.h"
#ifdef CPAK_FIXTURE_BANK_TEST
#include "fixture_bank.h"
#endif
#include <stdio.h>

static uint32_t samples[SAMPLES];
static bool fault;
static void bias(bool high) {
    for(unsigned i=15;i<=22;i++) gpio_set_pulls(i,high,!high);
    busy_wait_us_32(25);
}
static void idle(void) {
    sio_hw->gpio_oe_clr=DATA_BITS|PROBE_ADDR;
    pio_sm_set_enabled(pio0,0,false);
    pio_sm_set_consecutive_pindirs(pio0,0,26,3,false);
    for(unsigned i=0;i<29;i++) if(PROBE_BUS&(1u<<i)) {
        gpio_init(i);
        gpio_disable_pulls(i);
    }
}
static bool start(void) {
    fault=false;
    uint32_t pins=gpio_get_all();
    if((pins&CONTROL)!=CONTROL) {
        printf("FAIL idle low=%08lx\n",(unsigned long)(~pins&CONTROL));
        return false;
    }
    pio_sm_config c=pio_get_default_sm_config();
    sm_config_set_set_pins(&c,26,3);
    pio_sm_init(pio0,0,0,&c);
    pio_sm_exec(pio0,0,pio_encode_set(pio_pins,7));
    for(unsigned i=26;i<=28;i++) pio_gpio_init(pio0,i);
    pio_sm_set_consecutive_pindirs(pio0,0,26,3,true);
    pio_sm_set_enabled(pio0,0,true);
    sio_hw->gpio_oe_set=PROBE_ADDR;
    for(unsigned high=0;high<2;high++) {
        bias(high);
        pins=gpio_get_all();
        if((pins&DATA_BITS)!=(high?DATA_BITS:0)) {
            printf("FAIL bias=%u data=%02lx control=%lx\n",high,(unsigned long)((pins&DATA_BITS)>>15),(unsigned long)((pins&CONTROL)>>26));
            return false;
        }
    }
    return true;
}
static void setup(void) {
    uint16_t ops[29]={pio_encode_jmp(0)};
    for(unsigned k=0;k<3;k++) {
        unsigned a=1+8*k;
        ops[a]=pio_encode_pull(false,true);
        ops[a+1]=pio_encode_out(pio_x,32);
        ops[a+2]=pio_encode_set(pio_pins,k==READ_CYCLE?4:k==WRITE_CYCLE?2:3);
        ops[a+3]=pio_encode_jmp_x_dec(a+3);
        ops[a+4]=pio_encode_in(pio_pins,32);
        ops[a+5]=pio_encode_set(pio_pins,k==DESELECTED_WRITE?7:6);
        ops[a+6]=pio_encode_push(false,true);
        ops[a+7]=pio_encode_jmp(0);
    }
    ops[25]=pio_encode_wait_gpio(0,27);
    ops[26]=pio_encode_in(pio_pins,32);
    ops[27]=pio_encode_jmp_x_dec(26);
    ops[28]=pio_encode_jmp(28);
    struct pio_program prog={.instructions=ops,.length=29,.origin=0};
    pio_add_program_at_offset(pio0,&prog,0);
}
static unsigned cycle(unsigned kind,unsigned addr,unsigned value,unsigned ticks) {
    if(fault) return 256;
    gpio_put_masked(PROBE_ADDR,addr);
    if(kind!=READ_CYCLE) {
        gpio_put_masked(DATA_BITS,value<<15);
        sio_hw->gpio_oe_set=DATA_BITS;
    }
    if(kind!=DESELECTED_WRITE) pio_sm_exec(pio0,0,pio_encode_set(pio_pins,6));
    busy_wait_us_32(2);
    pio_sm_put(pio0,0,ticks-3);
    pio_sm_exec(pio0,0,pio_encode_jmp(1+8*kind));
    uint32_t begin=time_us_32();
    while(pio_sm_is_rx_fifo_empty(pio0,0)) {
        if(time_us_32()-begin>1000) { fault=true; return 256; }
    }
    unsigned pins=pio_sm_get(pio0,0);
    busy_wait_us_32(2);
    pio_sm_exec(pio0,0,pio_encode_set(pio_pins,7));
    sio_hw->gpio_oe_clr=DATA_BITS;
    busy_wait_us_32(2);
    return (pins&DATA_BITS)>>15;
}
static bool check(unsigned pass,unsigned addr,unsigned ticks,unsigned want,unsigned got) {
    if(!fault && got==want) return true;
    printf("FAIL pass=%u addr=%04X ticks=%u expected=%02X got=%02X\n",pass,addr,ticks,want,got);
    return false;
}
static bool sweep(unsigned ticks) {
    for(unsigned p=0;p<PATTERNS;p++) {
        for(unsigned rw=0;rw<2;rw++) for(unsigned i=0;i<RAM_BYTES;i++) {
            if(!(i&255) && !stdio_usb_connected()) return false;
            unsigned v=pattern(p,i);
            if(!check(p,i,ticks,v,cycle(rw?READ_CYCLE:WRITE_CYCLE,i,v,ticks))) return false;
        }
        printf("OK ticks=%u pattern=%u bytes=32768\n",ticks,p);
    }
    return true;
}
static void arm_capture(void) {
    pio_sm_config c=pio_get_default_sm_config();
    sm_config_set_in_shift(&c,false,true,32);
    pio_sm_init(pio0,1,25,&c);
    pio_sm_put(pio0,1,SAMPLES-1);
    pio_sm_exec(pio0,1,pio_encode_pull(false,true));
    pio_sm_exec(pio0,1,pio_encode_out(pio_x,32));
    pio0->fdebug=2u<<PIO_FDEBUG_RXSTALL_LSB;
    dma_channel_config d=dma_channel_get_default_config(0);
    channel_config_set_read_increment(&d,false);
    channel_config_set_write_increment(&d,true);
    channel_config_set_dreq(&d,pio_get_dreq(pio0,1,false));
    dma_channel_configure(0,&d,samples,&pio0->rxf[1],SAMPLES,true);
    pio_sm_set_enabled(pio0,1,true);
}
static bool finish_capture(void) {
    busy_wait_us_32(20);
    pio_sm_set_enabled(pio0,1,false);
    bool ok=!dma_channel_is_busy(0) && !(pio0->fdebug&(2u<<PIO_FDEBUG_RXSTALL_LSB))
        && !(dma_hw->ch[0].ctrl_trig&DMA_CH0_CTRL_TRIG_AHB_ERROR_BITS);
    dma_channel_abort(0);
    return ok;
}
static bool sample(unsigned value) {
    unsigned opposite=value^255u;
    bias(opposite!=0);
    if(cycle(WRITE_CYCLE,0,value,500)!=value) return false;
    busy_wait_us_32(30);
    if(((gpio_get_all()&DATA_BITS)>>15)!=opposite) return false;
    arm_capture();
    unsigned got=cycle(READ_CYCLE,0,0,123);
    Timing t;
    if(!finish_capture() || got!=value || !measure(samples,value,&t) || t.rise<59 || t.rise>63) return false;
    printf("OBS data=%02X valid_ns=%u low_ns=%u bias_return_ns=%u\n",value,t.valid*16,t.rise*16,t.release*16);
    return true;
}
static bool replay(void) {
    // Reproduce observed requests individually, with conservative setup and hold.
    if(cycle(WRITE_CYCLE,0,0x5a,500)!=0x5a) return false;
    for(unsigned k=0;k<2;k++) {
        if(cycle(DESELECTED_WRITE,0,0,123)!=0 || cycle(READ_CYCLE,0,0,123)!=0x5a) return false;
    }
    return cycle(WRITE_CYCLE,0,128,123)==128 && cycle(READ_CYCLE,0,0,123)==128;
}
#ifdef CPAK_FIXTURE_IDLE
static bool read_pak(void) {
    uint32_t fingerprint=2166136261u;
    for(unsigned addr=0;addr<RAM_BYTES;addr++) {
        if(!(addr&255) && !stdio_usb_connected()) return false;
        unsigned byte=cycle(READ_CYCLE,addr,0,500);
        if(fault) return false;
        fingerprint=(fingerprint^byte)*16777619u;
    }
    printf("READPAK fnv1a=%08lx bytes=%u\n",(unsigned long)fingerprint,(unsigned)RAM_BYTES);
    return true;
}

static void set_controls(unsigned level) {
    pio_sm_exec(pio0,0,pio_encode_set(pio_pins,level));
    busy_wait_us_32(2);
}

static bool hold_idle_low(void) {
    // Assert /WE and /OE while deselected. Deselect before raising
    // either strobe, so the stimulus never issues a selected write or read.
    gpio_put_masked(PROBE_ADDR|DATA_BITS,0);
    sio_hw->gpio_oe_set=DATA_BITS;
    set_controls(3);
    set_controls(1);
    set_controls(0);
    puts("IDLELOW active for 20 seconds; tap BOOTSEL on the emulator now");
    uint32_t begin=time_us_32();
    bool stable=true;
    while(time_us_32()-begin<20000000u && stdio_usb_connected()) {
        if(gpio_get_all()&PROBE_BUS) { stable=false; break; }
        busy_wait_us_32(1000);
    }
    bool completed=stable && time_us_32()-begin>=20000000u;
    set_controls(1);
    sio_hw->gpio_oe_clr=DATA_BITS;
    set_controls(5);
    set_controls(7);
    puts("IDLELOW released to HIGH");
    return completed;
}

#ifdef CPAK_FIXTURE_BANK_TEST
static bool bank_burst(unsigned value, unsigned count, bool mixed) {
    for(unsigned i=0;i<count;i++) {
        unsigned byte=mixed && i==15 ? value^1u : value;
        if(!stdio_usb_connected() || cycle(DESELECTED_WRITE,i,byte,123)!=byte) return false;
        busy_wait_us_32(24);
    }
    return true;
}

static bool bank_markers(unsigned value) {
    return check(0,0,500,value,cycle(READ_CYCLE,0,0,500)) &&
           check(0,RAM_BYTES-1,500,value,cycle(READ_CYCLE,RAM_BYTES-1,0,500));
}

static bool bank_test(void) {
    const unsigned address=0x1234;
    if(!bank_burst(0,FIXTURE_BANK_BYTES,false) || !bank_markers(FIXTURE_BANK_0) ||
       cycle(WRITE_CYCLE,address,0x31,500)!=0x31) return false;
    if(!bank_burst(1,FIXTURE_BANK_BYTES-1,false) || !bank_markers(FIXTURE_BANK_0) ||
       !bank_burst(1,FIXTURE_BANK_BYTES,true) || !bank_markers(FIXTURE_BANK_0) ||
       !bank_burst(0xfe,FIXTURE_BANK_BYTES,false) || !bank_markers(FIXTURE_BANK_0)) return false;
    puts("BANKTEST incomplete, mixed and FE bursts left bank zero selected");
    if(!bank_burst(1,FIXTURE_BANK_BYTES,false) || !bank_markers(FIXTURE_BANK_1) ||
       cycle(WRITE_CYCLE,address,0x72,500)!=0x72 ||
       cycle(READ_CYCLE,address,0,500)!=0x72) return false;
    if(!bank_burst(0,FIXTURE_BANK_BYTES,false) || !bank_markers(FIXTURE_BANK_0) ||
       cycle(READ_CYCLE,address,0,500)!=0x31) return false;
    puts("BANKTEST bank one selected and writable; bank zero retained its own byte");
    return true;
}
#define MASTER_NAME "CPAK-MASTER-BANK"
#else
#define MASTER_NAME "CPAK-MASTER-IDLE"
#endif
#else
#define MASTER_NAME "CPAK-MASTER-3"
#endif

#include "bus_margin.h"
#include "bus_calibration.h"
int main(void) {
    char id[17],line[24];
    pico_get_unique_board_id_string(id,sizeof id);
    stdio_init_all();
    pio_sm_claim(pio0,0);
    pio_sm_claim(pio0,1);
    pio_sm_claim(pio1,0);
    dma_channel_claim(0);
    idle();
    setup();
    unsigned n=0;
    bool bad=false;
    while(true) {
        int ch=getchar_timeout_us(1000);
        if(!stdio_usb_connected()) { n=0; bad=false; continue; }
        if(ch<0) continue;
        if(ch!='\r' && ch!='\n') {
            if(ch<32 || ch>126 || n>=sizeof line-1) bad=true;
            else line[n++]=ch;
            continue;
        }
        line[n]=0;
        if(!bad && !strcmp(line,"ID")) printf(MASTER_NAME " %s\n",id);
        else if(!bad && !strcmp(line,"BOOTSEL")) reset_usb_boot(0,0);
#ifdef CPAK_FIXTURE_BANK_TEST
        else if(!bad && !strcmp(line,"BANKTEST")) {
            bool ok=clock_get_hz(clk_sys)==125000000 && start() && bank_test();
            idle();
            printf("DONE BANKTEST %s\n",ok?"PASS":"FAIL");
        }
#endif
#ifdef CPAK_FIXTURE_IDLE
        else if(!bad && (!strcmp(line,"READPAK") || !strcmp(line,"IDLELOW"))) {
            bool ok=clock_get_hz(clk_sys)==125000000 && start();
            if(ok) ok=!strcmp(line,"READPAK") ? read_pak() : hold_idle_low();
            idle();
            printf("DONE %s %s\n",line,ok?"PASS":"FAIL");
        }
#endif
        else if(!bad && (!strcmp(line,"CAL") || !strcmp(line,"STRESS") || !strcmp(line,"WIDTH") || !strcmp(line,"TURN") ||
                 !strcmp(line,"SLOW") || !strcmp(line,"MID") ||
                 !strcmp(line,"FAST") || !strcmp(line,"OBS") || !strcmp(line,"REPLAY"))) {
            printf("CLOCK %lu IDLE %08lx\n",(unsigned long)clock_get_hz(clk_sys),(unsigned long)gpio_get_all());
            bool ok=clock_get_hz(clk_sys)==125000000 && start();
            if(!ok) puts("FAIL idle control, clock or data bias");
            else if(!strcmp(line,"CAL")) ok=calibrate();
            else if(!strcmp(line,"STRESS")) ok=stress();
            else if(!strcmp(line,"WIDTH")) ok=widths();
            else if(!strcmp(line,"TURN")) ok=turnaround();
            else if(!strcmp(line,"OBS")) ok=sample(0)&&sample(255);
            else if(!strcmp(line,"REPLAY")) ok=replay();
            else ok=sweep(line[0]=='S'?1250:line[0]=='M'?500:123);
            idle();
            pio_sm_set_enabled(pio1,0,false);
            printf("DONE %s %s\n",line,ok?"PASS":"FAIL");
        } else if(n || bad) puts("ERROR");
        n=0;
        bad=false;
    }
}
