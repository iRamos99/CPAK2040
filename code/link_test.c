// Same fixture-only image on both Picos. No Controller Pak or flash access.
#include "pico/stdlib.h"
#include "pico/unique_id.h"
#include "pico/bootrom.h"
#include "link_test.h"
#include <stdio.h>
#include <string.h>

static uint32_t lows(void) { return ~gpio_get_all() & PROBE_BUS; }

static void scan(void) {
    uint32_t observed=0;
    unsigned pin=0;
    const char *stage="idle";
    sleep_ms(60);
    for(uint32_t left=REQUESTS;left;left &= left-1) {
        uint32_t bit=first_pin(left);
        pin=__builtin_ctz(bit);
        stage="idle";
        if(!stdio_usb_connected() || (observed=lows())) goto fail;
        // Latches always zero. Enable just one output, then release it.
        sio_hw->gpio_oe_set=bit;
        busy_wait_us_32(6000);
        observed=lows();
        sio_hw->gpio_oe_clr=bit;
        stage="request";
        if(observed!=bit) goto fail;
        busy_wait_us_32(2500);
        stage="reply-GP1";
        if((observed=lows())!=ACK) goto fail;
        busy_wait_us_32(5500);
        stage="release";
        if((observed=lows())) goto fail;
    }
    puts("PASS 26 lines");
    return;
fail:
    sio_hw->gpio_oe_clr=PROBE_BUS;
    printf("FAIL GP%u %s low-mask=%08lx\n",pin,stage,(unsigned long)observed);
}

int main(void) {
    for(unsigned i=0;i<29;i++) if(PROBE_BUS&(1u<<i)) {
        gpio_init(i);
        gpio_pull_up(i);
    }
    char id[17],line[32];
    pico_get_unique_board_id_string(id,sizeof id);
    stdio_init_all();
    Link peer={0};
    unsigned n=0;
    bool bad=false;
    while(true) {
        if(!stdio_usb_connected()) {
            n=0;
            bad=false;
            if(link_step(&peer,time_us_32(),lows())) sio_hw->gpio_oe_set=ACK;
            else if(sio_hw->gpio_oe&ACK) {
                sio_hw->gpio_oe_clr=ACK;
                busy_wait_us_32(50); // allow weak pull-ups to restore the line
            }
            continue;
        }
        sio_hw->gpio_oe_clr=PROBE_BUS;
        peer=(Link){0};
        int ch=getchar_timeout_us(1000);
        if(ch<0) continue;
        if(ch=='\r' || ch=='\n') {
            line[n]=0;
            if(!bad && !strcmp(line,"ID")) printf("CPAK-LINK-1 %s\n",id);
            else if(!bad && !strcmp(line,"SCAN")) scan();
            else if(!bad && !strcmp(line,"BOOTSEL")) reset_usb_boot(0,0);
            else if(bad || n) puts("ERROR");
            n=0;
            bad=false;
        } else if(ch<32 || ch>126 || n>=sizeof line-1) bad=true;
        else line[n++]=(char)ch;
    }
}
