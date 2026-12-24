// Original Pico, standalone USB only. Core 1 stays parked.
#include "pico/stdlib.h"
#include "hardware/flash.h"
#include "hardware/sync.h"
#include "device45.h"

#ifdef CPAK_BATCH
#include "batch.h"
#ifdef CPAK_UNIFIED
#include "hardware/watchdog.h"
#include "hardware/structs/watchdog.h"
#endif
#define STORAGE_LIMIT SCRATCH
#else
#define STORAGE_LIMIT LAYOUT_BASE
#endif
#define LED_PIN 25
_Static_assert(PICO_FLASH_SIZE_BYTES == LAYOUT_FLASH_BYTES &&
               FLASH_SECTOR_SIZE == LAYOUT_SECTOR &&
               FLASH_PAGE_SIZE == CONFIG_PAGE &&
               RESERVED_OFFSET == STORAGE_LIMIT, "v0.2 flash geometry");

static const uint8_t *read_page(uint32_t offset) {
    if (offset < LAYOUT_BASE || offset >= UNIT_BASE || offset % CONFIG_PAGE)
        return NULL;
    return (const uint8_t *)(XIP_BASE + offset);
}

static bool program(uint32_t offset, const uint8_t *data, unsigned size) {
    gpio_put(LED_PIN, true);
    uint32_t ints = save_and_disable_interrupts();
    flash_range_erase(offset, size == CONFIG_PAGE ? LAYOUT_SECTOR : UNIT_BYTES);
    flash_range_program(offset, data, size);
    restore_interrupts(ints);
    bool ok = !memcmp((const void *)(XIP_BASE + offset), data, size);
    gpio_put(LED_PIN, !ok);
    return ok;
}

static bool replace_page(uint32_t offset, const uint8_t *page) {
#ifdef CPAK_PROVISION
    if (offset != LAYOUT_BASE && offset != LAYOUT_BASE + LAYOUT_SECTOR) return false;
#else
    if (offset != SELECTION_BASE) return false;
#endif
    return program(offset, page, CONFIG_PAGE);
}

#ifndef CPAK_PROVISION
extern uint32_t getBootSelButton(void);
extern uint32_t millis_now(void);
extern void enter_usb(Action mode, unsigned target);
extern Volume *usb_volume(void);

static Navigation nav;
static uint8_t images[2][UNIT_BYTES];
static bool flash_fault;

const uint8_t *flash_at(uint32_t offset) {
    if (offset < UNIT_BASE || offset >= LAYOUT_FLASH_BYTES) return NULL;
    return (const uint8_t *)(XIP_BASE + offset);
}

static bool load(uint32_t offset, uint8_t *image, uint32_t size) {
    if (size != UNIT_BYTES || offset % UNIT_BYTES || !flash_at(offset)) return false;
    memcpy(image,flash_at(offset),size);
    return true;
}

// No console save path is enabled in this standalone build.
static bool reject_store(uint32_t offset, const uint8_t *image, uint32_t size) {
    (void)offset; (void)image; (void)size;
    return false;
}

bool store_bank(unsigned bank, const uint8_t *image) {
    Volume *v = usb_volume();
    uint32_t offset;
    if (flash_fault || !restore_destination(&nav,v,bank,image,&offset)) return false;
    flash_fault = !program(offset,image,UNIT_BYTES);
    return !flash_fault;
}

static void run(void) {
    NavigationIO io = {{read_page,replace_page},load,reject_store};
    if (!nav_start(&nav,io,1,images[0],images[1],UNIT_BYTES,millis_now()) ||
        nav.config.generation != STANDARD_GENERATION) return;
#ifdef CPAK_BATCH
    bool return_usb=false;
#ifdef CPAK_UNIFIED
    return_usb=watchdog_caused_reboot() && watchdog_hw->scratch[0]==USB_RETURN_MAGIC;
    watchdog_hw->scratch[0]=0;
#endif
    if(return_usb || batch_pending((const uint8_t *)XIP_BASE)) {
        if(nav.status==MIRRORED) enter_usb(MAINTENANCE,nav.choice.bank);
        return;
    }
#endif
#ifdef CPAK_UNIFIED
    bool released=false;
    uint32_t last_down=millis_now();
#endif
    while (true) {
        bool down = getBootSelButton();
        uint32_t now = millis_now();
#ifdef CPAK_UNIFIED
        if(!released) {
            if(down) last_down=now;
            released=now-last_down>=DEBOUNCE_MS;
            down=false;
        }
#endif
        Action a = nav_poll(&nav,down,now);
        gpio_put(LED_PIN,nav_light(&nav,now));
        if (a == MAINTENANCE && nav.status != MIRRORED) return;
        if (a == BACKUP || a == RESTORE || a == MAINTENANCE) {
            enter_usb(a,nav.choice.bank);
            return;
        }
    }
}
#endif

int main(void) {
    set_sys_clock_khz(250000,true);
    gpio_init(LED_PIN);
    gpio_set_dir(LED_PIN,GPIO_OUT);
#ifdef CPAK_PROVISION
    if (provision_standard((ConfigIO){read_page,replace_page})) {
        // Dedicated completion indication. No input, save or bus tasks run.
        while (true) gpio_put(LED_PIN,(time_us_64()/500000) & 1);
    }
#else
    run();
#endif
    gpio_put(LED_PIN,true);
    while (true) tight_loop_contents();
}
