// Phase 5B and 5C candidates. Console and USB service are mutually exclusive.
#include "pico/stdlib.h"
#include "pico/multicore.h"
#include "hardware/sync.h"
#include "sram_bench.h"
#if defined(CPAK_BANK_BENCH) || defined(CPAK_CONSOLE_LAYOUT)
#include "fixture_bank.h"
#endif
#ifdef CPAK_CONSOLE_LAYOUT
#include "console_memory.h"
ConsoleMemory console_memory;
#define live console_memory.console[0]
#define alternate console_memory.console[1]
#endif

enum { LED=25, VBUS=24 };
_Static_assert(PICO_VBUS_PIN==VBUS && !(PROBE_BUS & ((1u<<LED)|(1u<<VBUS))),"Pico only");
#if defined(CPAK_SRAM_PERSIST) || defined(CPAK_CONSOLE45)
#include "session5c.h"
#include "hardware/flash.h"
#include "pico/unique_id.h"
#ifdef CPAK_CONSOLE45
#include "console45.h"
#endif
#ifdef CPAK_LIVE45
#include "live45.h"
#ifdef CPAK_WATCH45
#include "watch45.h"
static Watch45 watch;
static uint32_t writes;
#endif
static Live45 session;
#ifndef CPAK_CONSOLE_LAYOUT
static LivePak alternate;
static uint8_t *const snapshot=alternate.bytes;
#endif
extern uint32_t getBootSelButton(void);
extern uint32_t millis_now(void);
#else
static uint8_t snapshot[TEST_BYTES] __attribute__((aligned(4)));
#endif
#ifndef CPAK_CONSOLE_LAYOUT
static LivePak live;
#endif
#define ram live.bytes
#ifdef CPAK_SRAM_PERSIST
static const uint8_t *const slots=(const uint8_t *)(XIP_BASE+TEST_BASE);
static uint32_t generation;
#else
static Console45 console;
#ifndef CPAK_CONSOLE_LAYOUT
void console_usb_buffers(uint8_t *images[2]) {
    images[0]=live.bytes;
    images[1]=snapshot;
}
#endif
_Static_assert((unsigned)RAM_BYTES==UNIT_BYTES && (unsigned)TEST_END==SAVE_META,"5C boundaries");

static bool replace_console(uint32_t at,const uint8_t *src,unsigned size) {
    if(gpio_get(VBUS)) return false;
    if(at==SAVE_META) {
        if(size!=(src?CONFIG_PAGE:LAYOUT_SECTOR)) return false;
#ifdef CPAK_CONSOLE_LAYOUT
    } else {
        if(size!=UNIT_BYTES) return false;
        bool journal=false;
        for(unsigned bank=0;bank<console.span;bank++)
            if(at==console_journal_offset(bank)) journal=true;
        if(!journal) {
            if(!src || at<console.offset || at-console.offset>=console.span*UNIT_BYTES ||
               at<UNIT_BASE || at>LAYOUT_FLASH_BYTES-UNIT_BYTES || at%UNIT_BYTES) return false;
            flash_range_erase(at,UNIT_BYTES);
        }
#else
    } else if(at==SAVE_DATA) {
        if(size!=UNIT_BYTES) return false;
    } else {
        if(at!=console.offset || !src || size!=UNIT_BYTES ||
           at<UNIT_BASE || at>LAYOUT_FLASH_BYTES-UNIT_BYTES || at%UNIT_BYTES) return false;
        flash_range_erase(at,UNIT_BYTES);
#endif
    }
    if(!src) flash_range_erase(at,size);
    else flash_range_program(at,src,size);
    return true; // Caller compares the full readback before advancing.
}
#endif
#ifdef CPAK_CONSOLE_LAYOUT
_Static_assert(RESERVED_OFFSET==SAVE_EXTRA_1,"console layout firmware must precede its journal");
#else
_Static_assert(RESERVED_OFFSET==TEST_BASE,"firmware must precede the test reservation");
#endif
_Static_assert(PICO_FLASH_SIZE_BYTES==0x200000 &&
               FLASH_SECTOR_SIZE==META_BYTES && FLASH_PAGE_SIZE==sizeof(TestHeader),
               "unexpected flash geometry");

static void fault(void) {
    for(;;) gpio_put(LED,(time_us_32()>>17)&1);
}

#ifdef CPAK_SRAM_PERSIST
// USB-only preflight. No bus service or flash writes. Repeat until unplugged.
static void usb_status(void) {
    const uint32_t start=time_us_32();
    for(;;) {
        uint32_t phase=(time_us_32()-start)%2000000u;
        gpio_put(LED,phase<180000 || (generation && phase>=400000 && phase<580000));
    }
}

static bool store_slot(unsigned slot,const TestHeader *header,const uint8_t *copy) {
    if(slot>1 || header->slot!=slot || gpio_get(VBUS)) return false;
    uint32_t offset=TEST_BASE+slot*SLOT_BYTES;
    const uint8_t *dst=slots+slot*SLOT_BYTES;
    if(!erased(dst,SLOT_BYTES)) flash_range_erase(offset,SLOT_BYTES);
    if(!erased(dst,SLOT_BYTES)) return false;
    flash_range_program(offset+META_BYTES,copy,TEST_BYTES);
    if(memcmp(dst+META_BYTES,copy,TEST_BYTES)) return false;
    flash_range_program(offset,(const uint8_t *)header,sizeof *header);
    return !memcmp(dst,header,sizeof *header);
}

static void restore_test(void) {
    static const uint8_t expected[]={0xe6,0x65,0x40,0xf0,0xa3,0x59,0x9f,0x2b};
    pico_unique_board_id_t id;
    pico_get_unique_board_id(&id);
    if(sizeof id.id!=sizeof expected || memcmp(id.id,expected,sizeof expected) ||
       !scan_slots(slots,&generation)) fault();
    if(generation) memcpy(ram,slots+((generation-1)&1)*SLOT_BYTES+META_BYTES,TEST_BYTES);
    else bench_init_image(ram,TEST_BANKS);
}

#endif
static void save_loop(void) {
#ifdef CPAK_LIVE45
    for(;;) {
        bool down=getBootSelButton();
        uint32_t ms=millis_now();
        if(!live_poll(&session,down,ms,time_us_32())) fault();
        bool lit=live_led(&session,ms);
#ifdef CPAK_WATCH45
        watch_poll(&watch,&session.handoff,sio_hw->gpio_in,
                   __atomic_load_n(&writes,__ATOMIC_RELAXED),ms);
        if(watch.running && watch.ready && !session.overflow &&
           published(session.active)==session.clock.saved &&
           handoff_state(&session.handoff)==OFFER)
            lit=watch_led(&watch,ms);
#endif
        gpio_put(LED,lit);
    }
#else
    SaveClock clock={0};
    bool busy=false;
    for(;;) {
        uint32_t seq=published(&live);
        bool dirty=seq!=clock.saved;
        if(dirty!=busy) {
            gpio_put(LED,dirty);
            busy=dirty;
        }
        if(snapshot_due(&clock,seq,time_us_32()) && freeze(&live,seq,snapshot)) {
#ifdef CPAK_CONSOLE45
            if(!console_save(&console,snapshot)) fault();
#else
            if(!persist(slots,&generation,snapshot,store_slot)) fault();
#endif
            // A write during programming belongs to the next quiet interval.
            clock.saved=seq;
        }
    }
#endif
}
#elif defined(CPAK_BANK_BENCH)
static uint8_t fixture_banks[2][RAM_BYTES];
#else
static uint8_t ram[RAM_BYTES];
#endif

static void __no_inline_not_in_flash_func(serve)(void) {
    save_and_disable_interrupts();
    uint32_t older=0,last=0;
#ifdef CPAK_LIVE45
    LivePak *active=&live;
    unsigned idle=0;
#ifdef CPAK_CONSOLE_LAYOUT
    FixtureBankCommand command={0};
    unsigned bank_offset=0;
#endif
#elif defined(CPAK_BANK_BENCH)
    FixtureBankCommand command={0};
#ifdef CPAK_BANK_PERSIST
    unsigned bank_offset=0;
#else
    uint8_t *ram=fixture_banks[0];
#endif
#endif
    for(;;) {
        uint32_t pins=sio_hw->gpio_in;
        if(pins & (1u<<VBUS)) break;
        if(bench_read(pins)) {
            // Preload while high impedance, recheck immediately before driving.
#ifdef CPAK_LIVE45
            idle=0;
#ifdef CPAK_CONSOLE_LAYOUT
            command.next=0;
            gpio_put_masked(DATA_BITS,(uint32_t)active->bytes[bank_offset+(pins&PROBE_ADDR)]<<15);
#else
            gpio_put_masked(DATA_BITS,(uint32_t)active->bytes[pins&PROBE_ADDR]<<15);
#endif
#else
#ifdef CPAK_BANK_BENCH
            command.next=0;
#endif
#ifdef CPAK_BANK_PERSIST
            gpio_put_masked(DATA_BITS,(uint32_t)ram[bank_offset+(pins&PROBE_ADDR)]<<15);
#else
            gpio_put_masked(DATA_BITS,(uint32_t)ram[pins&PROBE_ADDR]<<15);
#endif
#endif
            uint32_t check=sio_hw->gpio_in;
            if(!(check&(1u<<VBUS)) && same_read(pins,check)) {
                sio_hw->gpio_oe_set=DATA_BITS;
                while(!((sio_hw->gpio_in^pins)&(CONTROL|PROBE_ADDR|(1u<<VBUS)))) {}
                sio_hw->gpio_oe_clr=DATA_BITS;
#ifdef CPAK_WATCH45
                uint32_t *reads=&session.handoff.reads;
                __atomic_store_n(reads,__atomic_load_n(reads,__ATOMIC_RELAXED)+1,__ATOMIC_RELAXED);
#endif
            }
            older=last=0;
            continue;
        }
        if(bench_write(older,last,pins)) {
#if defined(CPAK_LIVE45)
#ifdef CPAK_CONSOLE_LAYOUT
            command.next=0;
            live_write(active,bank_offset+(last&PROBE_ADDR),(uint8_t)(last>>15));
#else
            live_write(active,last&PROBE_ADDR,(uint8_t)(last>>15));
#endif
#ifdef CPAK_WATCH45
            __atomic_store_n(&writes,__atomic_load_n(&writes,__ATOMIC_RELAXED)+1,__ATOMIC_RELAXED);
#endif
#elif defined(CPAK_BANK_PERSIST)
            command.next=0;
            live_write(&live,bank_offset+(last&PROBE_ADDR),(uint8_t)(last>>15));
#elif defined(CPAK_SRAM_PERSIST) || defined(CPAK_CONSOLE45)
            live_write(&live,last&PROBE_ADDR,(uint8_t)(last>>15));
#else
#ifdef CPAK_BANK_BENCH
            command.next=0;
#endif
            ram[last&PROBE_ADDR]=(uint8_t)(last>>15);
#endif
        }
#if defined(CPAK_BANK_BENCH) || defined(CPAK_CONSOLE_LAYOUT)
        if((pins&PROBE_WE) && (last&(PROBE_SELECT|PROBE_WE))==PROBE_SELECT) {
            unsigned bank;
            if(!fixture_upper_write(older,last,pins)) command.next=0;
#ifdef CPAK_CONSOLE_LAYOUT
            else if(fixture_bank_byte_limit(&command,last&PROBE_ADDR,(last>>15)&255,time_us_32(),active->span,&bank))
                bank_offset=bank*RAM_BYTES;
#else
            else if(fixture_bank_byte(&command,last&PROBE_ADDR,(last>>15)&255,time_us_32(),&bank)) {
#ifdef CPAK_BANK_PERSIST
                bank_offset=bank*RAM_BYTES;
#else
                ram=fixture_banks[bank];
#endif
            }
#endif
        }
#endif
#ifdef CPAK_LIVE45
#ifdef CPAK_CONSOLE_LAYOUT
        LivePak *previous=active;
        bus_step(&session.handoff,&active,pins,&idle);
        if(active!=previous) {
            command.next=0;
            bank_offset=0;
        }
#else
        bus_step(&session.handoff,&active,pins,&idle);
#endif
#endif
        older=last;
        last=pins;
    }
    sio_hw->gpio_oe_clr=DATA_BITS;
    for(;;) __wfi();
}

#ifdef CPAK_SRAM_ACTIVITY
static void monitor(void) {
    unsigned event=0,pending=0;
    bool lit=false;
    uint32_t start=0;
    for(;;) {
        uint32_t before=sio_hw->gpio_oe;
        uint32_t pins=sio_hw->gpio_in;
        uint32_t after=sio_hw->gpio_oe;
        if(pins & (1u<<VBUS)) {
            gpio_put(LED,false);
            return;
        }
        pending|=activity_sample(before,pins,after);
        if(!pending && !event) continue;
        uint32_t now=time_us_32();
        if((pending & ACT_ALERT) || !event || now-start>=500000) {
            event=pending;
            pending=0;
            start=now;
        }
        bool next=activity_lit(event,now-start);
        if(next!=lit) gpio_put(LED,lit=next);
        if(event & ACT_ALERT) return;
    }
}
#endif

#ifdef CPAK_CONSOLE45
void console_run(ConfigIO io) {
    console=(Console45){.flash=(const uint8_t *)XIP_BASE,.config=io,.replace=replace_console};
#else
int main(void) {
    if(!set_sys_clock_khz(250000,true)) return 1;
    gpio_init(VBUS);
    gpio_disable_pulls(VBUS);
#endif
    for(unsigned i=0;i<29;i++) if(PROBE_BUS&(1u<<i)) {
        gpio_init(i);
        gpio_disable_pulls(i);
    }
#ifdef CPAK_CONSOLE45
    if(gpio_get(VBUS)) return;
    if(!console_clean(console.flash)) gpio_put(LED,true);
    uint32_t ints=save_and_disable_interrupts();
    if(!console_open(&console,ram)) fault();
#ifdef CPAK_LIVE45
    if(!live_start(&session,&console,&live,&alternate,millis_now())) fault();
#endif
    restore_interrupts(ints);
    gpio_put(LED,false);
#else
    gpio_init(LED);
    gpio_set_dir(LED,GPIO_OUT);
#ifdef CPAK_SRAM_PERSIST
    restore_test();
    if(gpio_get(VBUS)) usb_status();
#elif defined(CPAK_BANK_BENCH)
    memset(fixture_banks[0],FIXTURE_BANK_0,RAM_BYTES);
    memset(fixture_banks[1],FIXTURE_BANK_1,RAM_BYTES);
#ifdef CPAK_BANK_BOOT_LED
    // Visible on every fixture startup. Finish before starting core 1.
    gpio_put(LED,true);
    sleep_ms(250);
    gpio_put(LED,false);
#endif
#else
    bench_init(ram);
#endif
#endif
    if(!gpio_get(VBUS)) {
        __dmb();
        multicore_launch_core1(serve);
#if defined(CPAK_SRAM_PERSIST) || defined(CPAK_CONSOLE45)
        save_and_disable_interrupts();
        save_loop();
#elif defined(CPAK_SRAM_ACTIVITY)
        save_and_disable_interrupts();
        monitor();
#else
        gpio_put(LED,true);
#endif
    }
    save_and_disable_interrupts();
    for(;;) __wfi();
}
