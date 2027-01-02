// Original Pico. Core 1 stays parked for all USB operations.
#include "pico/stdlib.h"
#include "hardware/flash.h"
#include "hardware/sync.h"
#include "device45.h"

#ifdef CPAK_BATCH
#include "batch.h"
#ifdef CPAK_USB_LAYOUT
#include "console45.h"
#endif
#ifdef CPAK_UNIFIED
#include "hardware/watchdog.h"
#include "hardware/structs/watchdog.h"
#endif
#ifdef CPAK_CONSOLE45
#include "console45.h"
#include "pico/unique_id.h"
#ifdef CPAK_CONSOLE_LAYOUT
#define STORAGE_LIMIT SAVE_EXTRA_1
#else
#define STORAGE_LIMIT 0x40000
#endif
#else
#define STORAGE_LIMIT SCRATCH
#endif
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

#ifdef CPAK_LIVE45
static bool console_selection(uint32_t offset,const uint8_t *page) {
    if(offset!=SELECTION_BASE || gpio_get(PICO_VBUS_PIN)) return false;
    // Core 0 already has interrupts disabled. Keep the save LED under
    // scheduler control so metadata writes cannot truncate a busy signal.
    flash_range_erase(offset,LAYOUT_SECTOR);
    flash_range_program(offset,page,CONFIG_PAGE);
    return !memcmp((const void *)(XIP_BASE+offset),page,CONFIG_PAGE);
}
#endif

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
#if !defined(CPAK_CONSOLE45) && !defined(CPAK_USB_LAYOUT)
static uint8_t images[2][UNIT_BYTES];
#endif
static bool flash_fault;

const uint8_t *flash_at(uint32_t offset) {
    if (offset < UNIT_BASE || offset >= LAYOUT_FLASH_BYTES) return NULL;
    return (const uint8_t *)(XIP_BASE + offset);
}

#ifndef CPAK_USB_LAYOUT
static bool load(uint32_t offset, uint8_t *image, uint32_t size) {
    if (size != UNIT_BYTES || offset % UNIT_BYTES || !flash_at(offset)) return false;
    memcpy(image,flash_at(offset),size);
    return true;
}

// USB navigation never owns console saves.
static bool reject_store(uint32_t offset, const uint8_t *image, uint32_t size) {
    (void)offset; (void)image; (void)size;
    return false;
}
#endif

bool store_bank(unsigned bank, const uint8_t *image) {
    Volume *v = usb_volume();
    uint32_t offset;
    if (flash_fault || !restore_destination(&nav,v,bank,image,&offset)) return false;
    flash_fault = !program(offset,image,UNIT_BYTES);
    return !flash_fault;
}

static void run(void) {
#if defined(CPAK_CONSOLE45) && !defined(CPAK_CONSOLE_LAYOUT)
    uint8_t *images[2];
    console_usb_buffers(images);
#endif
#ifdef CPAK_USB_LAYOUT
    const uint8_t *flash=(const uint8_t *)XIP_BASE;
    Configuration c;
    unsigned selected;
    bool pending=batch_pending(flash);
    if(!batch_layout_state(flash,&c,&selected)) return;
    bool return_usb=watchdog_caused_reboot() && watchdog_hw->scratch[0]==USB_RETURN_MAGIC;
    watchdog_hw->scratch[0]=0;
    if(pending || return_usb) {
        enter_usb(MAINTENANCE,selected);
        return;
    }
    NavigationIO io={.config={read_page,replace_page}};
    if(!nav_start(&nav,io,USB_MAX_SPAN,NULL,NULL,0,millis_now())) return;
#else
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
#ifdef CPAK_C1_DELAY
    // Match 5C.7B's pre-clock interval without changing the selection LED.
    busy_wait_us_32(650000u);
#endif
    set_sys_clock_khz(250000,true);
    gpio_init(LED_PIN);
    gpio_set_dir(LED_PIN,GPIO_OUT);
#ifdef CPAK_PROVISION
    if (provision_standard((ConfigIO){read_page,replace_page})) {
        // Dedicated completion indication. No input, save or bus tasks run.
        while (true) gpio_put(LED_PIN,(time_us_64()/500000) & 1);
    }
#else
#ifdef CPAK_CONSOLE45
    gpio_init(PICO_VBUS_PIN);
    gpio_disable_pulls(PICO_VBUS_PIN);
#if !defined(CPAK_RELEASE) && !defined(CPAK_RELEASE_EXPANDED)
#ifdef CPAK_CLONE_C1
    static const uint8_t expected[]={0x50,0x55,0x20,0x78,0xc0,0xc8,0x87,0x9c};
#else
    static const uint8_t expected[]={0xe6,0x65,0x40,0xf0,0xa3,0x59,0x9f,0x2b};
#endif
#endif
    pico_unique_board_id_t id;
    pico_get_unique_board_id(&id);
#if defined(CPAK_RELEASE) || defined(CPAK_RELEASE_EXPANDED)
    // Production boards have distinct flash IDs. Reject the same invalid
    // identities as USB capture. Console storage checks still apply.
    _Static_assert(sizeof id.id==8,"Expected an eight-byte flash ID");
    const bool accepted=memcmp(id.id,(const uint8_t[8]){0},8) &&
                        memcmp(id.id,"\xff\xff\xff\xff\xff\xff\xff\xff",8);
#else
    const bool accepted=!memcmp(id.id,expected,sizeof expected);
#endif
    if(accepted) {
        if(!gpio_get(PICO_VBUS_PIN)) {
#ifdef CPAK_LIVE45
            console_run((ConfigIO){read_page,console_selection});
#else
            console_run((ConfigIO){read_page,NULL});
#endif
        }
        else if(console_clean((const uint8_t *)XIP_BASE)) run();
    }
    for(;;) gpio_put(LED_PIN,(time_us_32()>>17)&1);
#elif defined(CPAK_USB_LAYOUT)
    gpio_init(PICO_VBUS_PIN);
    gpio_disable_pulls(PICO_VBUS_PIN);
    if(gpio_get(PICO_VBUS_PIN) && console_clean((const uint8_t *)XIP_BASE)) run();
#else
    run();
#endif
#endif
    gpio_put(LED_PIN,true);
    while (true) tight_loop_contents();
}
