// Shared recorder BOOTSEL handling, with optional 5A.3 prompt capture.
#include "hardware/structs/ioqspi.h"
#include "prompt_logic.h"
#define FLASH_CS_PIN 1
// Same RAM-only CS sampling as main.c. Core 1 parked, no DMA during sampling.
static bool __no_inline_not_in_flash_func(button)(void) {
    uint32_t irq=save_and_disable_interrupts();
    volatile uint32_t *ctrl=&ioqspi_hw->io[FLASH_CS_PIN].ctrl;
    hw_write_masked(ctrl,GPIO_OVERRIDE_LOW<<IO_QSPI_GPIO_QSPI_SS_CTRL_OEOVER_LSB,
                    IO_QSPI_GPIO_QSPI_SS_CTRL_OEOVER_BITS);
    for(volatile unsigned i=0;i<3000;i++);
    bool down=!(sio_hw->gpio_hi_in & (1u<<FLASH_CS_PIN));
    hw_write_masked(ctrl,GPIO_OVERRIDE_NORMAL<<IO_QSPI_GPIO_QSPI_SS_CTRL_OEOVER_LSB,
                    IO_QSPI_GPIO_QSPI_SS_CTRL_OEOVER_BITS);
    restore_interrupts(irq);
    return down;
}

#ifdef TRACE_REARM
#include "archive.h"
// Only before USB enumeration, with a matching archived header and verified payload.
static void offer_rearm(const uint8_t *id) {
    if(!archive_matches(flash,&trace,id,archived)) return;
    for(int i=0;i<25;i++) { if(button()) return; sleep_ms(10); }
    uint32_t start=time_us_32(),held=start;
    while(time_us_32()-start<12000000u && gpio_get(VBUS)) {
        bool down=button();
        gpio_put(LED,down || (time_us_32()-start)%500000<100000);
        if(!down) held=time_us_32();
        else if(time_us_32()-held>=5000000u) {
            gpio_put(LED,false); // Release cue
            while(button()) sleep_ms(10);
            sleep_ms(100);
            if(button() || !archive_matches(flash,&trace,id,archived) || !gpio_get(VBUS)) report(5);
            gpio_put(LED,true);
            uint32_t irq=save_and_disable_interrupts();
            flash_range_erase(TRACE_BASE,2*TRACE_BYTES);
            if(gpio_get(VBUS)) flash_range_erase(TRACE_META,4096);
            restore_interrupts(irq);
            report(trace_empty(flash)?6:5);
        }
        sleep_ms(10);
    }
    gpio_put(LED,false);
}
#endif

#ifdef CPAK_PROMPT
_Alignas(16384) static uint32_t ring[RING_WORDS];
static bool stream(uint32_t *dest,bool selected) {
    PIO p=pio0;
    uint16_t ops[]={pio_encode_in(pio_pins,32),pio_encode_jmp(0)};
    struct pio_program prog={.instructions=ops,.length=2,.origin=0};
    pio_add_program_at_offset(p,&prog,0);
    pio_sm_config c=pio_get_default_sm_config();
    sm_config_set_in_shift(&c,false,true,32);
    sm_config_set_fifo_join(&c,PIO_FIFO_JOIN_RX);
    sm_config_set_wrap(&c,0,1);
    pio_sm_init(p,0,0,&c);
    p->fdebug=1u<<PIO_FDEBUG_RXSTALL_LSB;
    dma_channel_config cfg=dma_channel_get_default_config(0);
    channel_config_set_read_increment(&cfg,false);
    channel_config_set_write_increment(&cfg,true);
    channel_config_set_ring(&cfg,true,14);
    channel_config_set_dreq(&cfg,pio_get_dreq(p,0,false));
    dma_channel_configure(0,&cfg,ring,&p->rxf[0],UINT32_MAX,true);
    volatile uint32_t *left=&dma_hw->ch[0].transfer_count;
    uint32_t irq=save_and_disable_interrupts();
    pio_sm_set_enabled(p,0,true);
    uint32_t start=time_us_32();
    while(UINT32_MAX-*left<RING_WORDS && time_us_32()-start<1000) {}
    bool fault=UINT32_MAX-*left<RING_WORDS;
    gpio_put(LED,true);
    uint32_t prev=gpio_get_all(), edge=0;
    while(!fault && time_us_32()-start<(selected?3000000u:15000000u)) {
        uint32_t now=gpio_get_all();
        if(triggered(prev,now,selected)) { edge=*left; break; }
        prev=now;
    }
    start=time_us_32();
    if(edge) while(edge-*left<POST && time_us_32()-start<1000) {}
    pio_sm_set_enabled(p,0,false);
    // Drain RX and allow outstanding SRAM writes to retire before abort.
    busy_wait_us_32(2);
    uint32_t count=UINT32_MAX-*left;
    fault|=!pio_sm_is_rx_fifo_empty(p,0) || !dma_channel_is_busy(0) ||
        (p->fdebug & (1u<<PIO_FDEBUG_RXSTALL_LSB)) ||
        (dma_hw->ch[0].ctrl_trig & DMA_CH0_CTRL_TRIG_AHB_ERROR_BITS);
    dma_channel_abort(0);
    restore_interrupts(irq);
    pio_remove_program(p,&prog,0);
    if(fault || (edge && !unpack_ring(dest,ring,count%RING_WORDS,selected))) report(5);
    return edge!=0;
}

// A fresh debounced press and release marks each operator action.
static void prompt_session(void) {
    memset(trace.samples,0,sizeof trace.samples);
    for(unsigned w=0;w<2;w++) {
        unsigned phase=0,n=0;
        for(unsigned tick=0;phase<3;tick++) {
            gpio_put(LED,tick%150<5 || (w && tick%150>=20 && tick%150<25));
            n=button()==(phase==1)?n+1:0;
            if(n==4) { phase++; n=0; }
            sleep_ms(10);
        }
        gpio_put(LED,false);
        sleep_ms(100);
        uint32_t *dest=trace.samples[w];
        if(stream(dest,false)) stream(dest+RING_WORDS,true);
        else trace.header.status[w]=TRACE_TIMEOUT;
        gpio_put(LED,false);
    }
}
#endif
