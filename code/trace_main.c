// Original Pico only. USB power selects read-only extraction via VBUS sense.
// No writes to controller pins. Core 1 stays parked throughout.
#include "pico/stdlib.h"
#include "pico/unique_id.h"
#include "hardware/pio.h"
#include "hardware/dma.h"
#include "hardware/flash.h"
#include "hardware/sync.h"
#include "tusb.h"
#include "bus_probe.h"
#include "trace_store.h"

enum { LED=25, VBUS=24 };
_Static_assert(TRACE_WORDS==15*1024 && RESERVED_OFFSET==TRACE_BASE &&
    FLASH_PAGE_SIZE==TRACE_PAGE && PICO_FLASH_SIZE_BYTES==2097152 &&
    PICO_VBUS_PIN==VBUS && !(PROBE_BUS & ((1u<<LED)|(1u<<VBUS))),"original Pico");
static Trace trace;
static const uint8_t *const flash=(const uint8_t *)XIP_BASE;
char usb_serial[22]="TR52";
uint32_t millis_now(void) { return time_us_32()/1000; }

static void report(unsigned pulses) __attribute__((noreturn));
static void report(unsigned pulses) {
    // Only used after acquisition and all programming have ended.
    gpio_put(LED,false);
    sleep_ms(1000);
    while(true) {
        for(unsigned i=0;i<pulses;i++) {
            gpio_put(LED,true);
            sleep_ms(200);
            gpio_put(LED,false);
            sleep_ms(300);
        }
        sleep_ms(1700);
    }
}

static bool program(uint32_t offset, const uint8_t *src, unsigned n) {
    if(!trace_range(offset,n) || gpio_get(VBUS)) return false;
    uint32_t irq=save_and_disable_interrupts();
    flash_range_program(offset,src,n);
    restore_interrupts(irq);
    return true;
}

static unsigned capture(unsigned pin, uint32_t *dest) {
    // pin 0 runs the internal descending-counter self-test, without a trigger.
    PIO p=pio0;
    uint16_t ops[]={
        pio_encode_set(pio_x,15), pio_encode_mov(pio_isr,pio_null),
        pio_encode_in(pio_x,4), pio_encode_in(pio_null,10),
        pio_encode_mov(pio_x,pio_isr), pio_encode_mov(pio_isr,pio_null),
        pio_encode_jmp_x_dec(7), // preload 15359
        pin ? pio_encode_wait_gpio(1,pin) : pio_encode_nop(),
        pin ? pio_encode_wait_gpio(0,pin) : pio_encode_nop(),
        pio_encode_in(pin ? pio_pins : pio_x,32),
        pio_encode_jmp_x_dec(9), pio_encode_jmp(11)
    };
    struct pio_program prog={.instructions=ops,.length=12,.origin=0};
    pio_add_program_at_offset(p,&prog,0);
    pio_sm_config c=pio_get_default_sm_config();
    sm_config_set_in_pins(&c,0);
    sm_config_set_in_shift(&c,false,true,32);
    sm_config_set_fifo_join(&c,PIO_FIFO_JOIN_RX);
#ifdef CPAK_BANK_TRACE
    if(pin) sm_config_set_clkdiv_int_frac(&c,TRACE_BANK_DIV,0);
#endif
    pio_sm_init(p,0,0,&c);
    p->fdebug=1u<<PIO_FDEBUG_RXSTALL_LSB;
    dma_channel_config cfg=dma_channel_get_default_config(0);
    channel_config_set_read_increment(&cfg,false);
    channel_config_set_write_increment(&cfg,true);
    channel_config_set_transfer_data_size(&cfg,DMA_SIZE_32);
    channel_config_set_dreq(&cfg,pio_get_dreq(p,0,false));
    dma_channel_configure(0,&cfg,dest,&p->rxf[0],TRACE_WORDS,true);
    uint32_t start=time_us_32();
    pio_sm_set_enabled(p,0,true);
    unsigned status=0;
    while(dma_channel_is_busy(0)) {
        if(time_us_32()-start>=4000000u) { status|=TRACE_TIMEOUT; break; }
    }
    pio_sm_set_enabled(p,0,false);
    if(dma_hw->ch[0].transfer_count) status|=TRACE_SHORT;
    if(p->fdebug & (1u<<PIO_FDEBUG_RXSTALL_LSB)) status|=TRACE_STALL;
    if(dma_hw->ch[0].ctrl_trig & DMA_CH0_CTRL_TRIG_AHB_ERROR_BITS) status|=TRACE_DMA;
    dma_channel_abort(0);
    pio_remove_program(p,&prog,0);
    return status;
}

#if defined(CPAK_PROMPT) || defined(TRACE_REARM)
#include "prompt.h"
#endif
int main(void) {
    set_sys_clock_khz(250000,true);
    for(unsigned i=0;i<29;i++) if(PROBE_BUS & (1u<<i)) {
        gpio_init(i);
        gpio_disable_pulls(i);
    }
    gpio_init(LED);
    gpio_set_dir(LED,GPIO_OUT);
    gpio_init(VBUS);
    gpio_disable_pulls(VBUS);
    pico_unique_board_id_t id;
    pico_get_unique_board_id(&id);
    if(gpio_get(VBUS)) {
        pico_get_unique_board_id_string(usb_serial+4,17);
        bool valid=trace_load(flash,&trace,id.id);
#ifdef TRACE_REARM
        if(valid) offer_rearm(id.id);
#endif
        bool empty=trace_empty(flash);
        usb_serial[20]=valid?'V':empty?'E':'X';
        trace_mount(valid?&trace:NULL,empty);
        tusb_init();
        while(true) tud_task();
    }
    if(!trace_empty(flash)) report(4);
    dma_channel_claim(0);
    pio_sm_claim(pio0,0);
    if(capture(0,trace.samples[0])) report(5);
    for(unsigned i=0;i<TRACE_WORDS;i++)
        if(trace.samples[0][i]!=TRACE_WORDS-1-i) report(5);

#ifdef CPAK_PROMPT
    prompt_session();
#elif defined(CPAK_BANK_TRACE)
    // Arm writes first to retain the cold-start accessory probe.
    trace.header.status[1]=capture(28,trace.samples[1]);
    trace.header.status[0]=capture(27,trace.samples[0]);
#else
    trace.header.status[0]=capture(27,trace.samples[0]);
    trace.header.status[1]=capture(28,trace.samples[1]);
#endif
    if(trace.header.status[0] && trace.header.status[1]) report(3);
#ifndef CPAK_PROMPT
    if(!trace_prepare(&trace)) report(3);
#endif
    gpio_put(LED,true);
    if(!trace_save(flash,&trace,id.id,program) || !trace_load(flash,&trace,id.id)) report(5);
    report(trace.header.status[0] || trace.header.status[1] ? 2 : 1);
}
