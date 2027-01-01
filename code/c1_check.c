// Phase 5C.7A/B. USB bench only. No controller GPIO or flash writer.
#include "pico/stdlib.h"
#include "pico/unique_id.h"
#include "hardware/clocks.h"
#include "config.h"
#include <stdio.h>
#include <string.h>

enum { LED=25, RESERVED=0x40000 };
_Static_assert(PICO_FLASH_SIZE_BYTES==LAYOUT_FLASH_BYTES,"2 MiB required");
static const uint8_t *read_page(uint32_t offset) {
    if(offset<LAYOUT_BASE || offset>=UNIT_BASE || offset%CONFIG_PAGE) return NULL;
    return (const uint8_t *)(XIP_NOCACHE_NOALLOC_BASE+offset);
}

static uint32_t crc(uint32_t start,uint32_t end) {
    uint32_t r=UINT32_MAX;
    for(uint32_t i=start;i<end;i+=4) {
        r^=*(const volatile uint32_t *)(XIP_NOCACHE_NOALLOC_BASE+i);
        for(unsigned bit=0;bit<32;bit++)
            r=(r>>1)^((r&1)?0xedb88320u:0);
    }
    return ~r;
}

static void blink(unsigned n,unsigned ms) {
    while(n--) {
        gpio_put(LED,true);
        sleep_ms(ms);
        gpio_put(LED,false);
        sleep_ms(150);
    }
}

int main(void) {
    static const uint8_t expected[]={0x50,0x55,0x20,0x78,0xc0,0xc8,0x87,0x9c};
    gpio_init(LED);
    gpio_set_dir(LED,GPIO_OUT);
    blink(1,500);
#ifdef CPAK_C1_FAST_CHECK
    // First blink at SDK default. The second checkpoint follows the
    // clock switch and flash ID read. Do not raise the core voltage.
    const char *version="5C.7B";
    const uint32_t target=250000000;
    bool configured=set_sys_clock_khz(target/1000,false);
#else
    const char *version="5C.7A";
    const uint32_t target=125000000;
    bool configured=true;
#endif
    _Static_assert(PICO_FLASH_SPI_CLKDIV==4 || PICO_FLASH_SPI_CLKDIV==8,"unexpected divider");
    uint32_t hz=clock_get_hz(clk_sys);
    pico_unique_board_id_t id;
    pico_get_unique_board_id(&id);
    bool known=!memcmp(id.id,expected,sizeof expected);
    blink(1,250);
    stdio_init_all();
    ConfigIO io={read_page,NULL};
    unsigned selected=TOTAL_UNITS;
    uint32_t base=0,storage=0,paks=0;
    unsigned fault=!configured || hz!=target || hz/PICO_FLASH_SPI_CLKDIV!=31250000?2:!known?3:0;
    for(unsigned pass=1;;pass++) {
        Configuration cfg;
        unsigned bank=TOTAL_UNITS;
        bool meta=config_load(io,1,&cfg)==MIRRORED && cfg.generation==1 &&
                  selection_verified(io,&cfg,&bank);
        uint32_t full=crc(0,LAYOUT_FLASH_BYTES);
        uint32_t data=crc(RESERVED,LAYOUT_FLASH_BYTES);
        uint32_t images=crc(UNIT_BASE,LAYOUT_FLASH_BYTES);
        if(pass==1) {
            base=full;
            storage=data;
            paks=images;
            selected=bank;
        }
        if(!fault && (!meta || bank!=selected)) fault=4;
        if(!fault && (base!=full || storage!=data || paks!=images)) fault=5;
        if(stdio_usb_connected()) {
            printf("%s id=",version);
            for(unsigned i=0;i<sizeof id.id;i++) printf("%02X",id.id[i]);
            printf(" hz=%lu pass=%u bank=%u meta=%d flash=%08lX reserved=%08lX paks=%08lX fault=%u\n",
                   (unsigned long)hz,pass,bank,meta,(unsigned long)full,
                   (unsigned long)data,(unsigned long)images,fault);
        }
        if(pass>=2) {
            blink(fault?fault:1,100);
            sleep_ms(1000);
        }
    }
}
