// Historical 40-Pak standalone target only. Core 1 remains parked.
#include "pico/stdlib.h"
#include "hardware/flash.h"
#include "hardware/sync.h"
#include <string.h>
#include "session.h"
#include "volume.h"

#define LED_INT 25
extern uint32_t getBootSelButton(void);
extern uint32_t millis_now(void);
extern void enter_usb(Action mode, unsigned target);

_Static_assert(PICO_FLASH_SIZE_BYTES == FLASH_BYTES &&
               FLASH_SECTOR_SIZE == SECTOR && FLASH_PAGE_SIZE == PAGE_BYTES,
               "original 2 MiB Pico required");

static Session session;
static Led led;
static bool fault;

const uint8_t *flash_at(uint32_t offset) {
    return (const uint8_t *)(XIP_BASE + offset);
}

static bool program(uint32_t offset, const uint8_t *data, unsigned size) {
    gpio_put(LED_INT,true);
    uint32_t ints = save_and_disable_interrupts();
    flash_range_erase(offset, size == PAGE_BYTES ? SECTOR : PAK_SIZE);
    flash_range_program(offset, data, size);
    restore_interrupts(ints);
    bool ok = memcmp(flash_at(offset),data,size) == 0;
    fault = !ok;
    gpio_put(LED_INT,fault);
    return ok;
}

bool store_bank(unsigned bank, const uint8_t *image) {
    uint32_t offset;
    return bank_offset(bank,&offset) && program(offset,image,PAK_SIZE);
}

int main(void) {
    set_sys_clock_khz(250000, true);
    gpio_init(LED_INT);
    gpio_set_dir(LED_INT, GPIO_OUT);
    fault = !start_session(&session,flash_at);
    Selection *choice = &session.choice;
    indicate(&led, choice->bank, NONE, millis_now());
    Button button = {0};
    while (true) {
        if (fault || session.overflow) {
            gpio_put(LED_INT,true);
            continue;
        }
        bool down = getBootSelButton();
        uint32_t now = millis_now();
        Action a = sample(&button,down,now);
        if (a) request(&session,a);
        Action completed = advance(&session,now,flash_at);
        if (completed == BACKUP || completed == RESTORE) {
            enter_usb(completed,choice->bank);
            fault = true;
        }
        else if (completed) indicate(&led,choice->bank,completed,now);
        // Avoid interrupting an observed press with a metadata erase.
        if (!down && !button.down && !button.count && due(choice,now)) {
            uint8_t page[PAGE_BYTES];
            encode(page,choice->bank);
            if (program(META,page,sizeof page)) choice->saved = choice->bank;
        }
        // Retire completed patterns before the millisecond counter wraps.
        if (now - led.start > 2 * SLOW * FOLDERS + SLOW + 2 * FAST * PACKS_PER_FOLDER)
            led = (Led){0};
        gpio_put(LED_INT,light(&led,fault || session.dirty,now));
    }
}
